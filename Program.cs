using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;
using Avond4Daagse.Models;

// Stelt de hoofdmap in als webmap (voor GitHub Pages compatibiliteit)
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = "."
});

// 1. Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 2. Database context (SQL Server)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));

// 3. Cookie Authenticatie & Autorisatie (RBAC)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/GeenToegang";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Standaard rollen, evenementen, tijdvakken, routeposten en koppeltabel seeden in de database
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (!db.Rollen.Any())
    {
        db.Rollen.AddRange(
            new Rol { Naam = "Deelnemer" },
            new Rol { Naam = "Beheerder" },
            new Rol { Naam = "Penningmeester" },
            new Rol { Naam = "Routebeheerder" },
            new Rol { Naam = "Voorzitter" },
            new Rol { Naam = "Scholen" },
            new Rol { Naam = "Vrijwilliger" },
            new Rol { Naam = "Admin" }
        );
        db.SaveChanges();
    }
    else
    {
        if (!db.Rollen.Any(r => r.Naam == "Vrijwilliger"))
            db.Rollen.Add(new Rol { Naam = "Vrijwilliger" });
        if (!db.Rollen.Any(r => r.Naam == "Admin"))
            db.Rollen.Add(new Rol { Naam = "Admin" });
        db.SaveChanges();
    }

    // Ruim eventuele oude koppelingen met rol 'Admin' in EvenementGebruikers op (Admin is overkoepelend)
    var oudeAdminKoppelingen = db.EvenementGebruikers.Where(eg => eg.Rol == "Admin").ToList();
    if (oudeAdminKoppelingen.Any())
    {
        db.EvenementGebruikers.RemoveRange(oudeAdminKoppelingen);
        db.SaveChanges();
    }

    // Zorg dat het overkoepelende Admin-account bestaat in Gebruikers (zonder koppeling aan een los evenement)
    if (!db.Gebruikers.Any(g => g.Email == "admin@test.nl"))
    {
        db.Gebruikers.Add(new Gebruiker
        {
            Naam = "Sanne Admin",
            Email = "admin@test.nl",
            WachtwoordHash = Avond4Daagse.Services.PasswordService.Hash("Test1234!"),
            Rol = "Admin"
        });
        db.SaveChanges();
    }

    if (!db.Evenementen.Any())
    {
        var start = new DateTime(2026, 6, 2);
        db.Evenementen.Add(new Evenement
        {
            Naam = "Avond4Daagse Den Haag 2026",
            Organisatie = "Stichting Avond4Daagse",
            Locatie = "Malieveld, Den Haag",
            StartDatum = start,
            EindDatum = start.AddDays(3),
            Dagen = new List<EvenementDag>
            {
                new EvenementDag { DagNummer = 1, Datum = start },
                new EvenementDag { DagNummer = 2, Datum = start.AddDays(1) },
                new EvenementDag { DagNummer = 3, Datum = start.AddDays(2) },
                new EvenementDag { DagNummer = 4, Datum = start.AddDays(3) }
            }
        });
        db.SaveChanges();
    }

    // Gebruik voor initiële seeding altijd het eerste (standaard) evenement, nooit nieuw aangemaakte edities
    var standaardEvenement = db.Evenementen.OrderBy(e => e.Id).FirstOrDefault();
    int? standaardEvenementId = standaardEvenement?.Id;

    if (!db.Routes.Any())
    {
        db.Routes.AddRange(
            new Avond4DaagseEfCore.Models.Route { Titel = "5 km Parkroute", AfstandKm = 5, StartLocatie = "Malieveld Noord", RouteBestandPad = "/images/route-5km.pdf" },
            new Avond4DaagseEfCore.Models.Route { Titel = "10 km Duinroute", AfstandKm = 10, StartLocatie = "Malieveld Zuid", RouteBestandPad = "/images/route-10km.pdf" },
            new Avond4DaagseEfCore.Models.Route { Titel = "15 km Kustroute", AfstandKm = 15, StartLocatie = "Malieveld Hoofdingang", RouteBestandPad = "/images/route-15km.pdf" }
        );
        db.SaveChanges();
    }

    if (!db.Tijdvakken.Any())
    {
        db.Tijdvakken.AddRange(
            new Tijdvak { EvenementId = standaardEvenementId, Datum = new DateTime(2026, 6, 2), DagNaam = "Avond 1 (Dinsdag 2 juni)", Tijdslot = "17:00 - 19:30", TaakOmschrijving = "Startpost & Inschrijfbalie" },
            new Tijdvak { EvenementId = standaardEvenementId, Datum = new DateTime(2026, 6, 2), DagNaam = "Avond 1 (Dinsdag 2 juni)", Tijdslot = "19:30 - 21:30", TaakOmschrijving = "Verkeersregelaar & Finish" },
            new Tijdvak { EvenementId = standaardEvenementId, Datum = new DateTime(2026, 6, 3), DagNaam = "Avond 2 (Woensdag 3 juni)", Tijdslot = "17:00 - 19:30", TaakOmschrijving = "Startpost & Rustlocatie" },
            new Tijdvak { EvenementId = standaardEvenementId, Datum = new DateTime(2026, 6, 3), DagNaam = "Avond 2 (Woensdag 3 juni)", Tijdslot = "19:30 - 21:30", TaakOmschrijving = "Bezemwagen & Finish" },
            new Tijdvak { EvenementId = standaardEvenementId, Datum = new DateTime(2026, 6, 4), DagNaam = "Avond 3 (Donderdag 4 juni)", Tijdslot = "17:00 - 19:30", TaakOmschrijving = "Startpost & Verkeersregelaar" },
            new Tijdvak { EvenementId = standaardEvenementId, Datum = new DateTime(2026, 6, 4), DagNaam = "Avond 3 (Donderdag 4 juni)", Tijdslot = "19:30 - 21:30", TaakOmschrijving = "Rustlocatie & Finish" },
            new Tijdvak { EvenementId = standaardEvenementId, Datum = new DateTime(2026, 6, 5), DagNaam = "Avond 4 (Vrijdag 5 juni - Intocht)", Tijdslot = "17:00 - 19:30", TaakOmschrijving = "Begeleiding Intocht" },
            new Tijdvak { EvenementId = standaardEvenementId, Datum = new DateTime(2026, 6, 5), DagNaam = "Avond 4 (Vrijdag 5 juni - Intocht)", Tijdslot = "19:30 - 22:00", TaakOmschrijving = "Medaille-uitreiking & Afsluiting" }
        );
        db.SaveChanges();
    }

    // Seed routeposten / kruispunten voor verkeersregelaars
    if (!db.Routeposten.Any())
    {
        db.Routeposten.AddRange(
            new Routepost { EvenementId = standaardEvenementId, Naam = "Post 1: Kruising Koningskade / Korte Voorhout", LocatieOmschrijving = "Druk tram- en autokruispunt nabij start", IsGevaarlijkKruispunt = true },
            new Routepost { EvenementId = standaardEvenementId, Naam = "Post 2: Oversteek Zuid-Hollandlaan", LocatieOmschrijving = "Hoofdweg oversteek richting Haagse Bos", IsGevaarlijkKruispunt = true },
            new Routepost { EvenementId = standaardEvenementId, Naam = "Post 3: Kruising Benoordenhoutseweg", LocatieOmschrijving = "Tweebaansweg met fietspad", IsGevaarlijkKruispunt = true },
            new Routepost { EvenementId = standaardEvenementId, Naam = "Post 4: Oversteek Scheveningseweg", LocatieOmschrijving = "Trambaan en doorgaand verkeer", IsGevaarlijkKruispunt = true },
            new Routepost { EvenementId = standaardEvenementId, Naam = "Post 5: Finishgebied Malieveld", LocatieOmschrijving = "Begeleiding intocht en voetgangersstroom", IsGevaarlijkKruispunt = false }
        );
        db.SaveChanges();
    }

    if (standaardEvenement != null)
    {
        // Koppel alleen records die nog GEEN EvenementId hebben (overschrijf nooit bestaande evenementen!)
        foreach (var tv in db.Tijdvakken.Where(t => t.EvenementId == null))
            tv.EvenementId = standaardEvenement.Id;

        foreach (var rp in db.Routeposten.Where(r => r.EvenementId == null))
            rp.EvenementId = standaardEvenement.Id;

        foreach (var cert in db.VerkeersregelaarCertificaten.Where(c => c.EvenementId == null))
            cert.EvenementId = standaardEvenement.Id;

        db.SaveChanges();

        // Seed de standaard test-rollen ALLEEN als EvenementGebruikers nog helemaal leeg is
        if (!db.EvenementGebruikers.Any())
        {
            var seedAccounts = new[]
            {
                new { Naam = "Tess Deelnemer", Email = "test@test.nl", Rol = "Deelnemer" },
                new { Naam = "Piet Penningmeester", Email = "penningmeester@test.nl", Rol = "Penningmeester" },
                new { Naam = "Rik Routebeheerder", Email = "route@test.nl", Rol = "Routebeheerder" },
                new { Naam = "Bram Voorzitter", Email = "bestuur@test.nl", Rol = "Voorzitter" },
                new { Naam = "Alex Beheerder", Email = "beheerder@test.nl", Rol = "Beheerder" }
            };

            foreach (var acc in seedAccounts)
            {
                var gebruiker = db.Gebruikers.FirstOrDefault(g => g.Email == acc.Email);
                if (gebruiker == null)
                {
                    gebruiker = new Gebruiker
                    {
                        Naam = acc.Naam,
                        Email = acc.Email,
                        WachtwoordHash = Avond4Daagse.Services.PasswordService.Hash("Test1234!"),
                        Rol = acc.Rol
                    };
                    db.Gebruikers.Add(gebruiker);
                    db.SaveChanges();
                }

                db.EvenementGebruikers.Add(new EvenementGebruiker
                {
                    EvenementId = standaardEvenement.Id,
                    GebruikerId = gebruiker.Id,
                    Rol = acc.Rol
                });
            }
            db.SaveChanges();
        }
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Blokkeer directe HTTP-toegang tot afgeschermde serverbestanden (zoals certificaten in App_Data)
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/App_Data", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    await next();
});

// Load default index.html and static files from the root
app.UseDefaultFiles();
app.UseStaticFiles();

// Serve clientapp files
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(
        Path.Combine(builder.Environment.ContentRootPath, "clientapp")),
    RequestPath = "/clientapp"
});

// Serve CSS files
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(
        Path.Combine(builder.Environment.ContentRootPath, "css")),
    RequestPath = "/css"
});

app.UseRouting();

// 4. Eerst authenticatie (wie ben je?), daarna autorisatie (wat mag je?)
app.UseAuthentication();
app.UseAuthorization();

// Voorkom browser-caching voor ingelogde pagina's zodat de Terug-knop na uitloggen niet werkt (US 1.5)
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
            context.Response.Headers["Pragma"] = "no-cache";
            context.Response.Headers["Expires"] = "0";
            return Task.CompletedTask;
        });
    }
    await next();
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();