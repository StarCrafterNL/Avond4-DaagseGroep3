using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;
using Avond4Daagse.Services;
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

// Standaard rollen, evenementen, tijdvakken en routeposten seeden in de database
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
            new Rol { Naam = "Vrijwilliger" }
        );
        db.SaveChanges();
    }
    else if (!db.Rollen.Any(r => r.Naam == "Vrijwilliger"))
    {
        db.Rollen.Add(new Rol { Naam = "Vrijwilliger" });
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

    // Testaccounts ook in de database (alleen lokaal), zodat je taken aan ze kunt toewijzen (US 11.2).
    // De eerste vier staan ook hardcoded in AccountController; wachtwoord overal Test1234!
    if (app.Environment.IsDevelopment())
    {
        var testAccounts = new[]
        {
            new { Naam = "Piet Penningmeester", Email = "penningmeester@test.nl", Rol = "Penningmeester" },
            new { Naam = "Rik Routebeheerder", Email = "route@test.nl", Rol = "Routebeheerder" },
            new { Naam = "Bram Voorzitter", Email = "bestuur@test.nl", Rol = "Voorzitter" },
            new { Naam = "Bea Beheerder", Email = "beheerder@test.nl", Rol = "Beheerder" },
            new { Naam = "Vera Vrijwilliger", Email = "vrijwilliger@test.nl", Rol = "Vrijwilliger" }
        };

        foreach (var account in testAccounts.Where(a => !db.Gebruikers.Any(g => g.Email == a.Email)))
        {
            db.Gebruikers.Add(new Gebruiker
            {
                Naam = account.Naam,
                Email = account.Email,
                WachtwoordHash = PasswordService.Hash("Test1234!"),
                Rol = account.Rol
            });
        }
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
            new Tijdvak { Datum = new DateTime(2027, 6, 2), DagNaam = "Avond 1 (Woensdag 2 juni)", Tijdslot = "17:00 - 19:30", TaakOmschrijving = "Startpost & Inschrijfbalie" },
            new Tijdvak { Datum = new DateTime(2027, 6, 2), DagNaam = "Avond 1 (Woensdag 2 juni)", Tijdslot = "19:30 - 21:30", TaakOmschrijving = "Verkeersregelaar & Finish" },
            new Tijdvak { Datum = new DateTime(2027, 6, 3), DagNaam = "Avond 2 (Donderdag 3 juni)", Tijdslot = "17:00 - 19:30", TaakOmschrijving = "Startpost & Rustlocatie" },
            new Tijdvak { Datum = new DateTime(2027, 6, 3), DagNaam = "Avond 2 (Donderdag 3 juni)", Tijdslot = "19:30 - 21:30", TaakOmschrijving = "Bezemwagen & Finish" },
            new Tijdvak { Datum = new DateTime(2027, 6, 4), DagNaam = "Avond 3 (Vrijdag 4 juni)", Tijdslot = "17:00 - 19:30", TaakOmschrijving = "Startpost & Verkeersregelaar" },
            new Tijdvak { Datum = new DateTime(2027, 6, 4), DagNaam = "Avond 3 (Vrijdag 4 juni)", Tijdslot = "19:30 - 21:30", TaakOmschrijving = "Rustlocatie & Finish" },
            new Tijdvak { Datum = new DateTime(2027, 6, 5), DagNaam = "Avond 4 (Zaterdag 5 juni - Intocht)", Tijdslot = "17:00 - 19:30", TaakOmschrijving = "Begeleiding Intocht" },
            new Tijdvak { Datum = new DateTime(2027, 6, 5), DagNaam = "Avond 4 (Zaterdag 5 juni - Intocht)", Tijdslot = "19:30 - 22:00", TaakOmschrijving = "Medaille-uitreiking & Afsluiting" }
        );
        db.SaveChanges();
    }

    // Seed routeposten / kruispunten voor verkeersregelaars
    if (!db.Routeposten.Any())
    {
        db.Routeposten.AddRange(
            new Routepost { Naam = "Post 1: Kruising Koningskade / Korte Voorhout", LocatieOmschrijving = "Druk tram- en autokruispunt nabij start", IsGevaarlijkKruispunt = true },
            new Routepost { Naam = "Post 2: Oversteek Zuid-Hollandlaan", LocatieOmschrijving = "Hoofdweg oversteek richting Haagse Bos", IsGevaarlijkKruispunt = true },
            new Routepost { Naam = "Post 3: Kruising Benoordenhoutseweg", LocatieOmschrijving = "Tweebaansweg met fietspad", IsGevaarlijkKruispunt = true },
            new Routepost { Naam = "Post 4: Oversteek Scheveningseweg", LocatieOmschrijving = "Trambaan en doorgaand verkeer", IsGevaarlijkKruispunt = true },
            new Routepost { Naam = "Post 5: Finishgebied Malieveld", LocatieOmschrijving = "Begeleiding intocht en voetgangersstroom", IsGevaarlijkKruispunt = false }
        );
        db.SaveChanges();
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