"use strict";

/* Routes voor deelnemers: haalt de gekoppelde routes op uit /api/routes/deelnemer
   (BeheerController) en toont per evenementdag welke routes je kunt lopen.
   Werkt alleen via dotnet run, niet via Live Server (dan is er geen API). */

const daySelect = document.getElementById("routes-dag");
const routesGrid = document.getElementById("routes-grid");
const routesStatus = document.getElementById("routes-status");

// alle gekoppelde routes, één keer opgehaald; de dagkeuze filtert alleen in de browser
let publicRoutes = [];

function makeElement(tag, className, text) {
    const el = document.createElement(tag);
    if (className) el.className = className;
    if (text !== undefined) el.textContent = text;
    return el;
}

// "2026-06-02T00:00:00" wordt "2026-06-02", zodat dagen met dezelfde datum samenvallen
const toDateKey = (isoDate) => isoDate.slice(0, 10);

// vandaag als "jjjj-mm-dd" in de lokale tijd (toISOString() rekent in UTC)
function todayKey() {
    const date = new Date();
    const pad = (number) => String(number).padStart(2, "0");
    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

// "2026-06-02" wordt "dinsdag 2 juni"
function formatLongDate(key) {
    const [year, month, day] = key.split("-").map(Number);
    return new Date(year, month - 1, day).toLocaleDateString("nl-NL", {
        weekday: "long",
        day: "numeric",
        month: "long",
    });
}

// 2.5 wordt "2,5 km"
function formatDistance(km) {
    return `${Number(km).toLocaleString("nl-NL", { maximumFractionDigits: 2 })} km`;
}

/* alle dagen waarop minstens één route is, gesorteerd op datum.
   Een Map met de datum als sleutel, zodat elke dag maar één keer in de keuzelijst komt,
   ook als meerdere routes op dezelfde dag zijn. */
function collectDays(routes) {
    const days = new Map();
    routes.forEach((route) => route.dagen.forEach((day) => {
        const key = toDateKey(day.datum);
        if (!days.has(key)) days.set(key, day.dagNummer);
    }));

    return [...days]
        .sort(([a], [b]) => a.localeCompare(b))
        .map(([key, dagNummer]) => ({ key, dagNummer }));
}

// standaard vandaag; is dat geen loopdag, dan de eerstvolgende; zijn ze allemaal voorbij, de laatste
function pickDefaultDay(days) {
    const today = todayKey();
    return (days.find((day) => day.key >= today) ?? days[days.length - 1]).key;
}

function makeRouteCard(route) {
    const card = makeElement("article", "route-card");
    card.append(makeElement("h2", "route-card__name", route.titel));

    const details = makeElement("div");
    const start = route.startLocatie ? `Start ${route.startTijd} · ${route.startLocatie}` : `Start ${route.startTijd}`;
    details.append(
        makeElement("p", "route-card__distance", formatDistance(route.afstandKm)),
        makeElement("p", "route-card__start", start)
    );

    const info = makeElement("div", "route-card__info");
    info.append(details);

    if (route.routeBestandPad) {
        const link = makeElement("a", "route-link", "Download");
        link.href = route.routeBestandPad;
        link.download = "";
        link.setAttribute("aria-label", `Download ${route.titel} (PDF)`);
        info.append(link);
    }

    card.append(info);
    if (route.beschrijving) card.append(makeElement("p", "route-card__description", route.beschrijving));
    return card;
}

function showRoutesForDay(key) {
    const routesForDay = publicRoutes.filter((route) => route.dagen.some((day) => toDateKey(day.datum) === key));

    routesGrid.replaceChildren(...routesForDay.map(makeRouteCard));
    routesStatus.textContent = routesForDay.length === 0
        ? "Er zijn voor deze dag nog geen routes."
        : `${routesForDay.length} ${routesForDay.length === 1 ? "route" : "routes"} op ${formatLongDate(key)}.`;
}

async function loadPublicRoutes() {
    try {
        const response = await fetch("/api/routes/deelnemer");
        if (!response.ok) throw new Error(`Status ${response.status}`);
        publicRoutes = await response.json();
    } catch (error) {
        routesStatus.textContent = "De routes konden niet worden geladen. Probeer het later opnieuw.";
        return;
    }

    const days = collectDays(publicRoutes);
    if (days.length === 0) {
        routesStatus.textContent = "Er zijn nog geen routes gepubliceerd.";
        return;
    }

    daySelect.replaceChildren(...days.map((day) =>
        new Option(`Dag ${day.dagNummer} (${formatLongDate(day.key)})`, day.key)
    ));
    daySelect.value = pickDefaultDay(days);
    daySelect.disabled = false;
    showRoutesForDay(daySelect.value);
}

daySelect.addEventListener("change", () => showRoutesForDay(daySelect.value));

// start
loadPublicRoutes();
