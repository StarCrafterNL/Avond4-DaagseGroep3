document.addEventListener("DOMContentLoaded", () => {
    fetch("/api/huidige-gebruiker")
        .then(res => res.json())
        .then(user => {
            if (!user.ingelogd) {
                window.location.replace("/clientapp/src/pages/inlogpagina.html");
                return;
            }
            if (user.naam) {
                const naamEl = document.getElementById("regelaarNaam");
                if (naamEl) naamEl.textContent = user.naam;
            }
            laadMijnIndeling();
        })
        .catch(() => {
            window.location.replace("/clientapp/src/pages/inlogpagina.html");
        });

    document.getElementById("refreshPlanningBtn")?.addEventListener("click", () => {
        laadMijnIndeling();
    });
});

async function laadMijnIndeling() {
    const loadingEl = document.getElementById("planningLoading");
    const geenIndelingEl = document.getElementById("geenIndelingMelding");
    const foutEl = document.getElementById("foutMelding");
    const containerEl = document.getElementById("planningContainer");

    loadingEl.hidden = false;
    geenIndelingEl.hidden = true;
    foutEl.hidden = true;
    containerEl.innerHTML = "";

    try {
        const res = await fetch("/api/vrijwilliger/mijn-indeling", {
            cache: "no-store"
        });

        loadingEl.hidden = true;

        if (res.status === 401) {
            window.location.replace("/clientapp/src/pages/inlogpagina.html");
            return;
        }

        if (!res.ok) {
            foutEl.hidden = false;
            return;
        }

        const data = await res.json();

        if (!data.heeftIndeling || !data.dagen || data.dagen.length === 0) {
            geenIndelingEl.hidden = false;
            return;
        }

        containerEl.innerHTML = data.dagen.map(dag => `
            <div class="dag-kaart">
                <div class="dag-header">
                    <h3 class="dag-titel">${escapeHtml(dag.dagNaam)}</h3>
                    <span class="small-muted dag-datum">${escapeHtml(dag.datumWeergave)}</span>
                </div>

                <div class="diensten-lijst">
                    ${dag.diensten.map(dienst => `
                        <div class="dienst-item ${dienst.isGevaarlijkKruispunt ? "gevaarlijk-kruispunt" : ""}">
                            <div class="dienst-bovenkant">
                                <span class="dienst-tijd">🕒 ${escapeHtml(dienst.tijdvak)}</span>
                                ${dienst.isGevaarlijkKruispunt
                                    ? '<span class="kruispunt-badge">Let op: druk kruispunt</span>'
                                    : ""}
                            </div>
                            <p class="dienst-post">📍 Post: ${escapeHtml(dienst.routepost)}</p>
                            <p class="small-muted dienst-omschrijving">
                                ${escapeHtml(dienst.omschrijving || "Geen aanvullende omschrijving opgegeven.")}
                            </p>
                        </div>
                    `).join("")}
                </div>
            </div>
        `).join("");
    } catch (err) {
        console.error("Fout bij ophalen verkeersplanning:", err);
        loadingEl.hidden = true;
        foutEl.hidden = false;
    }
}

function escapeHtml(tekst) {
    if (!tekst) return "";
    return String(tekst)
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#039;");
}