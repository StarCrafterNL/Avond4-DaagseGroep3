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
                // gelijk aan RouteBeheerController; certificaten openen blijft alleen voor de routebeheerder (US 8.4, in de backend)
                "routebeheerder.html": ["routebeheerder", "voorzitter", "beheerder"],
                "dashboard.html": ["voorzitter", "beheerder"],
                // iedereen die taken kan krijgen; de voorzitter ziet het hele bord, de rest de eigen taken (US 11.3)
                "draaiboek.html": ["voorzitter", "beheerder", "routebeheerder", "penningmeester", "vrijwilliger"],
                "gebruikersbeheer.html": ["voorzitter", "beheerder"],
                "beheerder.html": ["voorzitter", "beheerder"],
                "vrijwilligersportaal.html": ["vrijwilliger", "voorzitter", "beheerder"]
            };

            // Controleer of de huidige pagina afgeschermd is (exacte bestandsnaam)
            for (const [pagina, toegestaneRollen] of Object.entries(paginaRechten)) {
                if (huidigePagina === pagina.toLowerCase()) {
                    if (!data.ingelogd) {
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

                // compacte knoppen per rol (plus de takenpagina) zodat de top-nav niet te breed wordt
                const takenLink = { tekst: "Mijn taken", url: "/clientapp/src/pages/draaiboek.html" };
                const rolConfig = {
                    "admin": [
                        { tekst: "Admin", url: "/clientapp/src/pages/admin.html" },
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "vrijwilliger": [
                        { tekst: "Vrijwilligers", url: "/clientapp/src/pages/vrijwilligersportaal.html" },
                        takenLink,
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "deelnemer": [
                        { tekst: "Mijn Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "routebeheerder": [
                        { tekst: "Routebeheer", url: "/clientapp/src/pages/routebeheerder.html" },
                        takenLink,
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "penningmeester": [
                        { tekst: "Financiën", url: "/clientapp/src/pages/penningmeester.html" },
                        takenLink,
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "voorzitter": [
                        { tekst: "Dashboard", url: "/clientapp/src/pages/dashboard.html" },
                        { tekst: "Draaiboek", url: "/clientapp/src/pages/draaiboek.html" },
                        // voorzitter en beheerder mogen ook routes beheren (zie paginaRechten hierboven)
                        { tekst: "Routebeheer", url: "/clientapp/src/pages/routebeheerder.html" },
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "beheerder": [
                        { tekst: "Beheer", url: "/clientapp/src/pages/beheerder.html" },
                        takenLink,
                        { tekst: "Routebeheer", url: "/clientapp/src/pages/routebeheerder.html" },
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ]
                };

                const portaalLinks = rolConfig[schoneRol] || [];
                const loginLink = document.querySelector('header nav a[href*="inlogpagina.html"], nav a[href*="inlogpagina.html"]');

                if (loginLink && portaalLinks.length > 0) {
                    const menuParent = loginLink.closest("ul") || loginLink.parentElement;

                    const voorbeeldLink = Array.from(menuParent.querySelectorAll("a"))
                        .find(a => !a.classList.contains("logo") && a !== loginLink) || loginLink;

                    portaalLinks.forEach(item => {
                        const bestandsnaam = item.url.split("/").pop().toLowerCase();
                        const bestaatAl = Array.from(menuParent.querySelectorAll("a"))
                            .some(a => (a.getAttribute("href") || "").toLowerCase().includes(bestandsnaam));

                        if (!bestaatAl) {
                            const link = document.createElement("a");
                            link.href = item.url;
                            link.textContent = item.tekst;
                            link.className = voorbeeldLink.className;
                            // niet als "huidige pagina" onderstrepen als de voorbeeldlink dat toevallig is
                            link.classList.remove("active");

                            if (menuParent.tagName === "UL" && loginLink.parentElement.tagName === "LI") {
                                const li = document.createElement("li");
                                li.className = loginLink.parentElement.className;
                                li.appendChild(link);
                                menuParent.insertBefore(li, loginLink.parentElement);
                            } else {
                                menuParent.insertBefore(link, loginLink);
                            }
                        }
                    });
                }

                // Vervang 'Login' door eigen Uitloggen-knop + gebruikersnaam (US 1.5)
                if (loginLink) {
                    const container = document.createElement("span");
                    container.style.display = "inline-flex";
                    container.style.alignItems = "center";
                    container.style.gap = "8px";

                    const naamLabel = document.createElement("span");
                    naamLabel.textContent = data.naam;
                    naamLabel.title = "Ingelogd als " + data.naam + " (" + data.rol + ")";
                    naamLabel.style.fontSize = "0.85rem";
                    naamLabel.style.opacity = "0.9";
                    naamLabel.style.color = "#ffffff"; // wit zoals de menulinks; "inherit" gaf donkergrijs op de groene balk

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

                    container.appendChild(naamLabel);
                    container.appendChild(uitlogKnop);
                    loginLink.replaceWith(container);
                }

                // Verberg 'Aanmelden' in het menu
                const aanmeldLink = document.querySelector('nav a[href*="aanmeldpagina.html"]');
                if (aanmeldLink && aanmeldLink.textContent.trim().toLowerCase() === "aanmelden") {
                    if (aanmeldLink.parentElement && aanmeldLink.parentElement.tagName === "LI") {
                        aanmeldLink.parentElement.style.display = "none";
                    } else {
                        aanmeldLink.style.display = "none";
                    }
                }
            }
        })
        .catch(function (error) {
            console.error("Fout bij ophalen van sessie:", error);
        });
});
