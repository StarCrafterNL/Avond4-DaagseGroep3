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
                    if (schoneRol === "penningmeester") {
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

                // Verander 'Login' naar 'Uitloggen (Naam)' in het menu
                const loginLink = document.querySelector('nav a[href$="inlogpagina.html"]');
                if (loginLink) {
                    loginLink.textContent = "Uitloggen (" + data.naam + ")";
                    loginLink.href = "/uitloggen";
                }

                // Verberg 'Aanmelden' in het menu
                const aanmeldLink = document.querySelector('nav a[href$="aanmeldpagina.html"]');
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