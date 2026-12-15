// Forceer herladen als de browser de pagina via de Terug-knop uit geheugen (bfcache) laadt (US 1.5)
window.addEventListener("pageshow", function (event) {
    if (event.persisted) {
        window.location.reload();
    }
});

document.addEventListener("DOMContentLoaded", function () {
    fetch("/api/huidige-gebruiker")
        .then(function (response) {
            return response.json();
        })
        .then(function (data) {
            const huidigPad = window.location.pathname.toLowerCase();
            const huidigePagina = huidigPad.split("/").pop();
            const schoneRol = (data.rol || "").trim().toLowerCase();

            // Exacte rechten op basis van de rollen in de database
            const paginaRechten = {
                "admin.html": ["admin"],
                "profiel.html": ["deelnemer", "vrijwilliger", "penningmeester", "routebeheerder", "voorzitter", "beheerder", "admin"],
                "penningmeester.html": ["penningmeester", "voorzitter", "beheerder"],
                "routebeheerder.html": ["routebeheerder", "voorzitter", "beheerder"],
                "dashboard.html": ["voorzitter", "beheerder"],
                // iedereen die taken kan krijgen; de voorzitter ziet het hele bord, de rest de eigen taken (US 11.3)
                "draaiboek.html": ["voorzitter", "beheerder", "routebeheerder", "penningmeester", "vrijwilliger"],
                "gebruikersbeheer.html": ["voorzitter", "beheerder"],
                "beheerder.html": ["voorzitter", "beheerder"],
                "vrijwilligersportaal.html": ["vrijwilliger", "voorzitter", "beheerder","penningmeester","routebeheerder"],
                "mijn-planning.html": ["vrijwilliger", "voorzitter", "beheerder", "admin"]
            };

            // Controleer of de huidige pagina afgeschermd is (exacte bestandsnaam)
            for (const [pagina, toegestaneRollen] of Object.entries(paginaRechten)) {
                if (huidigePagina === pagina.toLowerCase()) {
                    if (!data.ingelogd) {
                        if (huidigePagina === "vrijwilligersportaal.html") {
                            break;
                        }
                        window.location.replace("/clientapp/src/pages/inlogpagina.html");
                        return;
                    }
                    const heeftToegang = toegestaneRollen.some(r => r.trim().toLowerCase() === schoneRol);
                    if (!heeftToegang) {
                        alert("Geen toegang: jouw rol (" + data.rol + ") heeft geen rechten voor deze pagina.");
                        window.location.replace("/index.html");
                        return;
                    }
                }
            }

            if (data.ingelogd) {
                // Stuur ingelogde gebruiker vanaf inlogpagina door naar zijn rolpagina
                if (huidigePagina === "inlogpagina.html") {
                    if (schoneRol === "admin") {
                        window.location.replace("/clientapp/src/pages/admin.html");
                    } else if (schoneRol === "penningmeester") {
                        window.location.replace("/clientapp/src/pages/penningmeester.html");
                    } else if (schoneRol === "routebeheerder") {
                        window.location.replace("/clientapp/src/pages/routebeheerder.html");
                    } else if (schoneRol === "vrijwilliger") {
                        window.location.replace("/clientapp/src/pages/vrijwilligersportaal.html");
                    } else if (["voorzitter", "beheerder"].includes(schoneRol)) {
                        window.location.replace("/clientapp/src/pages/dashboard.html");
                    } else {
                        window.location.replace("/index.html");
                    }
                    return;
                }

                // Rol-specifieke beheerpagina's (Profiel zit nu op de naam van de gebruiker zelf)
                const takenLink = { tekst: "Mijn taken", url: "/clientapp/src/pages/draaiboek.html" };
                const rolConfig = {
                    "admin": [
                        { tekst: "Admin", url: "/clientapp/src/pages/admin.html" }
                    ],
                    "vrijwilliger": [
                        takenLink
                    ],
                    "deelnemer": [],
                    "routebeheerder": [
                        { tekst: "Routebeheer", url: "/clientapp/src/pages/routebeheerder.html" },
                        takenLink
                    ],
                    "penningmeester": [
                        { tekst: "Financiën", url: "/clientapp/src/pages/penningmeester.html" },
                        takenLink
                    ],
                    "voorzitter": [
                        { tekst: "Dashboard", url: "/clientapp/src/pages/dashboard.html" },
                        { tekst: "Draaiboek", url: "/clientapp/src/pages/draaiboek.html" },
                        { tekst: "Routebeheer", url: "/clientapp/src/pages/routebeheerder.html" }
                    ],
                    "beheerder": [
                        { tekst: "Beheer", url: "/clientapp/src/pages/beheerder.html" },
                        takenLink,
                        { tekst: "Routebeheer", url: "/clientapp/src/pages/routebeheerder.html" }
                    ]
                };

                const portaalLinks = rolConfig[schoneRol] || [];
                const loginLink = document.querySelector('header nav a[href*="inlogpagina.html"], nav a[href*="inlogpagina.html"]');
                // Penningmeester ziet alleen relevante navigatie
if (schoneRol === "penningmeester") {
    const toegestaneLinks = [
        "privacy.html",
        "inlogpagina.html",
        "penningmeester.html",
        "draaiboek.html",
        "profiel.html"
    ];

    document.querySelectorAll("#main-menu a").forEach(link => {
        const href = (link.getAttribute("href") || "").toLowerCase();

        if (!toegestaneLinks.some(pagina => href.includes(pagina))) {
            link.closest("li")?.remove();
        }
    });
}
                if (loginLink) {
                    const menuParent = loginLink.closest("ul") || loginLink.parentElement;
                    const voorbeeldLink = Array.from(menuParent.querySelectorAll("a"))
                        .find(a => !a.classList.contains("logo") && a !== loginLink) || loginLink;

                    // 1. Verwijder 'Login' en 'Aanmelden' uit het midden van de navigatiebalk
                    const loginItem = (menuParent.tagName === "UL" && loginLink.parentElement.tagName === "LI")
                        ? loginLink.parentElement
                        : loginLink;
                    loginItem.remove();

                    const aanmeldLink = menuParent.querySelector('a[href*="aanmeldpagina.html"]');
                    if (aanmeldLink) {
                        const aanmeldItem = (menuParent.tagName === "UL" && aanmeldLink.parentElement.tagName === "LI")
                            ? aanmeldLink.parentElement
                            : aanmeldLink;
                        aanmeldItem.remove();
                    }

                    // 2. Voeg eventuele rol-links (zoals Routebeheer/Admin) toe achteraan na Home
                    portaalLinks.forEach(item => {
                        const bestandsnaam = item.url.split("/").pop().toLowerCase();
                        const bestaatAl = Array.from(menuParent.querySelectorAll("a"))
                            .some(a => (a.getAttribute("href") || "").toLowerCase().includes(bestandsnaam));

                        if (!bestaatAl) {
                            const link = document.createElement("a");
                            link.href = item.url;
                            link.textContent = item.tekst;
                            link.className = voorbeeldLink.className;
                            link.classList.remove("active");

                            if (huidigePagina === bestandsnaam) {
                                link.classList.add("active");
                                link.setAttribute("aria-current", "page");
                            }

                            if (menuParent.tagName === "UL") {
                                const li = document.createElement("li");
                                li.appendChild(link);
                                menuParent.appendChild(li);
                            } else {
                                menuParent.appendChild(link);
                            }
                        }
                    });

                    // 3. Gebruikersnaam als klikbare profiellink + Uitloggen-knop helemaal achteraan
                    const container = document.createElement("span");
                    container.style.display = "inline-flex";
                    container.style.alignItems = "center";
                    container.style.gap = "10px";

                    const profielLink = document.createElement("a");
                    profielLink.href = "/clientapp/src/pages/profiel.html";
                    profielLink.textContent = data.naam;
                    profielLink.title = "Mijn profiel bekijken (" + data.rol + ")";
                    profielLink.className = voorbeeldLink.className;
                    profielLink.classList.remove("active");

                    if (huidigePagina === "profiel.html") {
                        profielLink.classList.add("active");
                        profielLink.setAttribute("aria-current", "page");
                    }

                    const uitlogKnop = document.createElement("button");
                    uitlogKnop.type = "button";
                    uitlogKnop.textContent = "Uitloggen";
                    uitlogKnop.style.backgroundColor = "#dc3545";
                    uitlogKnop.style.color = "#ffffff";
                    uitlogKnop.style.border = "none";
                    uitlogKnop.style.padding = "5px 12px";
                    uitlogKnop.style.borderRadius = "6px";
                    uitlogKnop.style.fontSize = "0.85rem";
                    uitlogKnop.style.fontWeight = "600";
                    uitlogKnop.style.cursor = "pointer";

                    uitlogKnop.addEventListener("mouseenter", function () {
                        uitlogKnop.style.backgroundColor = "#bb2d3b";
                    });
                    uitlogKnop.addEventListener("mouseleave", function () {
                        uitlogKnop.style.backgroundColor = "#dc3545";
                    });

                    uitlogKnop.addEventListener("click", function () {
                        fetch("/uitloggen", { method: "GET", credentials: "same-origin" })
                            .finally(function () {
                                window.location.replace("/index.html");
                            });
                    });

                    container.appendChild(profielLink);
                    container.appendChild(uitlogKnop);

                    if (menuParent.tagName === "UL") {
                        const li = document.createElement("li");
                        li.appendChild(container);
                        menuParent.appendChild(li);
                    } else {
                        menuParent.appendChild(container);
                    }
                }
            }
        })
        .catch(function (error) {
            console.error("Fout bij ophalen van sessie:", error);
        });
});