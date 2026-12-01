"use strict";

/* Routebeheer: routes toevoegen en het routeoverzicht tonen.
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
const formErrorEl = document.getElementById("route-fout");
const startTimeEl = document.getElementById("route-starttijd");
const eventEl = document.getElementById("route-evenement");
const daysEl = document.getElementById("route-dagen");
const pdfEl = document.getElementById("route-pdf");
const pdfRemoveButton = document.getElementById("pdf-verwijder");
const saveButton = document.getElementById("route-opslaan");
const cancelButton = document.getElementById("route-annuleer");

// opnieuw opzoeken, want de vakjes voor de dagen worden pas later toegevoegd
const getFields = () => Array.from(form.querySelectorAll("input, textarea, select"));

// evenementen met hun dagen, geladen uit /api/routes/evenementen
let events = [];

// alle routes uit /api/routes; het dagfilter toont daar een deel van
let allRoutes = [];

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

function renderRoutes(routes) {
    tableEl.hidden = routes.length === 0;
    emptyEl.hidden = routes.length > 0;
    emptyEl.textContent = allRoutes.length === 0 ? "Nog geen routes." : "Geen routes voor deze selectie.";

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
            makeCell("Afstand", formatDistance(route.afstandKm)),
            makeCell("Starttijd", route.startTijd),
            makeCell("Dagen", route.dagen.length > 0 ? route.dagen.map(formatDay).join(", ") : "Niet gekoppeld"),
            makeCell("Routebeschrijving", route.beschrijving || "Geen"),
            makeCell("PDF", pdf)
        );
        return row;
    }));
}

/* filterwaarden: "alle", "geen" (niet gekoppeld) of "dag-<id>" voor één evenementdag.
   Op id en niet op datum, zodat dagen van verschillende evenementen niet door elkaar lopen. */
function applyFilter() {
    const filter = filterEl.value;
    let routes = allRoutes;

    if (filter === "geen") {
        routes = allRoutes.filter((route) => route.dagen.length === 0);
    } else if (filter.startsWith("dag-")) {
        const dayId = Number(filter.slice(4));
        routes = allRoutes.filter((route) => route.dagen.some((day) => day.id === dayId));
    }

    renderRoutes(routes);
    countEl.textContent = filter === "alle"
        ? `${allRoutes.length} ${allRoutes.length === 1 ? "route" : "routes"}`
        : `${routes.length} van ${allRoutes.length} routes`;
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
        document.getElementById(`fout-${field.name}`).textContent = "";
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

        if (field) {
            document.getElementById(`fout-${field.name}`).textContent = messages.join(" ");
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

// direct na het kiezen controleren, en de verwijderknop alleen tonen als er een bestand is
function onPdfChange() {
    const pdfErrorEl = document.getElementById("fout-Pdf");
    const error = checkPdf(pdfEl.files[0]);

    pdfErrorEl.textContent = error ?? "";
    if (error) pdfEl.setAttribute("aria-invalid", "true");
    else pdfEl.removeAttribute("aria-invalid");

    pdfRemoveButton.hidden = pdfEl.files.length === 0;
}

// een bestandsveld kan alleen via JavaScript weer leeg gemaakt worden
function removePdf() {
    pdfEl.value = "";
    onPdfChange();
    pdfEl.focus();
}

function openForm() {
    form.reset();
    renderDayOptions(); // reset() zet het evenement terug, dus de dagen opnieuw tonen
    clearErrors();
    pdfRemoveButton.hidden = true;
    dialog.showModal();
}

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

    saveButton.disabled = true;
    try {
        const response = await fetch("/api/routes", { method: "POST", body: data });

        if (response.status === 201) {
            const route = await response.json();
            dialog.close();
            await loadRoutes();
            showMessage(`Route "${route.naam}" is toegevoegd.`);
        } else if (response.status === 400) {
            const problem = await response.json();
            showErrors(problem.errors ?? {});
        } else if (response.status === 413) {
            showErrors({ Pdf: ["Het bestand is te groot (maximaal 10 MB)."] });
        } else if (response.status === 401 || response.status === 403) {
            formErrorEl.textContent = "Je hebt geen rechten om routes toe te voegen. Log in als routebeheerder.";
        } else {
            formErrorEl.textContent = "Opslaan is mislukt. Probeer het later opnieuw.";
        }
    } catch (error) {
        formErrorEl.textContent = "Geen verbinding met de server.";
    } finally {
        saveButton.disabled = false;
    }
});

addButton.addEventListener("click", openForm);
cancelButton.addEventListener("click", () => dialog.close());
startTimeEl.addEventListener("input", formatTimeInput);
eventEl.addEventListener("change", renderDayOptions);
filterEl.addEventListener("change", applyFilter);
pdfEl.addEventListener("change", onPdfChange);
pdfRemoveButton.addEventListener("click", removePdf);

// start
loadRoutes();
loadEvents();
