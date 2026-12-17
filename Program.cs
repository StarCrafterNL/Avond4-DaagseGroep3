using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;
using Avond4Daagse.Services;
using Avond4Daagse.Models;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = "."
});

// 1. Services registreren
builder.Services.AddControllersWithViews();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 2. Database context (SQL Server buiten de testomgeving)
if (!builder.Environment.IsEnvironment("Testing"))
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseSqlServer(connectionString));
}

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

        // Voor /api-verzoeken geen redirect naar de inlogpagina maar een statuscode,
        // zodat fetch() in de frontend 401 (niet ingelogd) of 403 (verkeerde rol) krijgt
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            else
                context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
            else
                context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// 4. Database migraties & initiële data seeden
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (app.Environment.IsEnvironment("Testing"))
        db.Database.EnsureCreated();
    else
        db.Database.Migrate();

    // Rollen aanvullen indien nodig
    string[] vereisteRollen = ["Deelnemer", "Beheerder", "Penningmeester", "Routebeheerder", "Voorzitter", "Scholen", "Vrijwilliger", "Admin"];
    foreach (var rolNaam in vereisteRollen)
    {
        if (!db.Rollen.Any(r => r.Naam == rolNaam))
            db.Rollen.Add(new Rol { Naam = rolNaam });
    }
    db.SaveChanges();

    // Zorg dat het Admin-account bestaat in Gebruikers
    var adminGebruiker = db.Gebruikers.FirstOrDefault(g => g.Email == "admin@test.nl");
    if (adminGebruiker == null)
    {
        adminGebruiker = new Gebruiker
        {
            Naam = "Sanne Admin",
            Email = "admin@test.nl",
            WachtwoordHash = Avond4Daagse.Services.PasswordService.Hash("Test1234!"),
            Rol = "Admin"
        };
        db.Gebruikers.Add(adminGebruiker);
        db.SaveChanges();
    }

    // Testaccounts voor scholen (alleen lokaal).
if (app.Environment.IsDevelopment())
{
    if (!db.Gebruikers.Any(g => g.Email == "schoola@test.nl"))
    {
        db.Gebruikers.Add(new Gebruiker
        {
            Naam = "Basisschool De Regenboog",
            Contactpersoon = "Juf Linda",
            Email = "schoola@test.nl",
            WachtwoordHash = PasswordService.Hash("Test1234!"),
            Rol = "Scholen"
        });
    }

    if (!db.Gebruikers.Any(g => g.Email == "schoolb@test.nl"))
    {
        db.Gebruikers.Add(new Gebruiker
        {
            Naam = "Obs Het Kompas",
            Contactpersoon = "Meester Karim",
            Email = "schoolb@test.nl",
            WachtwoordHash = PasswordService.Hash("Test1234!"),
            Rol = "Scholen"
        });
    }

    db.SaveChanges();
}

    // Testaccount voor de routebeheerder (alleen lokaal, nooit op de echte server).
    // Het wachtwoord wordt met BCrypt gehasht, net als bij registreren.
    if (app.Environment.IsDevelopment() && !db.Gebruikers.Any(g => g.Email == "routebeheerder@avond4daagse.nl"))
    {
        db.Gebruikers.Add(new Gebruiker
        {
            Naam = "Routebeheerder",
            Email = "routebeheerder@avond4daagse.nl",
            WachtwoordHash = PasswordService.Hash("Route1234!"),
            Rol = "Routebeheerder"
        });
        db.SaveChanges();
    }

    // Testvrijwilliger (alleen lokaal), zodat je draaiboektaken aan een vrijwilliger kunt toewijzen (US 11.2).
    // De andere testaccounts worden verderop aangemaakt; wachtwoord overal Test1234!
    if (app.Environment.IsDevelopment() && !db.Gebruikers.Any(g => g.Email == "vrijwilliger@test.nl"))
    {
        db.Gebruikers.Add(new Gebruiker
        {
            Naam = "Vera Vrijwilliger",
            Email = "vrijwilliger@test.nl",
            WachtwoordHash = PasswordService.Hash("Test1234!"),
            Rol = "Vrijwilliger"
        });
        db.SaveChanges();
    }

    // Standaard evenement aanmaken indien leeg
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

    var standaardEvenement = db.Evenementen.OrderBy(e => e.Id).FirstOrDefault();
    int? standaardEvenementId = standaardEvenement?.Id;

    if (!db.Routes.Any())
    {
        // gekoppeld aan alle dagen van het evenement hierboven, zodat ze op de routespagina staan
        var dagen = db.EvenementDagen.ToList();
        const string pdfMap = "/uploads/routes";

        db.Routes.AddRange(
            new Avond4DaagseEfCore.Models.Route { Titel = "2,5 km Korte route", AfstandKm = 2.5m, StartTijd = new TimeOnly(17, 30), StartLocatie = "Malieveld Noord", RouteBestandPad = $"{pdfMap}/route-2-5km.pdf", EvenementDagen = dagen.ToList() },
            new Avond4DaagseEfCore.Models.Route { Titel = "5 km Parkroute", AfstandKm = 5, StartTijd = new TimeOnly(18, 0), StartLocatie = "Malieveld Noord", RouteBestandPad = $"{pdfMap}/route-5km.pdf", EvenementDagen = dagen.ToList() },
            new Avond4DaagseEfCore.Models.Route { Titel = "10 km Duinroute", AfstandKm = 10, StartTijd = new TimeOnly(18, 0), StartLocatie = "Malieveld Zuid", RouteBestandPad = $"{pdfMap}/route-10km.pdf", EvenementDagen = dagen.ToList() },
            new Avond4DaagseEfCore.Models.Route { Titel = "15 km Kustroute", AfstandKm = 15, StartTijd = new TimeOnly(17, 30), StartLocatie = "Malieveld Hoofdingang", RouteBestandPad = $"{pdfMap}/route-15km.pdf", EvenementDagen = dagen.ToList() }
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
        foreach (var tv in db.Tijdvakken.Where(t => t.EvenementId == null))
            tv.EvenementId = standaardEvenement.Id;

        foreach (var rp in db.Routeposten.Where(r => r.EvenementId == null))
            rp.EvenementId = standaardEvenement.Id;

        foreach (var cert in db.VerkeersregelaarCertificaten.Where(c => c.EvenementId == null))
            cert.EvenementId = standaardEvenement.Id;

        // Zorg dat ook de Admin gekoppeld is aan het standaard evenement zodat hij zichtbaar is in het overzicht
        if (!db.EvenementGebruikers.Any(eg => eg.EvenementId == standaardEvenement.Id && eg.GebruikerId == adminGebruiker.Id && eg.Rol == "Admin"))
        {
            db.EvenementGebruikers.Add(new EvenementGebruiker
            {
                EvenementId = standaardEvenement.Id,
                GebruikerId = adminGebruiker.Id,
                Rol = "Admin"
            });
        }

        // Seed de overige test-rollen indien EvenementGebruikers verder nog leeg is
        if (!db.EvenementGebruikers.Any(eg => eg.Rol != "Admin"))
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
        }

        db.SaveChanges();
    }
}

// 5. HTTP request pipeline configureren
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (!app.Environment.IsEnvironment("Testing"))
{
    app.UseHttpsRedirection();
}

// Blokkeer directe toegang tot gevoelige servermappen en bronbestanden
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? "";
    if (path.StartsWith("/App_Data", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
        path.Contains("appsettings", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(
        Path.Combine(builder.Environment.ContentRootPath, "clientapp")),
    RequestPath = "/clientapp"
});

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(
        Path.Combine(builder.Environment.ContentRootPath, "css")),
    RequestPath = "/css"
});

app.UseRouting();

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

public partial class Program { }
