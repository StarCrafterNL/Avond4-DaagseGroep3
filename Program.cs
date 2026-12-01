using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;
using Avond4DaagseEfCore.Models;
using Avond4Daagse.Services;

// Stelt de hoofdmap in als webmap (voor GitHub Pages compatibiliteit)
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = "."
});

// 1. Add services to the container.
builder.Services.AddControllersWithViews();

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

// Standaard rollen seeden in de database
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
            new Rol { Naam = "Scholen" }
        );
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
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Laadt index.html en alle mappen (css, js, image, clientapp) direct vanuit de hoofdmap
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();

// 4. Eerst authenticatie (wie ben je?), daarna autorisatie (wat mag je?)
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();