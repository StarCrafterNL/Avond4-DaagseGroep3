"use strict";

/* Routebeheer: routes toevoegen, bewerken, archiveren, verwijderen en het routeoverzicht tonen.
   Praat met de API in Controllers/RouteBeheerController.cs (/api/routes),
   dus deze pagina werkt alleen via dotnet run, niet via Live Server.
   De server controleert alle invoer; hier tonen we alleen de foutmeldingen. */

const MAX_PDF_BYTES = 10 * 1024 * 1024; // zelfde limiet als op de server

// elementen
const addButton = document.getElementById("route-toevoegen");
const messageEl = document.getElementById("route-melding");
const tableEl = document.getElementById("routes-tabel");
const listEl = document.getElementById("routes-lijst");
const emptyEl = document.getElementById("routes-leeg");
const filterEl = document.getElementById("routes-filter");
const countEl = document.getElementById("routes-aantal");

const dialog = document.getElementById("route-dialog");
const form = document.getElementById("route-form");
const dialogTitle = document.getElementById("route-dialog-titel");
const formErrorEl = document.getElementById("route-fout");
const startTimeEl = document.getElementById("route-starttijd");
const eventEl = document.getElementById("route-evenement");
const daysEl = document.getElementById("route-dagen");
const pdfEl = document.getElementById("route-pdf");
const pdfNameEl = document.getElementById("pdf-naam");
const pdfRemoveButton = document.getElementById("pdf-verwijder");
const pdfDeleteInput = document.getElementById("pdf-verwijderen");
const saveButton = document.getElementById("route-opslaan");
const cancelButton = document.getElementById("route-annuleer");

const confirmDialog = document.getElementById("bevestig-dialog");
const confirmText = document.getElementById("bevestig-tekst");
const confirmYes = document.getElementById("bevestig-ja");

// opnieuw opzoeken, want de vakjes voor de dagen worden pas later toegevoegd
const getFields = () => Array.from(form.querySelectorAll("input, textarea, select"));

// evenementen met hun dagen, geladen uit /api/routes/evenementen
let events = [];

// alle routes uit /api/routes; het dagfilter toont daar een deel van
let allRoutes = [];

// de route die in het formulier bewerkt wordt; null betekent een nieuwe route toevoegen
let editingRoute = null;

// naam van de PDF die de bewerkte route al heeft; null als er geen is of als die is weggehaald
let currentPdfName = null;

// archiveren en verwijderen mag alleen de routebeheerder (de server controleert dit ook)
let isRoutebeheerder = false;

function makeElement(tag, className, text) {
    const el = document.createElement(tag);
    if (className) el.className = className;
    if (text !== undefined) el.textContent = text;
    return el;
}

// 2.5 (uit de database) wordt "2,5 km"
function formatDistance(km) {
    return `${Number(km).toLocaleString("nl-NL", { maximumFractionDigits: 2 })} km`;
}

// "2026-06-02T00:00:00" wordt "di 2 jun"
function formatDate(isoDate) {
    return new Date(isoDate).toLocaleDateString("nl-NL", {
        weekday: "short",
        day: "numeric",
        month: "short",
    });
}

const formatDay = (day) => `Dag ${day.dagNummer} (${formatDate(day.datum)})`;

// "2026-12-01T10:37:27Z" (UTC) wordt "1 dec 2026, 11:37" in Nederlandse tijd
function formatDateTime(isoDate) {
    return new Date(isoDate).toLocaleString("nl-NL", {
        day: "numeric",
        month: "short",
        year: "numeric",
        hour: "2-digit",
        minute: "2-digit",
    });
}

// uploads hebben een GUID als bestandsnaam; oudere routes zonder opgeslagen naam tonen het laatste deel van het pad
const getPdfName = (route) => route.pdfNaam ?? route.pdf.split("/").pop();

let messageTimer;
function showMessage(text) {
    messageEl.textContent = text;
    clearTimeout(messageTimer);
    messageTimer = setTimeout(() => {
        messageEl.textContent = "";
    }, 5000);
}

// routeoverzicht

/* elke cel krijgt een data-label; op telefoon wordt de tabel een lijst met kaarten
   en toont de CSS dat label als kopje (zie css/routebeheer.scss) */
function makeCell(label, content) {
    const cell = makeElement("td");
    cell.dataset.label = label;
    cell.append(content);
    return cell;
}

/* knop in de kolom Acties. Het icoon is alleen decoratie; schermlezers horen bijv. "Bewerken: <naam>".
   De klik wordt afgehandeld door de listener op de tabel (zie "knoppen in de tabel"). */
function makeActionButton(route, action, icon, text, extraClass = "") {
    const button = makeElement("button", `routebeheer__knop routebeheer__knop--licht routebeheer__knop--klein ${extraClass}`);
    button.type = "button";
    button.dataset.action = action;
    button.dataset.id = route.id;
    button.setAttribute("aria-label", `${text}: ${route.naam}`);
    const iconEl = makeElement("span", "", `${icon} `);
    iconEl.setAttribute("aria-hidden", "true");
    button.append(iconEl, text);
    return button;
}

/* welke knoppen een route krijgt:
   - bewerken: iedereen met toegang, maar niet in het archief (dat blijft zoals het was)
   - archiveren / terugzetten: alleen de routebeheerder
   - verwijderen: alleen de routebeheerder, en alleen als de server zegt dat het mag
     (nog niet gelopen en geen inschrijvingen), anders blijft archiveren over */
function makeActions(route) {
    const actions = makeElement("div", "routebeheer__acties-cel");

    if (!route.gearchiveerd) actions.append(makeActionButton(route, "edit", "✎", "Bewerken"));
    if (isRoutebeheerder) {
        actions.append(route.gearchiveerd
            ? makeActionButton(route, "restore", "↺", "Terugzetten")
            : makeActionButton(route, "archive", "🗄", "Archiveren"));
        if (route.kanVerwijderen) {
            actions.append(makeActionButton(route, "delete", "✕", "Verwijderen", "routebeheer__knop--gevaar"));
        }
    }

    return actions.childElementCount > 0 ? actions : "Geen";
}

function renderRoutes(routes) {
    tableEl.hidden = routes.length === 0;
    emptyEl.hidden = routes.length > 0;
    emptyEl.textContent = filterEl.value === "archief"
        ? "Het archief is leeg."
        : allRoutes.length === 0 ? "Nog geen routes." : "Geen routes voor deze selectie.";

    listEl.replaceChildren(...routes.map((route) => {
        let pdf = "Geen";
        if (route.pdf) {
            pdf = makeElement("a", "", "Bekijk PDF");
            pdf.href = route.pdf;
            pdf.target = "_blank";
            pdf.rel = "noopener";
        }

        const row = makeElement("tr");
        row.append(
            makeCell("Naam", route.naam),
            makeCell("Evenement", route.evenement ?? "Geen"),
            makeCell("Afstand", formatDistance(route.afstandKm)),
            makeCell("Starttijd", route.startTijd),
            makeCell("Dagen", route.dagen.length > 0 ? route.dagen.map(formatDay).join(", ") : "Niet gekoppeld"),
            makeCell("Routebeschrijving", route.beschrijving || "Geen"),
            makeCell("PDF", pdf),
            makeCell("Laatst gewijzigd", formatDateTime(route.laatstGewijzigd)),
            makeCell("Acties", makeActions(route))
        );
        return row;
    }));
}

/* filterwaarden: "alle", "geen" (niet gekoppeld), "dag-<id>" voor één evenementdag of "archief".
   Gearchiveerde routes staan alleen onder "archief"; de andere filters tonen de actieve routes.
   Dagen op id en niet op datum, zodat dagen van verschillende evenementen niet door elkaar lopen. */
function applyFilter() {
    const filter = filterEl.value;
    const activeRoutes = allRoutes.filter((route) => !route.gearchiveerd);
    let routes = activeRoutes;

    if (filter === "archief") {
        routes = allRoutes.filter((route) => route.gearchiveerd);
    } else if (filter === "geen") {
        routes = activeRoutes.filter((route) => route.dagen.length === 0);
    } else if (filter.startsWith("dag-")) {
        const dayId = Number(filter.slice(4));
        routes = activeRoutes.filter((route) => route.dagen.some((day) => day.id === dayId));
    }

    renderRoutes(routes);
    if (filter === "archief") {
        countEl.textContent = `${routes.length} ${routes.length === 1 ? "route" : "routes"} in het archief`;
    } else if (filter === "alle") {
        countEl.textContent = `${activeRoutes.length} ${activeRoutes.length === 1 ? "route" : "routes"}`;
    } else {
        countEl.textContent = `${routes.length} van ${activeRoutes.length} routes`;
    }
}

// rol ophalen, zodat archiveren en verwijderen alleen bij de routebeheerder in beeld komen
async function loadRole() {
    try {
        const response = await fetch("/api/huidige-gebruiker");
        const user = await response.json();
        isRoutebeheerder = (user.rol ?? "").toLowerCase() === "routebeheerder";
        applyFilter();
    } catch (error) {
        // zonder rol geen knoppen voor archiveren en verwijderen
    }
}

// een groep per evenement in het filter, tussen "Alle dagen" en "Niet gekoppeld"
function fillFilterOptions() {
    const groups = events
        .filter((event) => event.dagen.length > 0)
        .map((event) => {
            const group = document.createElement("optgroup");
            group.label = event.naam;
            group.append(...event.dagen.map((day) => new Option(formatDay(day), `dag-${day.id}`)));
            return group;
        });

    filterEl.querySelectorAll("optgroup").forEach((group) => group.remove());
    filterEl.querySelector('option[value="geen"]').before(...groups);
}

async function loadRoutes() {
    try {
        const response = await fetch("/api/routes");
        if (!response.ok) {
            showMessage("Het routeoverzicht kon niet worden geladen.");
            return;
        }
        allRoutes = await response.json();
        applyFilter();
    } catch (error) {
        showMessage("Geen verbinding met de server.");
    }
}

// formulier

// vult de keuzelijst met evenementen; de dagen volgen via renderDayOptions()
async function loadEvents() {
    try {
        const response = await fetch("/api/routes/evenementen");
        if (!response.ok) return;
        events = await response.json();
        eventEl.replaceChildren(...events.map((event) => new Option(event.naam, event.id)));
        renderDayOptions();
        fillFilterOptions();
    } catch (error) {
        // het formulier toont dan "Er zijn nog geen evenementen"
    }
}

// een vakje per dag van het gekozen evenement (name="DagIds", zodat de server een lijst krijgt)
function renderDayOptions() {
    const event = events.find((e) => String(e.id) === eventEl.value);
    if (!event || event.dagen.length === 0) {
        daysEl.replaceChildren(makeElement("p", "veld__hint", "Er zijn nog geen evenementen met dagen. Vraag het bestuur om die aan te maken."));
        return;
    }

    daysEl.replaceChildren(...event.dagen.map((day) => {
        const checkbox = makeElement("input");
        checkbox.type = "checkbox";
        checkbox.name = "DagIds";
        checkbox.value = day.id;

        const label = makeElement("label", "veld__vakje");
        label.append(checkbox, formatDay(day));
        return label;
    }));
}

/* gekoppelde dagen die al voorbij zijn vastzetten, net als op de server (historie blijft intact).
   Niet met "disabled": een uitgeschakeld vakje wordt niet meegestuurd, en dan zou de server
   denken dat de dag ontkoppeld wordt. Daarom de klik tegenhouden. */
function lockPastDays(route) {
    const today = new Date().toLocaleDateString("sv-SE"); // "jjjj-mm-dd" in lokale tijd
    const pastIds = route.dagen
        .filter((day) => day.datum.slice(0, 10) < today)
        .map((day) => String(day.id));

    daysEl.querySelectorAll('input[name="DagIds"]').forEach((checkbox) => {
        if (!pastIds.includes(checkbox.value)) return;

        checkbox.setAttribute("aria-disabled", "true");
        checkbox.addEventListener("click", (event) => event.preventDefault());

        const label = checkbox.closest("label");
        label.classList.add("veld__vakje--vast");
        label.title = "Deze dag is al voorbij en blijft gekoppeld";
    });
}

/* zet automatisch een ":" na de uren, dus 1830 typen geeft 18:30.
   Een 0 ervoor als het uur maar één cijfer kan zijn: "830" (een uur begint nooit met 3-9)
   of "8:" (zelf de dubbele punt getypt) wordt 08:30. */
function formatTimeInput() {
    const typed = startTimeEl.value;
    let digits = typed.replace(/\D/g, "");
    if (/^[3-9]/.test(digits) || /^\d:/.test(typed)) digits = `0${digits}`;
    digits = digits.slice(0, 4);

    startTimeEl.value = digits.length > 2 ? `${digits.slice(0, 2)}:${digits.slice(2)}` : digits;
}

function clearErrors() {
    formErrorEl.textContent = "";
    getFields().forEach((field) => {
        field.removeAttribute("aria-invalid");
        // niet elk veld heeft een eigen foutmelding (bijv. "Huidige PDF verwijderen")
        const errorEl = document.getElementById(`fout-${field.name}`);
        if (errorEl) errorEl.textContent = "";
    });
}

/* toont de foutmeldingen van de server bij het juiste veld.
   errors komt uit de 400-response van ASP.NET: { "Naam": ["Vul een naam in."], ... };
   de sleutel is de veldnaam (soms met "invoer." ervoor), dus we vergelijken met het name-attribuut.
   Meldingen zonder bijpassend veld komen bovenaan het formulier. */
function showErrors(errors) {
    let firstInvalid;
    const fields = getFields();

    for (const [key, messages] of Object.entries(errors)) {
        const name = key.split(".").pop().toLowerCase();
        const field = fields.find((f) => f.name.toLowerCase() === name);

        const fieldErrorEl = field && document.getElementById(`fout-${field.name}`);
        if (fieldErrorEl) {
            fieldErrorEl.textContent = messages.join(" ");
            field.setAttribute("aria-invalid", "true");
            firstInvalid ??= field;
        } else {
            formErrorEl.textContent = messages.join(" ");
        }
    }

    if (firstInvalid) firstInvalid.focus();
}

// snelle controle vooraf, zodat een groot of verkeerd bestand niet eerst helemaal wordt geüpload
function checkPdf(file) {
    if (!file) return null;
    if (!file.name.toLowerCase().endsWith(".pdf")) return "Alleen PDF-bestanden zijn toegestaan.";
    if (file.size > MAX_PDF_BYTES) return "Het bestand is te groot (maximaal 10 MB).";
    return null;
}

/* toont in de bestandskiezer wat er bij opslaan bewaard wordt:
   een net gekozen bestand, anders de huidige PDF van de route, anders "Geen bestand gekozen" */
function updatePdfDisplay() {
    const name = pdfEl.files[0]?.name ?? currentPdfName;
    pdfNameEl.textContent = name ?? "Geen bestand gekozen";
    pdfNameEl.classList.toggle("bestandkiezer__naam--leeg", !name);
    pdfRemoveButton.hidden = !name;
}

// direct na het kiezen controleren
function onPdfChange() {
    const pdfErrorEl = document.getElementById("fout-Pdf");
    const error = checkPdf(pdfEl.files[0]);

    pdfErrorEl.textContent = error ?? "";
    if (error) pdfEl.setAttribute("aria-invalid", "true");
    else pdfEl.removeAttribute("aria-invalid");

    updatePdfDisplay();
}

/* het kruisje haalt weg wat er staat: eerst een net gekozen bestand
   (dan komt de huidige PDF weer terug), daarna de huidige PDF van de route zelf */
function removePdf() {
    if (pdfEl.files.length > 0) {
        pdfEl.value = ""; // een bestandsveld kan alleen zo weer leeg gemaakt worden
    } else {
        currentPdfName = null;
        pdfDeleteInput.value = "true";
    }

    onPdfChange();
    pdfEl.focus();
}

/* opent het formulier leeg (toevoegen) of ingevuld met een bestaande route (bewerken).
   De API geeft geen evenement-id terug, dus dat zoeken we op via de eerste gekoppelde dag. */
function openForm(route = null) {
    editingRoute = route;
    form.reset();
    clearErrors();
    dialogTitle.textContent = route ? "Route bewerken" : "Route toevoegen";

    if (route) {
        form.elements.Naam.value = route.naam;
        form.elements.AfstandKm.value = route.afstandKm;
        form.elements.StartTijd.value = route.startTijd;
        form.elements.Beschrijving.value = route.beschrijving ?? "";

        const firstDayId = route.dagen[0]?.id;
        const event = events.find((e) => e.dagen.some((day) => day.id === firstDayId));
        if (event) eventEl.value = event.id;
    }

    renderDayOptions(); // reset() zet het evenement terug, dus de dagen opnieuw tonen
    if (route) {
        const dayIds = route.dagen.map((day) => String(day.id));
        daysEl.querySelectorAll('input[name="DagIds"]').forEach((checkbox) => {
            checkbox.checked = dayIds.includes(checkbox.value);
        });
        lockPastDays(route);
    }

    // reset() zet een verborgen veld niet terug, dus zelf doen
    pdfDeleteInput.value = "false";
    currentPdfName = route?.pdf ? getPdfName(route) : null;
    updatePdfDisplay();

    dialog.showModal();
}

/* eigen vervanger voor confirm(): toont de bevestigingsdialoog en geeft een Promise die true
   (bevestigd) of false oplevert. De knoppen staan in een <form method="dialog">, dus de gekozen
   knop zet zijn value in returnValue; eerst leegmaken, zodat Escape niet een oude "ja" oplevert. */
function confirmAction(text, buttonText, dangerous) {
    confirmText.textContent = text;
    confirmYes.textContent = buttonText;
    confirmYes.classList.toggle("routebeheer__knop--gevaar", dangerous);
    confirmDialog.returnValue = "";
    confirmDialog.showModal();
    return new Promise((resolve) => {
        confirmDialog.addEventListener("close", () => resolve(confirmDialog.returnValue === "ja"), { once: true });
    });
}

// per actie: de bevestigingsvraag (archiveren en verwijderen, DoD), het verzoek en de melding achteraf
const routeActions = {
    archive: {
        question: (route) => `Route "${route.naam}" archiveren? Deelnemers zien de route dan niet meer; in het archief blijft hij bewaard.`,
        confirmButton: "Archiveren",
        request: (route) => fetch(`/api/routes/${route.id}/archiveren`, { method: "POST" }),
        done: (route) => `Route "${route.naam}" is gearchiveerd.`,
    },
    restore: {
        request: (route) => fetch(`/api/routes/${route.id}/herstellen`, { method: "POST" }),
        done: (route) => `Route "${route.naam}" is teruggezet uit het archief.`,
    },
    delete: {
        question: (route) => `Route "${route.naam}" definitief verwijderen? Dit kan niet ongedaan worden gemaakt.`,
        confirmButton: "Verwijderen",
        dangerous: true,
        request: (route) => fetch(`/api/routes/${route.id}`, { method: "DELETE" }),
        done: (route) => `Route "${route.naam}" is verwijderd.`,
    },
};

async function runRouteAction(action, route) {
    const settings = routeActions[action];
    if (settings.question) {
        const confirmed = await confirmAction(settings.question(route), settings.confirmButton, settings.dangerous ?? false);
        if (!confirmed) return;
    }

    try {
        const response = await settings.request(route);
        if (response.ok) {
            await loadRoutes();
            showMessage(settings.done(route));
        } else if (response.status === 409) {
            // bijv. verwijderen van een route van een afgelopen evenement
            const problem = await response.json();
            showMessage(problem.melding);
        } else if (response.status === 404) {
            await loadRoutes();
            showMessage("Deze route bestaat niet meer.");
        } else if (response.status === 401 || response.status === 403) {
            showMessage("Alleen de routebeheerder kan routes archiveren of verwijderen.");
        } else {
            showMessage("Dat is niet gelukt. Probeer het later opnieuw.");
        }
    } catch (error) {
        showMessage("Geen verbinding met de server.");
    }

    // de rij is weg of verplaatst, dus de focus naar het filter boven de tabel
    filterEl.focus();
}

// knoppen in de tabel (1 listener, want de rijen worden steeds opnieuw opgebouwd)
listEl.addEventListener("click", (e) => {
    const button = e.target.closest("button[data-action]");
    if (!button) return;
    const route = allRoutes.find((r) => r.id === Number(button.dataset.id));
    if (!route) return;

    if (button.dataset.action === "edit") openForm(route);
    else runRouteAction(button.dataset.action, route);
});

form.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearErrors();

    const pdfError = checkPdf(pdfEl.files[0]);
    if (pdfError) {
        showErrors({ Pdf: [pdfError] });
        return;
    }

    const data = new FormData(form);
    if (pdfEl.files.length === 0) data.delete("Pdf");

    // bewerken: PUT naar /api/routes/<id>, toevoegen: POST naar /api/routes
    const editing = editingRoute;
    const url = editing ? `/api/routes/${editing.id}` : "/api/routes";

    saveButton.disabled = true;
    try {
        const response = await fetch(url, { method: editing ? "PUT" : "POST", body: data });

        if (response.ok) {
            const route = await response.json();
            dialog.close();
            await loadRoutes();
            showMessage(`Route "${route.naam}" is ${editing ? "bijgewerkt" : "toegevoegd"}.`);
            // de tabel is opnieuw opgebouwd, dus de focus terug op de knop van deze route
            if (editing) listEl.querySelector(`button[data-action="edit"][data-id="${route.id}"]`)?.focus();
        } else if (response.status === 404) {
            dialog.close();
            await loadRoutes();
            showMessage("Deze route bestaat niet meer.");
        } else if (response.status === 400) {
            const problem = await response.json();
            showErrors(problem.errors ?? {});
        } else if (response.status === 413) {
            showErrors({ Pdf: ["Het bestand is te groot (maximaal 10 MB)."] });
        } else if (response.status === 401 || response.status === 403) {
            formErrorEl.textContent = "Je hebt geen rechten om routes te beheren. Log in als routebeheerder.";
        } else {
            formErrorEl.textContent = "Opslaan is mislukt. Probeer het later opnieuw.";
        }
    } catch (error) {
        formErrorEl.textContent = "Geen verbinding met de server.";
    } finally {
        saveButton.disabled = false;
    }
});

addButton.addEventListener("click", () => openForm());
cancelButton.addEventListener("click", () => dialog.close());
startTimeEl.addEventListener("input", formatTimeInput);
eventEl.addEventListener("change", renderDayOptions);
filterEl.addEventListener("change", applyFilter);
pdfEl.addEventListener("change", onPdfChange);
pdfRemoveButton.addEventListener("click", removePdf);

// start
loadRoutes();
loadEvents();
loadRole();
