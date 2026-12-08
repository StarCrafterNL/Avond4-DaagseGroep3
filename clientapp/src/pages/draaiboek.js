"use strict";

/* Draaiboek: takenbord (US 11.2 en 11.3)
   - Statussen
   - Gegevens ophalen en opslaan via de API (/api/taken)
   - Weergave
   - Acties: toevoegen, wijzigen, verwijderen, verplaatsen
   Elke actie gaat eerst naar de server; pas als die het goedkeurt wordt `tasks` aangepast
   en het bord opnieuw getekend met render(). */

// de id's zijn gelijk aan de statussen op de server
const STATUS = [
    { id: "te_doen", name: "Te doen" },
    { id: "bezig", name: "Bezig" },
    { id: "klaar", name: "Klaar" },
];

// taken zoals de server ze teruggeeft: { id, titel, omschrijving, deadline, status, verantwoordelijke, evenement, ... }
let tasks = [];

/* true voor de voorzitter (komt van de server): die ziet alle taken en mag ze toevoegen, wijzigen en verwijderen.
   Anders zie je alleen je eigen taken en kun je alleen de status bijwerken (US 11.3). */
let canManage = false;

// elementen
const openColumns = new Set();
const boardEl = document.getElementById("board");
const boardStatusEl = document.getElementById("board-status");
const boardTitleEl = document.getElementById("board-titel");
const boardIntroEl = document.getElementById("board-uitleg");
const summaryEl = document.getElementById("board-summary");

const taskDialog = document.getElementById("taak-dialog");
const taskForm = document.getElementById("taak-form");
const taskHeading = document.getElementById("taak-dialog-titel");
const formErrorEl = document.getElementById("taak-fout");
const idEl = document.getElementById("taak-id"); // leeg = nieuwe taak, gevuld = bewerken
const titleEl = document.getElementById("taak-titel");
const descriptionEl = document.getElementById("taak-omschrijving");
const deadlineEl = document.getElementById("taak-deadline");
const memberEl = document.getElementById("taak-lid");
const eventEl = document.getElementById("taak-event");
const statusEl = document.getElementById("taak-status");
const cancelButton = document.getElementById("taak-annuleer");

const confirmDialog = document.getElementById("bevestig-dialog");
const confirmText = document.getElementById("bevestig-tekst");
const confirmYes = document.getElementById("bevestig-ja");

// welk formulierveld hoort bij welke foutmelding van de server
const serverFields = {
    titel: titleEl,
    omschrijving: descriptionEl,
    deadline: deadlineEl,
    verantwoordelijkeid: memberEl,
    evenementid: eventEl,
    status: statusEl,
};

/* communicatie met de server.
   Geeft de JSON terug (of null bij 204). Bij een fout wordt er een Error gegooid met een
   leesbare melding; bij een 400 zitten de meldingen per veld in error.fields. */
async function api(url, method = "GET", body) {
    const response = await fetch(url, {
        method,
        headers: body ? { "Content-Type": "application/json" } : {},
        body: body ? JSON.stringify(body) : undefined,
    });

    if (response.ok) {
        return response.status === 204 ? null : response.json();
    }

    const messages = {
        401: "Je bent niet (meer) ingelogd. Log opnieuw in.",
        403: "Je hebt geen rechten voor deze actie.",
        404: "Deze taak bestaat niet meer. Ververs de pagina.",
    };
    const error = new Error(messages[response.status] ?? "Er ging iets mis. Probeer het opnieuw.");
    if (response.status === 400) {
        error.fields = (await response.json()).errors ?? {};
    }
    throw error;
}

// weergave van de taken en kolommen
function makeElement(tag, className, text) {
    const el = document.createElement(tag);
    if (className) el.className = className;
    if (text !== undefined) el.textContent = text;
    return el;
}

// data wordt data-attributen, bijvoorbeeld: { action: "edit", id: 3 } wordt data-action="edit" data-id="3"
function makeButton(text, className, data, ariaLabel) {
    const button = makeElement("button", className, text);
    button.type = "button";
    Object.assign(button.dataset, data);
    if (ariaLabel) button.setAttribute("aria-label", ariaLabel);
    return button;
}

// "Jan de Vries" wordt "JV", "Voorzitter" wordt "V"
function getInitials(name) {
    const parts = name.trim().split(/\s+/);
    const first = parts[0][0];
    const last = parts.length > 1 ? parts[parts.length - 1][0] : "";
    return (first + last).toUpperCase();
}

// "2026-12-08T09:31:14Z" (UTC van de server) wordt "8 dec 2026, 10:31" in de tijd van de gebruiker
function formatDateTime(isoDateTime) {
    return new Date(isoDateTime).toLocaleString("nl-NL", {
        day: "numeric",
        month: "short",
        year: "numeric",
        hour: "2-digit",
        minute: "2-digit",
    });
}

// "2026-12-01" wordt "1 dec 2026" (zelf opknippen, want new Date("2026-12-01") leest het als UTC)
function formatDate(isoDate) {
    const [year, month, day] = isoDate.split("-").map(Number);
    return new Date(year, month - 1, day).toLocaleDateString("nl-NL", {
        day: "numeric",
        month: "short",
        year: "numeric",
    });
}

function makeTask(task) {
    const item = makeElement("li", "task");
    if (task.status === "klaar") item.classList.add("task--done");
    // verlopen = deadline voorbij en nog niet klaar (berekent de server)
    if (task.verlopen) item.classList.add("task--overdue");

    // deadline is optioneel; bij een verlopen taak staat er ook het woord "Verlopen", dus niet alleen een kleur
    if (task.deadline) {
        const deadline = makeElement("time", "task__deadline", `Deadline: ${formatDate(task.deadline)}`);
        deadline.dateTime = task.deadline;
        if (task.verlopen) {
            const overdue = makeElement("p", "task__overdue");
            overdue.append(makeElement("span", "task__overdue-label", "Verlopen"), deadline);
            item.append(overdue);
        } else {
            item.append(deadline);
        }
    } else {
        item.append(makeElement("p", "task__deadline", "Geen deadline"));
    }

    item.append(makeElement("h3", "task__title", task.titel));
    if (task.omschrijving) {
        item.append(makeElement("p", "task__description", task.omschrijving));
    }

    if (task.evenement) {
        const eventTag = makeElement("p", "task__event");
        eventTag.append(makeElement("span", "hidden", "Evenement: "), task.evenement.naam);
        item.append(eventTag);
    }

    const member = makeElement("div", "task__member");
    const name = task.verantwoordelijke.naam;
    const badge = makeElement("span", "badge", getInitials(name));
    badge.setAttribute("aria-hidden", "true");
    member.append(badge, makeElement("span", "hidden", "Verantwoordelijke: "), makeElement("span", "", name));

    const changed = makeElement("p", "task__changed", "Laatst gewijzigd: ");
    const changedTime = makeElement("time", "", formatDateTime(task.laatstGewijzigd));
    changedTime.dateTime = task.laatstGewijzigd;
    changed.append(changedTime);

    // snel van status wisselen zonder het formulier te openen
    const statusSelect = makeElement("select");
    statusSelect.id = `status-${task.id}`;
    statusSelect.dataset.action = "status";
    statusSelect.dataset.id = task.id;
    statusSelect.setAttribute("aria-label", `Status van: ${task.titel}`);
    STATUS.forEach((status) => statusSelect.append(new Option(status.name, status.id)));
    statusSelect.value = task.status;
    const statusLabel = makeElement("label", "task__status");
    statusLabel.htmlFor = statusSelect.id;
    statusLabel.append("Status", statusSelect);

    // bewerken en verwijderen alleen voor de voorzitter; de status mag iedereen bij de eigen taken wijzigen
    const actions = makeElement("div", "task__actions");
    actions.append(statusLabel);
    if (canManage) {
        actions.append(
            makeButton("Bewerken", "text-button", { action: "edit", id: task.id }, `Bewerken: ${task.titel}`),
            makeButton("Verwijderen", "text-button text-button--danger", { action: "delete", id: task.id }, `Verwijderen: ${task.titel}`)
        );
    }

    item.append(member, changed, actions);
    return item;
}

/* sorteert op deadline; "jjjj-mm-dd" sorteert als tekst ook op datum.
   Taken zonder deadline komen onderaan ("9999" sorteert na elke datum).
   Bij gelijke deadline geeft localeCompare 0, dan beslist || op id */
function makeColumn(status) {
    const sortKey = (task) => task.deadline ?? "9999";
    const columnTasks = tasks
        .filter((task) => task.status === status.id)
        .sort((a, b) => sortKey(a).localeCompare(sortKey(b)) || a.id - b.id);

    const isOpen = openColumns.has(status.id);

    const column = makeElement("section", "column");
    if (!isOpen) column.classList.add("is-collapsed");
    column.setAttribute("aria-labelledby", `kop-${status.id}`);

    const toggleButton = makeElement("button", "column__toggle");
    toggleButton.type = "button";
    toggleButton.setAttribute("aria-expanded", String(isOpen));
    toggleButton.addEventListener("click", () => {
        if (window.innerWidth > 420) return;

        const nowCollapsed = column.classList.toggle("is-collapsed");
        toggleButton.setAttribute("aria-expanded", String(!nowCollapsed));
        if (nowCollapsed) {
            openColumns.delete(status.id);
        } else {
            openColumns.add(status.id);
        }
    });

    const heading = makeElement("h2", "column__title", status.name);
    heading.id = `kop-${status.id}`;
    toggleButton.append(heading);

    const count = makeElement(
        "p",
        "column__count",
        `${columnTasks.length} ${columnTasks.length === 1 ? "taak" : "taken"}`
    );
    column.append(toggleButton, count);

    if (columnTasks.length > 0) {
        const list = makeElement("ul", "tasks");
        columnTasks.forEach((task) => list.append(makeTask(task)));
        column.append(list);
    } else {
        column.append(makeElement("p", "column__empty", "Nog geen taken."));
    }

    if (canManage) {
        column.append(
            makeButton("+ Taak toevoegen", "column__add", { action: "add", status: status.id }, `Taak toevoegen in kolom ${status.name}`)
        );
    }
    return column;
}

/* totaaloverzicht boven het bord: aantal taken per status, en hoeveel er verlopen zijn.
   Een <dl> met per status een <div> met <dt> (naam) en <dd> (aantal) */
function renderSummary() {
    const items = [
        ...STATUS.map((status) => ({
            name: status.name,
            count: tasks.filter((task) => task.status === status.id).length,
        })),
        { name: "Verlopen", count: tasks.filter((task) => task.verlopen).length, overdue: true },
    ];

    summaryEl.replaceChildren(...items.map(({ name, count, overdue }) => {
        const item = makeElement("div", "board-summary__item");
        if (overdue && count > 0) item.classList.add("board-summary__item--overdue");
        item.append(makeElement("dt", "", name), makeElement("dd", "", String(count)));
        return item;
    }));
}

// tekent het hele bord opnieuw; focusSelector legt de focus op een element na de aanpassing
function render(focusSelector) {
    renderSummary();
    boardEl.replaceChildren(...STATUS.map(makeColumn));
    if (focusSelector) {
        const el = document.querySelector(focusSelector);
        if (el) el.focus();
    }
}

// melding verdwijnt na 5 sec; een oude timer wordt eerst gestopt zodat die de nieuwe melding niet wist
let messageTimer;
function showMessage(text) {
    boardStatusEl.textContent = text;
    clearTimeout(messageTimer);
    messageTimer = setTimeout(() => {
        boardStatusEl.textContent = "";
    }, 5000);
}

// acties
const findTask = (id) => tasks.find((task) => task.id === id);

// vervangt een taak in `tasks` door de versie die de server terugstuurt (of voegt hem toe)
function storeTask(saved) {
    const index = tasks.findIndex((task) => task.id === saved.id);
    if (index === -1) tasks.push(saved);
    else tasks[index] = saved;
}

// keuzelijsten van het formulier vullen met de bestuursleden/vrijwilligers en evenementen uit de database
function fillSelects({ verantwoordelijken, evenementen }) {
    memberEl.replaceChildren(new Option("Kies een verantwoordelijke", ""));
    verantwoordelijken.forEach((person) => memberEl.append(new Option(`${person.naam} (${person.rol})`, person.id)));

    eventEl.replaceChildren(new Option("Geen evenement", ""));
    evenementen.forEach((event) => eventEl.append(new Option(event.naam, event.id)));

    statusEl.replaceChildren(...STATUS.map((status) => new Option(status.name, status.id)));
}

function clearFormErrors() {
    formErrorEl.textContent = "";
    Object.values(serverFields).forEach((el) => el.setCustomValidity(""));
}

/* foutmeldingen van de server bij het juiste veld zetten.
   errors ziet eruit als { "Titel": ["Vul een titel in."], ... }; meldingen zonder veld komen bovenaan */
function showFormErrors(errors) {
    let firstInvalid;
    for (const [key, messages] of Object.entries(errors)) {
        const field = serverFields[key.toLowerCase()];
        if (field) {
            field.setCustomValidity(messages.join(" "));
            firstInvalid ??= field;
        } else {
            formErrorEl.textContent = messages.join(" ");
        }
    }
    if (firstInvalid) firstInvalid.reportValidity();
}

// bij toevoegen wordt alleen { status } meegegeven, de rest krijgt de standaardwaarden
function openForm({
    id = "",
    titel = "",
    omschrijving = "",
    deadline = "",
    verantwoordelijke = null,
    evenement = null,
    status = STATUS[0].id,
}) {
    taskHeading.textContent = id === "" ? "Taak toevoegen" : "Taak bewerken";
    idEl.value = id;
    titleEl.value = titel;
    descriptionEl.value = omschrijving ?? "";
    deadlineEl.value = deadline ?? "";
    memberEl.value = verantwoordelijke?.id ?? "";
    eventEl.value = evenement?.id ?? "";
    statusEl.value = status;
    clearFormErrors();
    taskDialog.showModal();
}

/* toont de bevestigingsdialoog en geeft een Promise die true/false oplevert (gebruik met await).
   De knop "ja" zet returnValue via <form method="dialog">; { once: true } haalt de listener daarna weg */
function confirmAction(text, buttonText) {
    confirmText.textContent = text;
    confirmYes.textContent = buttonText;
    confirmDialog.returnValue = "";
    confirmDialog.showModal();
    return new Promise((resolve) => {
        confirmDialog.addEventListener(
            "close",
            () => resolve(confirmDialog.returnValue === "ja"),
            { once: true }
        );
    });
}

// verwijdert na bevestiging; de focus gaat daarna naar de toevoegknop van dezelfde kolom
async function deleteTask(id) {
    const task = findTask(id);
    const confirmed = await confirmAction(`Taak "${task.titel}" verwijderen?`, "Verwijderen");
    if (!confirmed) return;

    try {
        await api(`/api/taken/${id}`, "DELETE");
    } catch (error) {
        showMessage(error.message);
        return;
    }

    tasks = tasks.filter((t) => t.id !== id);
    render(`[data-action="add"][data-status="${task.status}"]`);
    showMessage(`Taak "${task.titel}" verwijderd.`);
}

// zet de taak in een andere kolom; de focus blijft op de status-keuzelijst van die taak
async function moveTask(id, statusId) {
    try {
        storeTask(await api(`/api/taken/${id}/status`, "PUT", { status: statusId }));
    } catch (error) {
        showMessage(error.message);
        render(`#status-${id}`); // keuzelijst terugzetten naar de oude status
        return;
    }

    render(`#status-${id}`);
    const statusName = STATUS.find((status) => status.id === statusId).name;
    showMessage(`Taak "${findTask(id).titel}" verplaatst naar ${statusName}.`);
}

/* kliks op het bord (1 listener voor alle knoppen, omdat render() de knoppen steeds vervangt).
   closest() zoekt de knop met data-action waarop geklikt is */
boardEl.addEventListener("click", (e) => {
    const button = e.target.closest("button[data-action]");
    if (!button) return;
    const { action, id, status } = button.dataset;

    if (action === "add") openForm({ status });
    if (action === "edit") openForm(findTask(Number(id)));
    if (action === "delete") deleteTask(Number(id));
});

boardEl.addEventListener("change", (e) => {
    if (e.target.matches('select[data-action="status"]')) {
        moveTask(Number(e.target.dataset.id), e.target.value);
    }
});

// foutmelding van een veld wissen zodra het verandert, anders blijft het veld ongeldig
Object.values(serverFields).forEach((el) => {
    el.addEventListener("input", () => el.setCustomValidity(""));
});

// slaat het formulier op (toevoegen of wijzigen); de server controleert alles nog een keer
taskForm.addEventListener("submit", async (e) => {
    e.preventDefault();
    clearFormErrors();

    // `required` keurt een titel met alleen spaties goed, dus zelf controleren
    if (titleEl.value.trim() === "") {
        titleEl.setCustomValidity("Vul een titel in.");
        titleEl.reportValidity();
        return;
    }

    const data = {
        titel: titleEl.value.trim(),
        omschrijving: descriptionEl.value.trim(),
        deadline: deadlineEl.value || null,
        verantwoordelijkeId: Number(memberEl.value) || null,
        evenementId: Number(eventEl.value) || null,
        status: statusEl.value,
    };

    const isNew = idEl.value === "";
    let saved;
    try {
        saved = isNew
            ? await api("/api/taken", "POST", data)
            : await api(`/api/taken/${idEl.value}`, "PUT", data);
    } catch (error) {
        if (error.fields) showFormErrors(error.fields);
        else formErrorEl.textContent = error.message;
        return;
    }

    storeTask(saved);
    taskDialog.close();
    render(`[data-action="edit"][data-id="${saved.id}"]`);
    showMessage(`Taak "${saved.titel}" ${isNew ? "toegevoegd" : "gewijzigd"}.`);
});

cancelButton.addEventListener("click", () => taskDialog.close());

// andere roltekst bovenaan voor wie alleen de eigen taken ziet
function showOwnTasksMode() {
    document.title = "Mijn taken";
    boardTitleEl.textContent = "Mijn taken";
    boardIntroEl.textContent =
        "Hier staan de taken die aan jou zijn toegewezen. Werk de status bij, dan ziet de voorzitter hoe het ervoor staat.";
}

/* start: eerst de taken ophalen; de server zegt of je de voorzitter bent (magBeheren).
   Alleen dan de keuzelijsten van het formulier ophalen, de rest krijgt daar een 403. */
async function start() {
    try {
        const taskData = await api("/api/taken");
        tasks = taskData.taken;
        canManage = taskData.magBeheren;

        if (canManage) {
            fillSelects(await api("/api/taken/opties"));
        } else {
            showOwnTasksMode();
        }
    } catch (error) {
        boardStatusEl.textContent = error.message;
    }
    render();
}

start();
