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
                "draaiboek.html": ["voorzitter", "beheerder", "routebeheerder"],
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
                        window.location.replace("/clientapp/src/pages/Dashboard.html");
                    } else {
                        window.location.replace("/index.html");
                    }
                    return;
                }

                // compacte hoofdknop per rol zodat de top-nav nooit te breed wordt
                const rolConfig = {
                    "admin": [
                        { tekst: "Admin", url: "/clientapp/src/pages/admin.html" },
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "vrijwilliger": [
                        { tekst: "Vrijwilligers", url: "/clientapp/src/pages/vrijwilligersportaal.html" },
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "deelnemer": [
                        { tekst: "Mijn Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "routebeheerder": [
                        { tekst: "Routebeheer", url: "/clientapp/src/pages/routebeheerder.html" },
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "penningmeester": [
                        { tekst: "Financiën", url: "/clientapp/src/pages/penningmeester.html" },
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "voorzitter": [
                        { tekst: "Dashboard", url: "/clientapp/src/pages/Dashboard.html" },
                        { tekst: "Profiel", url: "/clientapp/src/pages/profiel.html" }
                    ],
                    "beheerder": [
                        { tekst: "Beheer", url: "/clientapp/src/pages/beheerder.html" },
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

                // Houd 'Uitloggen' kort (met naam in tooltip) zodat het menu compact blijft
                if (loginLink) {
                    loginLink.textContent = "Uitloggen";
                    loginLink.title = "Ingelogd als " + data.naam + " (" + data.rol + ")";
                    loginLink.href = "/uitloggen";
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