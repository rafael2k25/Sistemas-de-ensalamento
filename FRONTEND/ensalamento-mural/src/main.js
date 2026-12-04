(() => {
  const buttons = [...document.querySelectorAll("[data-screen]")];
  const screens = buttons
    .map((button) => document.getElementById(button.dataset.screen))
    .filter(Boolean);
  const dashboardFooter = document.getElementById("dashboard-footer");
  const dashboardConnection = document.getElementById("connection-status");
  const query = new URLSearchParams(location.search);
  const requestedScreen = query.get("screen");
  let activeScreen;
  const initialScreen = screens.some((screen) => screen.id === requestedScreen)
    ? requestedScreen
    : query.has("turno") || query.has("data")
      ? "panel-screen"
      : "dashboard-view";

  function showScreen(screenId) {
    const target = screens.find((screen) => screen.id === screenId);
    if (!target) return;

    const changed = activeScreen !== screenId;
    activeScreen = screenId;
    for (const screen of screens) screen.hidden = screen !== target;
    document.body.classList.toggle("is-panel-active", screenId === "panel-screen");

    if (dashboardFooter) dashboardFooter.hidden = screenId !== "dashboard-view";
    if (dashboardConnection) dashboardConnection.hidden = screenId !== "dashboard-view";

    for (const button of buttons) {
      if (button.dataset.screen === screenId) {
        button.setAttribute("aria-current", "page");
      } else {
        button.removeAttribute("aria-current");
      }
    }

    const dialog = document.getElementById("allocation-dialog");
    if (dialog?.open && screenId !== "dashboard-view") dialog.close();

    if (changed) {
      window.dispatchEvent(new CustomEvent("appscreenchange", { detail: { screenId } }));
      // A tela precisa estar visível antes que o painel meça sua grade.
      window.requestAnimationFrame(() => window.dispatchEvent(new Event("resize")));
    }
  }

  for (const button of buttons) {
    button.addEventListener("click", () => showScreen(button.dataset.screen));
  }
  showScreen(initialScreen);
})();

(() => {
  if (!document.getElementById('dashboard-screen')) return;

(() => {
  const maxItems = 30;

  const panel = document.getElementById("pending-panel");
  const card = document.getElementById("pending-summary-card");
  const list = panel.querySelector("#pending-list");
  const pill = panel.querySelector("#pending-pill");
  const total = card.querySelector("#pending-total");

  function shortDate(value) {
    return value
      ? new Date(`${value}T12:00:00`).toLocaleDateString("pt-BR", { day: "2-digit", month: "2-digit" })
      : "";
  }

  function openAction(action, allocationId) {
    const body = document.querySelector("#schedule-body");
    const button = document.createElement("button");
    button.dataset.allocationAction = action;
    button.dataset.allocationId = allocationId;
    body.append(button);
    button.click();
    button.remove();
  }

  function focusGeneration(classId) {
    const select = document.querySelector("#generation-class");
    select.value = classId;
    select.scrollIntoView({ behavior: "smooth", block: "center" });
    document.querySelector("#generate-button").focus({ preventScroll: true });
  }

  window.renderPendencias = ({ allocations, classes, start, end }) => {
    const items = [];
    const classesWithLessons = new Set(allocations.map((allocation) => allocation.turmaId));

    for (const turma of classes) {
      if (turma.fim >= start && turma.inicio <= end && !classesWithLessons.has(turma.id)) {
        items.push({
          text: `Turma ${turma.codigo} (${turma.turno}) não tem aulas no período`,
          label: "Gerar grade",
          run: () => focusGeneration(turma.id),
        });
      }
    }

    for (const allocation of allocations) {
      const description =
        `${allocation.turma?.codigo || "Turma"} · ${allocation.uc?.nome || "UC"} · ${shortDate(allocation.dataAula)}`;
      if (!allocation.docente?.nome) {
        items.push({
          text: `${description} está sem docente`,
          label: "Definir docente",
          run: () => openAction("substitute", allocation.id),
        });
      }
      if (!allocation.ambiente?.nome) {
        items.push({
          text: `${description} está sem ambiente`,
          label: "Definir ambiente",
          run: () => openAction("reschedule", allocation.id),
        });
      }
    }

    total.textContent = String(items.length);
    card.dataset.alert = String(items.length > 0);
    panel.hidden = items.length === 0;
    pill.textContent = `${items.length} pendente${items.length === 1 ? "" : "s"}`;
    list.replaceChildren();

    for (const item of items.slice(0, maxItems)) {
      const row = document.createElement("li");
      row.className = "pending-item";
      const text = document.createElement("span");
      text.textContent = item.text;
      const button = document.createElement("button");
      button.type = "button";
      button.className = "button button-outline action-button";
      button.textContent = item.label;
      button.addEventListener("click", item.run);
      row.append(text, button);
      list.append(row);
    }

    if (items.length > maxItems) {
      const more = document.createElement("li");
      more.className = "pending-more";
      more.textContent = `E mais ${items.length - maxItems} pendência(s).`;
      list.append(more);
    }
  };
})();

const { HubConnectionBuilder, LogLevel } = window.signalR;

const apiUrl = "http://localhost:5143";
const elements = {
  dashboardScreen: document.querySelector("#dashboard-screen"),
  classRegistrationScreen: document.querySelector("#class-registration-screen"),
  openClassRegistration: document.querySelector("#open-class-registration"),
  cancelClassRegistration: document.querySelector("#cancel-class-registration"),
  classForm: document.querySelector("#class-form"),
  classCourse: document.querySelector("#class-course"),
  classShift: document.querySelector("#class-shift"),
  classStudents: document.querySelector("#class-students"),
  classStart: document.querySelector("#class-start"),
  classEnd: document.querySelector("#class-end"),
  classSubmitButton: document.querySelector("#class-submit-button"),
  classFormResult: document.querySelector("#class-form-result"),
  generationForm: document.querySelector("#generation-form"),
  generationClass: document.querySelector("#generation-class"),
  generationButton: document.querySelector("#generate-button"),
  generationResult: document.querySelector("#generation-result"),
  status: document.querySelector("#connection-status"),
  statusLabel: document.querySelector("#connection-label"),
  dateFrom: document.querySelector("#date-from"),
  dateTo: document.querySelector("#date-to"),
  filtersForm: document.querySelector("#filters-form"),
  shiftFilter: document.querySelector("#shift-filter"),
  searchFilter: document.querySelector("#search-filter"),
  scheduleBody: document.querySelector("#schedule-body"),
  allocationDialog: document.querySelector("#allocation-dialog"),
  allocationDialogTitle: document.querySelector("#allocation-dialog-title"),
  allocationDialogDetails: document.querySelector("#allocation-dialog-details"),
  closeAllocationDialog: document.querySelector("#close-allocation-dialog"),
  rescheduleForm: document.querySelector("#reschedule-form"),
  rescheduleDate: document.querySelector("#reschedule-date"),
  rescheduleSlot: document.querySelector("#reschedule-slot"),
  rescheduleEnvironment: document.querySelector("#reschedule-environment"),
  rescheduleSubmit: document.querySelector("#reschedule-submit"),
  substitutionForm: document.querySelector("#substitution-form"),
  substituteTeacher: document.querySelector("#substitute-teacher"),
  substitutionSubmit: document.querySelector("#substitution-submit"),
  allocationActionResult: document.querySelector("#allocation-action-result"),
  noticesList: document.querySelector("#notices-list"),
  noticeRegion: document.querySelector("#notice-region"),
  error: document.querySelector("#load-error"),
  lessonCount: document.querySelector("#lesson-count"),
  classCount: document.querySelector("#class-count"),
  nextLesson: document.querySelector("#next-lesson"),
  updated: document.querySelector("#last-updated"),
};

let connection;
let allocations = [];
let notices = [];
let slots = new Map();
let classes = [];
let courses = [];
let shifts = [];
let teachers = [];
let environments = [];
let selectedAllocation;
let refreshTimer;
let dashboardStarted = false;

setDefaultDates();

elements.filtersForm.addEventListener("submit", async (event) => {
  event.preventDefault();
  await loadData();
});

elements.openClassRegistration.addEventListener("click", showClassRegistration);
elements.cancelClassRegistration.addEventListener("click", showDashboard);
elements.classForm.addEventListener("submit", registerClass);
elements.generationForm.addEventListener("submit", generateSchedule);
elements.scheduleBody.addEventListener("click", handleScheduleActionClick);
elements.closeAllocationDialog.addEventListener("click", () => elements.allocationDialog.close());
elements.rescheduleForm.addEventListener("submit", submitReschedule);
elements.substitutionForm.addEventListener("submit", submitSubstitution);
document.querySelector("#refresh-button").addEventListener("click", loadData);
elements.searchFilter.addEventListener("input", renderSchedule);
elements.shiftFilter.addEventListener("change", renderSchedule);

function setDefaultDates() {
  const today = new Date();
  const day = (today.getDay() + 6) % 7;
  const monday = new Date(today);
  monday.setDate(today.getDate() - day);
  const friday = new Date(monday);
  friday.setDate(monday.getDate() + 4);
  elements.dateFrom.value = formatDate(monday);
  elements.dateTo.value = formatDate(friday);
}

function formatDate(date) {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

function setConnectionStatus(state, label) {
  elements.status.dataset.state = state;
  elements.statusLabel.textContent = label;
}

async function connectHub() {
  if (connection) {
    await connection.stop();
  }

  connection = new HubConnectionBuilder()
    .withUrl(`${apiUrl}/hubs/avisos`, { withCredentials: false })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build();

  connection.on("AlocacaoAtualizada", () => scheduleRefresh("A grade foi atualizada."));
  connection.on("GradeAtualizada", (event) => {
    if (event?.aviso) addNotice(event.aviso);
    scheduleRefresh("Uma nova grade foi publicada.");
  });
  connection.on("AlocacaoRemovida", (event) => {
    if (event?.aviso) addNotice(event.aviso);
    scheduleRefresh("Uma aula foi removida da grade.");
  });
  connection.on("AvisoRecebido", addNotice);
  connection.on("AvisoAtualizado", addNotice);

  connection.onreconnecting(() => setConnectionStatus("connecting", "Reconectando..."));
  connection.onreconnected(async () => {
    setConnectionStatus("connected", "Atualizações ao vivo");
    await loadData();
  });
  connection.onclose(() => setConnectionStatus("offline", "Sem conexão em tempo real"));

  try {
    await connection.start();
    setConnectionStatus("connected", "Atualizações ao vivo");
  } catch (error) {
    setConnectionStatus("offline", "API indisponível");
    showError(`Não foi possível conectar ao SignalR: ${error.message}`);
  }
}

async function request(path) {
  const response = await fetch(`${apiUrl}${path}`);
  if (!response.ok) {
    const body = await response.text();
    throw new Error(body || `Falha HTTP ${response.status}`);
  }
  return response.json();
}

async function loadData() {
  hideError();
  const start = elements.dateFrom.value;
  const end = elements.dateTo.value;
  if (!start || !end || start > end) {
    showError("Informe um intervalo de datas válido.");
    return;
  }

  const query = new URLSearchParams({ inicio: start, fim: end });
  try {
    const [items, slotItems, noticeItems, classItems, courseItems, teacherItems, environmentItems] = await Promise.all([
      request(`/api/alocacoes?${query}`),
      request("/api/horarios-slots"),
      request("/api/avisos"),
      request("/api/turmas"),
      request("/api/cursos"),
      request("/api/docentes"),
      request("/api/ambientes"),
    ]);
    allocations = items;
    slots = new Map(slotItems.map((slot) => [`${slot.turno}|${slot.slot}`, slot]));
    notices = noticeItems;
    classes = classItems;
    courses = courseItems;
    teachers = teacherItems;
    environments = environmentItems;
    shifts = [...new Set(slotItems.map((slot) => slot.turno).filter(Boolean))].sort();
    updateClassOptions();
    updateClassRegistrationOptions();
    updateShiftOptions();
    renderSchedule();
    renderNotices();
    renderSummary();
    window.renderPendencias?.({ allocations, classes, start, end });
    elements.updated.textContent = `Atualizado às ${new Date().toLocaleTimeString("pt-BR")}`;
  } catch (error) {
    showError(`Não foi possível carregar os dados: ${error.message}`);
  }
}

async function generateSchedule(event) {
  event.preventDefault();
  const turmaId = elements.generationClass.value;
  const turma = classes.find((item) => item.id === turmaId);
  if (!turma) {
    showError("Selecione uma turma válida.");
    return;
  }

  elements.generationButton.disabled = true;
  elements.generationButton.textContent = "Gerando...";
  elements.generationResult.textContent = "";
  hideError();

  try {
    const response = await fetch(`${apiUrl}/api/alocacoes/gerar`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ turmaId }),
    });
    const result = await response.json();
    if (!response.ok) throw new Error(JSON.stringify(result));

    elements.dateFrom.value = turma.inicio;
    elements.dateTo.value = turma.fim;
    elements.generationResult.textContent = result.pendencias?.length
      ? `${result.criadas} aula(s) criadas; ${result.pendencias.join(" ")}`
      : `${result.criadas} aula(s) criadas.`;
    await loadData();
  } catch (error) {
    showError(`Não foi possível gerar a grade: ${error.message}`);
  } finally {
    elements.generationButton.disabled = false;
    elements.generationButton.textContent = "Gerar grade";
  }
}

function showClassRegistration() {
  elements.dashboardScreen.hidden = true;
  elements.classRegistrationScreen.hidden = false;
  elements.classCourse.focus();
}

function showDashboard() {
  elements.classRegistrationScreen.hidden = true;
  elements.dashboardScreen.hidden = false;
  elements.openClassRegistration.focus();
}

async function registerClass(event) {
  event.preventDefault();
  const start = elements.classStart.value;
  const end = elements.classEnd.value;
  if (end < start) {
    elements.classFormResult.textContent = "A data de fim deve ser igual ou posterior à data de início.";
    return;
  }

  const turma = {
    cursoId: elements.classCourse.value,
    turno: elements.classShift.value,
    qtdAlunos: Number(elements.classStudents.value),
    inicio: start,
    fim: end,
  };

  elements.classSubmitButton.disabled = true;
  elements.classSubmitButton.textContent = "Cadastrando...";
  elements.classFormResult.textContent = "";
  elements.classFormResult.dataset.state = "";

  try {
    const response = await fetch(`${apiUrl}/api/turmas`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(turma),
    });
    const responseBody = await response.text();
    if (!response.ok) {
      throw new Error(responseBody || `Falha HTTP ${response.status}`);
    }

    const created = responseBody ? JSON.parse(responseBody) : null;
    elements.classForm.reset();
    await loadData();
    if (created?.id) elements.generationClass.value = created.id;
    elements.classFormResult.dataset.state = "success";
    elements.classFormResult.textContent = created?.codigo
      ? `Turma ${created.codigo} cadastrada com sucesso.`
      : "Turma cadastrada com sucesso.";
  } catch (error) {
    elements.classFormResult.dataset.state = "error";
    elements.classFormResult.textContent = `Não foi possível cadastrar a turma: ${error.message}`;
  } finally {
    elements.classSubmitButton.disabled = courses.length === 0 || shifts.length === 0;
    elements.classSubmitButton.textContent = "Cadastrar turma";
  }
}

function updateClassOptions() {
  const previous = elements.generationClass.value;
  elements.generationClass.replaceChildren(new Option("Selecione uma turma", ""));
  for (const turma of classes) {
    elements.generationClass.add(new Option(`${turma.codigo} · ${turma.turno}`, turma.id));
  }
  if (classes.some((turma) => turma.id === previous)) elements.generationClass.value = previous;
}

function updateClassRegistrationOptions() {
  const previousCourse = elements.classCourse.value;
  const previousShift = elements.classShift.value;
  elements.classCourse.replaceChildren(new Option("Selecione um curso", ""));
  for (const course of courses) {
    elements.classCourse.add(new Option(`${course.nome} · ${course.tipoOferta}`, course.id));
  }
  elements.classShift.replaceChildren(new Option("Selecione um turno", ""));
  for (const shift of shifts) elements.classShift.add(new Option(shift, shift));

  if (courses.some((course) => course.id === previousCourse))
    elements.classCourse.value = previousCourse;
  if (shifts.includes(previousShift)) elements.classShift.value = previousShift;

  const canRegister = courses.length > 0 && shifts.length > 0;
  elements.classSubmitButton.disabled = !canRegister;
  elements.classFormResult.textContent = canRegister
    ? ""
    : "Cadastre cursos e configure horários dos turnos antes de cadastrar turmas.";
}

function updateShiftOptions() {
  const previous = elements.shiftFilter.value;
  const shifts = [...new Set(allocations.map((item) => item.turno).filter(Boolean))].sort();
  elements.shiftFilter.replaceChildren(new Option("Todos", ""));
  for (const shift of shifts) elements.shiftFilter.add(new Option(shift, shift));
  if (shifts.includes(previous)) elements.shiftFilter.value = previous;
}

function renderSchedule() {
  const search = elements.searchFilter.value.trim().toLocaleLowerCase("pt-BR");
  const shift = elements.shiftFilter.value;
  const visible = allocations.filter((item) => {
    if (shift && item.turno !== shift) return false;
    const searchable = [
      item.turma?.codigo,
      item.uc?.nome,
      item.docente?.nome,
      item.ambiente?.nome,
    ].join(" ").toLocaleLowerCase("pt-BR");
    return !search || searchable.includes(search);
  });

  elements.scheduleBody.replaceChildren();
  if (visible.length === 0) {
    appendEmptyRow("Nenhuma aula encontrada para os filtros selecionados.");
    return;
  }

  for (const item of visible) {
    const row = document.createElement("tr");
    appendCell(row, `${formatDisplayDate(item.dataAula)} · ${slotTime(item)}`);
    appendCell(row, `${item.turma?.codigo || "Turma"} · ${item.uc?.nome || "UC"}`);
    appendCell(row, item.docente?.nome || "—");
    appendCell(row, item.ambiente?.nome || "—");
    appendCell(row, item.turno || "—");
    const actions = document.createElement("td");
    actions.className = "allocation-actions";
    actions.append(
      createAllocationActionButton("reschedule", item.id, "Reagendar"),
      createAllocationActionButton("substitute", item.id, "Substituir docente"),
    );
    row.append(actions);
    elements.scheduleBody.append(row);
  }
}

function createAllocationActionButton(action, allocationId, label) {
  const button = document.createElement("button");
  button.type = "button";
  button.className = "button button-outline action-button";
  button.dataset.allocationAction = action;
  button.dataset.allocationId = allocationId;
  button.textContent = label;
  return button;
}

function handleScheduleActionClick(event) {
  const button = event.target.closest("[data-allocation-action]");
  if (!button) return;

  const allocation = allocations.find((item) => item.id === button.dataset.allocationId);
  if (!allocation) {
    showError("A aula selecionada não está mais disponível. Atualize a programação.");
    return;
  }

  selectedAllocation = allocation;
  elements.allocationActionResult.hidden = true;
  elements.allocationActionResult.textContent = "";
  elements.allocationActionResult.dataset.state = "";
  elements.allocationDialogDetails.textContent =
    `${allocation.turma?.codigo || "Turma"} · ${allocation.uc?.nome || "UC"} · ${formatDisplayDate(allocation.dataAula)} · ${slotTime(allocation)}`;

  const isReschedule = button.dataset.allocationAction === "reschedule";
  elements.allocationDialogTitle.textContent = isReschedule ? "Reagendar aula" : "Substituir docente";
  elements.rescheduleForm.hidden = !isReschedule;
  elements.substitutionForm.hidden = isReschedule;

  if (isReschedule) {
    elements.rescheduleDate.value = allocation.dataAula || "";
    updateRescheduleOptions(allocation);
  } else {
    updateSubstituteTeacherOptions(allocation);
  }

  elements.allocationDialog.showModal();
}

function updateRescheduleOptions(allocation) {
  const availableSlots = [...slots.values()]
    .filter((slot) => slot.turno === allocation.turno)
    .sort((a, b) => a.slot - b.slot);
  elements.rescheduleSlot.replaceChildren(new Option("Selecione um horário", ""));
  for (const slot of availableSlots) {
    elements.rescheduleSlot.add(
      new Option(`${slot.inicio.slice(0, 5)}–${slot.fim.slice(0, 5)}`, String(slot.slot)),
    );
  }
  if (availableSlots.some((slot) => String(slot.slot) === String(allocation.slot))) {
    elements.rescheduleSlot.value = String(allocation.slot);
  }

  elements.rescheduleEnvironment.replaceChildren(new Option("Manter ambiente atual", ""));
  for (const environment of environments) {
    elements.rescheduleEnvironment.add(
      new Option(`${environment.nome} · capacidade ${environment.capacidade}`, environment.id),
    );
  }
}

function updateSubstituteTeacherOptions(allocation) {
  elements.substituteTeacher.replaceChildren(new Option("Selecione um docente", ""));
  for (const teacher of teachers.filter((item) => item.id !== allocation.docenteId)) {
    elements.substituteTeacher.add(new Option(teacher.nome, teacher.id));
  }
}

async function submitReschedule(event) {
  event.preventDefault();
  if (!selectedAllocation) return;

  const payload = {
    dataAula: elements.rescheduleDate.value,
    slot: Number(elements.rescheduleSlot.value),
  };
  if (elements.rescheduleEnvironment.value) {
    payload.ambienteId = elements.rescheduleEnvironment.value;
  }

  await saveAllocationChange(
    `/api/alocacoes/${selectedAllocation.id}/reagendar`,
    payload,
    elements.rescheduleSubmit,
    "Salvar reagendamento",
    "Aula reagendada com sucesso.",
  );
}

async function submitSubstitution(event) {
  event.preventDefault();
  if (!selectedAllocation) return;

  await saveAllocationChange(
    `/api/alocacoes/${selectedAllocation.id}/substituir-docente`,
    { docenteId: elements.substituteTeacher.value },
    elements.substitutionSubmit,
    "Salvar substituição",
    "Docente substituído com sucesso.",
  );
}

async function saveAllocationChange(path, payload, button, defaultLabel, successMessage) {
  button.disabled = true;
  button.textContent = "Salvando...";
  elements.allocationActionResult.hidden = true;
  try {
    const response = await fetch(`${apiUrl}${path}`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload),
    });
    const responseBody = await response.text();
    if (!response.ok) {
      throw new Error(responseErrorMessage(responseBody, response.status));
    }

    await loadData();
    elements.allocationActionResult.dataset.state = "success";
    elements.allocationActionResult.textContent = successMessage;
    elements.allocationActionResult.hidden = false;
  } catch (error) {
    elements.allocationActionResult.dataset.state = "error";
    elements.allocationActionResult.textContent = `Não foi possível salvar: ${error.message}`;
    elements.allocationActionResult.hidden = false;
  } finally {
    button.disabled = false;
    button.textContent = defaultLabel;
  }
}

function responseErrorMessage(body, status) {
  if (!body) return `Falha HTTP ${status}`;
  try {
    const response = JSON.parse(body);
    if (typeof response === "string") return response;
    if (response.detail || response.title) return response.detail || response.title;
    if (response.errors) {
      const messages = Object.values(response.errors).flat();
      if (messages.length) return messages.join(" ");
    }
  } catch {
    return body;
  }
  return body;
}

function appendCell(row, text) {
  const cell = document.createElement("td");
  cell.textContent = text;
  row.append(cell);
}

function appendEmptyRow(message) {
  const row = document.createElement("tr");
  const cell = document.createElement("td");
  cell.colSpan = 6;
  cell.className = "empty-state";
  cell.textContent = message;
  row.append(cell);
  elements.scheduleBody.append(row);
}

function formatDisplayDate(value) {
  if (!value) return "Data não informada";
  return new Date(`${value}T12:00:00`).toLocaleDateString("pt-BR", {
    weekday: "short",
    day: "2-digit",
    month: "2-digit",
  });
}

function slotTime(item) {
  const slot = slots.get(`${item.turno}|${item.slot}`);
  return slot ? `${slot.inicio.slice(0, 5)}–${slot.fim.slice(0, 5)}` : `Slot ${item.slot}`;
}

function renderSummary() {
  elements.lessonCount.textContent = String(allocations.length);
  elements.classCount.textContent = String(new Set(allocations.map((item) => item.turmaId)).size);
  const now = new Date();
  const upcoming = allocations
    .filter((item) => item.dataAula && new Date(`${item.dataAula}T23:59:59`) >= now)
    .sort((a, b) => `${a.dataAula}|${a.slot}`.localeCompare(`${b.dataAula}|${b.slot}`))[0];
  elements.nextLesson.textContent = upcoming
    ? `${formatDisplayDate(upcoming.dataAula)} · ${upcoming.turma?.codigo || "Turma"}`
    : "Sem próximas aulas";
}

function renderNotices() {
  elements.noticesList.replaceChildren();
  if (notices.length === 0) {
    const empty = document.createElement("p");
    empty.className = "muted-copy";
    empty.textContent = "Nenhum aviso publicado.";
    elements.noticesList.append(empty);
    return;
  }

  for (const notice of notices.slice(0, 20)) appendNotice(notice, elements.noticesList);
}

function addNotice(notice) {
  if (!notice?.id) return;
  notices = [notice, ...notices.filter((item) => item.id !== notice.id)].slice(0, 100);
  renderNotices();
  const banner = document.createElement("div");
  banner.className = "live-banner";
  banner.textContent = notice.mensagem || "A grade foi atualizada.";
  elements.noticeRegion.prepend(banner);
  window.setTimeout(() => banner.remove(), 7000);
}

function appendNotice(notice, container) {
  const card = document.createElement("article");
  card.className = "notice-card";
  const title = document.createElement("strong");
  title.textContent = notice.mensagem || "Aviso da unidade";
  const time = document.createElement("time");
  time.dateTime = notice.criadoEm;
  time.textContent = notice.criadoEm
    ? new Date(notice.criadoEm).toLocaleString("pt-BR", { dateStyle: "short", timeStyle: "short" })
    : "";
  card.append(title, time);
  container.append(card);
}

function scheduleRefresh(message) {
  setConnectionStatus("connected", message);
  window.clearTimeout(refreshTimer);
  refreshTimer = window.setTimeout(loadData, 250);
}

function showError(message) {
  elements.error.textContent = message;
  elements.error.hidden = false;
}

function hideError() {
  elements.error.hidden = true;
  elements.error.textContent = "";
}

function startDashboard() {
  if (dashboardStarted) return;
  dashboardStarted = true;
  connectHub().then(loadData);
}

window.addEventListener("appscreenchange", (event) => {
  if (event.detail?.screenId === "dashboard-view") startDashboard();
});
if (!document.getElementById("dashboard-view").hidden) startDashboard();

})();

(() => {
  if (!document.getElementById('tv-grid')) return;

const { HubConnectionBuilder, LogLevel } = window.signalR;

const apiUrl = "http://localhost:5143";
const params = new URLSearchParams(location.search);
const shiftParam = params.get("turno") || "";
const dateParam = params.get("data") || "";

const PAGE_MS = 12000;
const NOTICE_MS = 9000;
const SOON_MIN = 30;

const el = {
  title: document.querySelector("#tv-title"),
  subtitle: document.querySelector("#tv-subtitle"),
  time: document.querySelector("#tv-time"),
  date: document.querySelector("#tv-date"),
  grid: document.querySelector("#tv-grid"),
  empty: document.querySelector("#tv-empty"),
  noticeText: document.querySelector("#tv-notice-text"),
  page: document.querySelector("#tv-page"),
  status: document.querySelector("#tv-status"),
};
const panelScreen = document.getElementById("panel-screen");

let allocations = [];
let slots = new Map();
let notices = [];
let page = 0;
let noticeIndex = 0;
let refreshTimer;
let loadError = "";
let panelStarted = false;

function pad(value) {
  return String(value).padStart(2, "0");
}

function isoDate(date) {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

function viewDate() {
  return dateParam || isoDate(new Date());
}

function toMinutes(value) {
  const [hours, minutes] = value.split(":").map(Number);
  return hours * 60 + minutes;
}

function setStatus(state, label) {
  el.status.dataset.state = state;
  el.status.textContent = label;
}

async function api(path) {
  const response = await fetch(`${apiUrl}${path}`);
  if (!response.ok) {
    const body = await response.text();
    throw new Error(body || `Falha HTTP ${response.status}`);
  }
  return response.json();
}

async function load() {
  const day = viewDate();
  try {
    const query = new URLSearchParams({ inicio: day, fim: day });
    const [items, slotItems, noticeItems] = await Promise.all([
      api(`/api/alocacoes?${query}`),
      api("/api/horarios-slots"),
      api("/api/avisos"),
    ]);
    allocations = items;
    slots = new Map(slotItems.map((slot) => [`${slot.turno}|${slot.slot}`, slot]));
    notices = noticeItems;
    loadError = "";
    setStatus("connected", "Atualizações ao vivo");
  } catch (error) {
    loadError = error.message;
    setStatus(
      "offline",
      allocations.length ? "Sem conexão — exibindo últimos dados" : "Falha na conexão",
    );
  }
  render();
  renderNotice(true);
}

function slotOf(item) {
  const slot = slots.get(`${item.turno}|${item.slot}`);
  return slot
    ? { start: slot.inicio.slice(0, 5), end: slot.fim.slice(0, 5) }
    : null;
}

function stateOf(item, now) {
  if (viewDate() !== isoDate(now)) return "";
  const time = slotOf(item);
  if (!time) return "";
  const current = now.getHours() * 60 + now.getMinutes();
  if (current >= toMinutes(time.end)) return "done";
  if (current >= toMinutes(time.start)) return "now";
  return toMinutes(time.start) - current <= SOON_MIN ? "soon" : "";
}

function visibleLessons(now) {
  return allocations
    .filter((item) => !shiftParam || item.turno === shiftParam)
    .map((item) => ({ item, time: slotOf(item), state: stateOf(item, now) }))
    .sort((a, b) =>
      (a.state === "done") - (b.state === "done") ||
      (a.time?.start || "99:99").localeCompare(b.time?.start || "99:99") ||
      (a.item.ambiente?.nome || "").localeCompare(
        b.item.ambiente?.nome || "",
        "pt-BR",
        { numeric: true },
      ));
}

function pageSize() {
  // Use as colunas realmente calculadas pelo CSS, em vez de estimar pela largura.
  const styles = window.getComputedStyle(el.grid);
  const columns = Math.max(1, styles.gridTemplateColumns.split(" ").filter(Boolean).length);
  const rowGap = Number.parseFloat(styles.rowGap) || 0;
  const availableHeight = el.grid.clientHeight;

  // Mantém uma altura mínima legível para cada cartão e evita páginas vazias
  // quando o painel acabou de ser exibido ou ainda está sendo redimensionado.
  const rows = Math.max(1, Math.floor((availableHeight + rowGap) / (220 + rowGap)));
  return columns * rows;
}

function render() {
  const now = new Date();
  const lessons = visibleLessons(now);
  const size = pageSize();
  const pages = Math.max(1, Math.ceil(lessons.length / size));
  page = ((page % pages) + pages) % pages;

  el.title.textContent = shiftParam ? `Painel de salas · ${shiftParam}` : "Painel de salas";
  el.subtitle.textContent = lessons.length
    ? `${lessons.length} aula${lessons.length > 1 ? "s" : ""} hoje`
    : "Sem aulas hoje";
  el.empty.hidden = lessons.length > 0;
  el.empty.textContent = loadError && allocations.length === 0
    ? `Não foi possível carregar as aulas: ${loadError}`
    : "Nenhuma aula programada para hoje.";
  el.page.textContent = pages > 1 ? `Página ${page + 1} de ${pages}` : "";
  el.grid.replaceChildren(
    ...lessons
      .slice(page * size, (page + 1) * size)
      .map(({ item, time, state }) => lessonCard(item, time, state)),
  );
}

function lessonCard(item, time, state) {
  const card = document.createElement("article");
  card.className = "lesson";
  card.dataset.state = state;

  const room = document.createElement("div");
  room.className = "lesson-room";
  const roomName = document.createElement("strong");
  roomName.textContent = item.ambiente?.nome || "A definir";
  room.append(roomName);

  const body = document.createElement("div");
  body.className = "lesson-body";
  const title = document.createElement("h2");
  title.className = "lesson-title";
  title.textContent = item.uc?.nome || "Unidade curricular";
  const detail = document.createElement("p");
  detail.className = "lesson-detail";
  detail.textContent = `${item.turma?.codigo || "Turma"} · ${item.docente?.nome || "Docente a definir"}`;
  const when = document.createElement("div");
  when.className = "lesson-time";
  when.append(time ? `${time.start}–${time.end}` : `Horário ${item.slot}`);

  const label = { now: "Em andamento", soon: "Em breve", done: "Encerrada" }[state];
  if (label) {
    const badge = document.createElement("span");
    badge.className = "lesson-badge";
    badge.textContent = label;
    when.append(badge);
  }
  body.append(title, detail, when);
  card.append(room, body);
  return card;
}

function renderNotice(reset = false) {
  if (reset) noticeIndex = 0;
  const recent = notices.slice(0, 5);
  if (!recent.length) {
    el.noticeText.textContent = loadError
      ? "Não foi possível carregar avisos."
      : "Sem avisos no momento.";
    return;
  }
  el.noticeText.textContent = recent[noticeIndex % recent.length].mensagem || "Aviso da unidade";
  el.noticeText.classList.remove("is-new");
  void el.noticeText.offsetWidth;
  el.noticeText.classList.add("is-new");
}

function addNotice(notice) {
  if (!notice?.id) return;
  notices = [notice, ...notices.filter((item) => item.id !== notice.id)].slice(0, 50);
  renderNotice(true);
}

function tickClock() {
  const now = new Date();
  el.time.textContent = `${pad(now.getHours())}:${pad(now.getMinutes())}`;
  el.date.textContent = now.toLocaleDateString("pt-BR", {
    weekday: "long",
    day: "numeric",
    month: "long",
  });
}

function scheduleRefresh() {
  if (panelScreen.hidden) return;
  window.clearTimeout(refreshTimer);
  refreshTimer = window.setTimeout(load, 250);
}

async function connectHub() {
  const connection = new HubConnectionBuilder()
    .withUrl(`${apiUrl}/hubs/avisos`, { withCredentials: false })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.Warning)
    .build();

  connection.on("AlocacaoAtualizada", scheduleRefresh);
  connection.on("GradeAtualizada", (event) => {
    if (event?.aviso) addNotice(event.aviso);
    scheduleRefresh();
  });
  connection.on("AlocacaoRemovida", (event) => {
    if (event?.aviso) addNotice(event.aviso);
    scheduleRefresh();
  });
  connection.on("AvisoRecebido", addNotice);
  connection.on("AvisoAtualizado", addNotice);
  connection.onreconnecting(() => setStatus("connecting", "Reconectando..."));
  connection.onreconnected(load);
  connection.onclose(() => setStatus("offline", "Sem conexão em tempo real"));

  try {
    await connection.start();
    setStatus("connected", "Atualizações ao vivo");
  } catch {
    setStatus("offline", "API indisponível");
  }
}

function startPanel() {
  if (panelStarted) {
    load();
    return;
  }
  panelStarted = true;
  window.setInterval(() => {
    if (!panelScreen.hidden) tickClock();
  }, 1000);
  window.setInterval(() => {
    if (!panelScreen.hidden) render();
  }, 30000);
  window.setInterval(() => {
    if (!panelScreen.hidden) load();
  }, 5 * 60 * 1000);
  window.setInterval(() => {
    if (panelScreen.hidden) return;
    const size = pageSize();
    const totalPages = Math.max(1, Math.ceil(visibleLessons(new Date()).length / size));
    if (totalPages > 1) {
      page = (page + 1) % totalPages;
      render();
      el.grid.classList.remove("is-turning");
      void el.grid.offsetWidth;
      el.grid.classList.add("is-turning");
    }
  }, PAGE_MS);
  window.setInterval(() => {
    if (panelScreen.hidden) return;
    noticeIndex += 1;
    renderNotice();
  }, NOTICE_MS);
  let resizeFrame = 0;
  const renderAfterResize = () => {
    if (panelScreen.hidden) return;
    window.cancelAnimationFrame(resizeFrame);
    resizeFrame = window.requestAnimationFrame(() => {
      page = 0;
      render();
    });
  };
  window.addEventListener("resize", renderAfterResize, { passive: true });
  if ("ResizeObserver" in window) {
    const gridObserver = new ResizeObserver(renderAfterResize);
    gridObserver.observe(el.grid);
  }
  window.addEventListener("keydown", (event) => {
    if (panelScreen.hidden || event.key.toLowerCase() !== "f") return;
    document.fullscreenElement
      ? document.exitFullscreen()
      : document.documentElement.requestFullscreen?.();
  });
  tickClock();
  connectHub().then(load);
}

window.addEventListener("appscreenchange", (event) => {
  if (event.detail?.screenId === "panel-screen") startPanel();
});
if (!panelScreen.hidden) startPanel();

})();

(() => {
  "use strict";

  if (!document.getElementById('management-sections')) return;

  const API_BASE = "http://localhost:5143";
  const DAYS = ["Segunda", "Terca", "Quarta", "Quinta", "Sexta", "Sabado", "Domingo"];
  const resourceState = {};
  const editState = {};
  const sectionState = {};
  const pageStatus = document.getElementById("page-status");
  const nav = document.getElementById("section-nav");
  const container = document.getElementById("management-sections");

  const referenceName = (listName, id) => {
    const item = (resourceState[listName] || []).find((entry) => entry.id === id);
    return item ? item.nome : "—";
  };
  const dtLabel = (value) => {
    if (!value) return "—";
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? String(value) : date.toLocaleString("pt-BR");
  };
  const timeLabel = (value) => String(value || "—").slice(0, 5);
  const localDateTimeValue = (value) => {
    if (!value) return "";
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return "";
    const local = new Date(date.getTime() - date.getTimezoneOffset() * 60000);
    return local.toISOString().slice(0, 16);
  };
  const definitions = [
    {
      key: "cursos", title: "Cursos", singular: "curso", endpoint: "/api/cursos",
      description: "Dados básicos dos cursos e sua modalidade de oferta.",
      fields: [
        { name: "nome", label: "Nome", required: true, maxLength: 160 },
        { name: "tipoOferta", label: "Tipo de oferta", required: true, maxLength: 80 }
      ],
      columns: [{ label: "Nome", value: (r) => r.nome }, { label: "Tipo de oferta", value: (r) => r.tipoOferta }]
    },
    {
      key: "ucs", title: "Unidades curriculares (UCs)", singular: "UC", endpoint: "/api/ucs",
      description: "Vincule cada UC a um curso e informe carga horária e ambiente necessário.",
      fields: [
        { name: "cursoId", label: "Curso", type: "select", options: "cursos", required: true, display: (r) => r.nome },
        { name: "nome", label: "Nome da UC", required: true, maxLength: 160 },
        { name: "cargaHoraria", label: "Carga horária (h)", type: "number", min: 1, step: 1, required: true },
        { name: "tipoAmbienteRequerido", label: "Tipo de ambiente", required: true, maxLength: 80 }
      ],
      columns: [
        { label: "UC", value: (r) => r.nome },
        { label: "Curso", value: (r) => referenceName("cursos", r.cursoId) },
        { label: "Carga horária", value: (r) => `${r.cargaHoraria} h` },
        { label: "Ambiente requerido", value: (r) => r.tipoAmbienteRequerido }
      ]
    },
    {
      key: "docentes", title: "Docentes", singular: "docente", endpoint: "/api/docentes",
      description: "Cadastre docentes e sua carga semanal máxima.",
      fields: [
        { name: "nome", label: "Nome", required: true, maxLength: 160 },
        { name: "cargaMaximaSemanal", label: "Carga máxima semanal (h)", type: "number", min: 1, step: 1, required: true }
      ],
      columns: [
        { label: "Nome", value: (r) => r.nome },
        { label: "Carga máxima semanal", value: (r) => `${r.cargaMaximaSemanal} h` }
      ]
    },
    {
      key: "ambientes", title: "Ambientes", singular: "ambiente", endpoint: "/api/ambientes",
      description: "Cadastre salas, laboratórios e outros ambientes da unidade.",
      fields: [
        { name: "nome", label: "Nome", required: true, maxLength: 120 },
        { name: "tipo", label: "Tipo", required: true, maxLength: 80 },
        { name: "capacidade", label: "Capacidade", type: "number", min: 1, step: 1, required: true }
      ],
      columns: [
        { label: "Nome", value: (r) => r.nome },
        { label: "Tipo", value: (r) => r.tipo },
        { label: "Capacidade", value: (r) => r.capacidade }
      ]
    },
    {
      key: "equipamentos", title: "Equipamentos", singular: "equipamento", endpoint: "/api/equipamentos",
      description: "Cadastre equipamentos e atribua-os às UCs e aos ambientes.",
      fields: [{ name: "nome", label: "Nome", required: true, maxLength: 120 }],
      update: false,
      columns: [{ label: "Nome", value: (r) => r.nome }]
    },
    {
      key: "disponibilidades", title: "Disponibilidades", singular: "disponibilidade", endpoint: "/api/disponibilidades",
      description: "Registre os dias e turnos em que cada docente pode atuar.",
      fields: [
        { name: "docenteId", label: "Docente", type: "select", options: "docentes", required: true, display: (r) => r.nome },
        { name: "diaSemana", label: "Dia da semana", type: "select", options: "days", required: true },
        { name: "turno", label: "Turno", required: true, maxLength: 40 }
      ],
      columns: [
        { label: "Docente", value: (r) => referenceName("docentes", r.docenteId) },
        { label: "Dia", value: (r) => r.diaSemana },
        { label: "Turno", value: (r) => r.turno }
      ]
    },
    {
      key: "habilitacoes", title: "Habilitações", singular: "habilitação", endpoint: "/api/habilitacoes",
      description: "Associe docentes às UCs que estão habilitados a ministrar.",
      update: false,
      fields: [
        { name: "docenteId", label: "Docente", type: "select", options: "docentes", required: true, display: (r) => r.nome },
        { name: "ucId", label: "Unidade curricular", type: "select", options: "ucs", required: true, display: (r) => r.nome }
      ],
      columns: [
        { label: "Docente", value: (r) => referenceName("docentes", r.docenteId) },
        { label: "Unidade curricular", value: (r) => referenceName("ucs", r.ucId) }
      ],
      keyFor: (r) => `${r.docenteId}/${r.ucId}`
    },
    {
      key: "bloqueios", title: "Bloqueios de ambiente", singular: "bloqueio", endpoint: "/api/bloqueios",
      description: "Bloqueie um ambiente em um intervalo de data e hora.",
      fields: [
        { name: "ambienteId", label: "Ambiente", type: "select", options: "ambientes", required: true, display: (r) => r.nome },
        { name: "inicio", label: "Início", type: "datetime-local", required: true },
        { name: "fim", label: "Fim", type: "datetime-local", required: true },
        { name: "motivo", label: "Motivo", required: true, maxLength: 300 }
      ],
      columns: [
        { label: "Ambiente", value: (r) => referenceName("ambientes", r.ambienteId) },
        { label: "Início", value: (r) => dtLabel(r.inicio) },
        { label: "Fim", value: (r) => dtLabel(r.fim) },
        { label: "Motivo", value: (r) => r.motivo }
      ]
    },
    {
      key: "horarios-slots", title: "Horários e slots", singular: "slot", endpoint: "/api/horarios-slots",
      description: "Configure os intervalos de aula por turno. O turno e o número do slot formam a chave.",
      fields: [
        { name: "turno", label: "Turno", required: true, maxLength: 40 },
        { name: "slot", label: "Número do slot", type: "number", min: 0, step: 1, required: true },
        { name: "inicio", label: "Início", type: "time", required: true },
        { name: "fim", label: "Fim", type: "time", required: true }
      ],
      keyFor: (r) => `${r.turno}/${r.slot}`,
      columns: [
        { label: "Turno", value: (r) => r.turno },
        { label: "Slot", value: (r) => r.slot },
        { label: "Início", value: (r) => timeLabel(r.inicio) },
        { label: "Fim", value: (r) => timeLabel(r.fim) }
      ]
    }
  ];

  function element(tag, className, text) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined && text !== null) node.textContent = String(text);
    return node;
  }

  async function request(path, options) {
    const response = await fetch(`${API_BASE}${path}`, {
      ...options,
      headers: { "Content-Type": "application/json", ...(options && options.headers) }
    });
    const body = await response.text();
    let data = null;
    if (body) {
      try { data = JSON.parse(body); } catch { data = body; }
    }
    if (!response.ok) {
      const details = typeof data === "string"
        ? data
        : data && [data.detail, data.title, data.message, formatValidationErrors(data.errors)]
          .filter((part, index, parts) => part && parts.indexOf(part) === index)
          .join(" ");
      throw new Error(details || `A API respondeu HTTP ${response.status}.`);
    }
    return data;
  }

  function formatValidationErrors(errors) {
    if (!errors || typeof errors !== "object") return "";
    return Object.entries(errors)
      .map(([field, messages]) => `${field}: ${Array.isArray(messages) ? messages.join(", ") : messages}`)
      .join(" · ");
  }

  function setPageStatus(message, state) {
    pageStatus.textContent = message;
    pageStatus.dataset.state = state || "";
  }

  function setMessage(node, message, state) {
    node.textContent = message;
    node.dataset.state = state || "";
  }

  async function loadAll() {
    const results = await Promise.all(definitions.map(async (definition) => {
      try {
        const rows = await request(definition.endpoint);
        resourceState[definition.key] = Array.isArray(rows) ? rows : [];
        return null;
      } catch (error) {
        resourceState[definition.key] = resourceState[definition.key] || [];
        return `${definition.title}: ${error.message}`;
      }
    }));
    render();
    const failures = results.filter(Boolean);
    if (failures.length) setPageStatus(`Alguns dados não puderam ser carregados. ${failures.join(" | ")}`, "error");
    else setPageStatus("Dados carregados da API.", "");
  }

  function getOptions(field) {
    if (field.options === "days") return DAYS.map((day) => ({ id: day, label: day }));
    return (resourceState[field.options] || []).map((item) => ({
      id: item.id,
      label: field.display ? field.display(item) : item.nome
    }));
  }

  function makeField(definition, field, currentValue) {
    const label = element("label", "field", field.label);
    const id = `field-${definition.key}-${field.name}`;
    label.htmlFor = id;
    let input;
    if (field.type === "select") {
      input = document.createElement("select");
      const prompt = document.createElement("option");
      prompt.value = "";
      prompt.textContent = "Selecione…";
      input.append(prompt);
      for (const option of getOptions(field)) {
        const optionNode = document.createElement("option");
        optionNode.value = option.id;
        optionNode.textContent = option.label;
        input.append(optionNode);
      }
    } else {
      input = document.createElement("input");
      input.type = field.type || "text";
      if (field.maxLength) input.maxLength = field.maxLength;
      if (field.min !== undefined) input.min = String(field.min);
      if (field.step !== undefined) input.step = String(field.step);
    }
    input.id = id;
    input.name = field.name;
    input.required = Boolean(field.required);
    if (currentValue !== undefined && currentValue !== null) {
      if (field.type === "datetime-local") input.value = localDateTimeValue(currentValue);
      else if (field.type === "time") input.value = timeLabel(currentValue);
      else input.value = String(currentValue);
    }
    label.append(input);
    return label;
  }

  function makeSection(definition, index) {
    const details = document.createElement("details");
    details.className = "management-card";
    details.id = `section-${definition.key}`;
    details.open = sectionState[definition.key] !== undefined ? sectionState[definition.key] : index === 0;
    details.addEventListener("toggle", () => { sectionState[definition.key] = details.open; });

    const summary = document.createElement("summary");
    const summaryText = document.createElement("span");
    const title = element("strong", "section-title", definition.title);
    const description = element("span", "section-description", definition.description);
    summaryText.append(title, description);
    summary.append(summaryText);
    details.append(summary);

    const content = element("div", "section-content");
    const form = document.createElement("form");
    form.className = "form-grid";
    form.noValidate = false;
    const editingKey = editState[definition.key];
    const record = editingKey === undefined
      ? null
      : (resourceState[definition.key] || []).find((row) => rowKey(definition, row) === editingKey) || null;
    for (const field of definition.fields) {
      form.append(makeField(definition, field, record && record[field.name]));
    }

    const actions = element("div", "form-actions");
    const submit = element("button", "button button-primary", record ? "Salvar alterações" : `Adicionar ${definition.singular}`);
    submit.type = "submit";
    actions.append(submit);
    let cancel = null;
    if (record) {
      cancel = element("button", "button button-secondary", "Cancelar edição");
      cancel.type = "button";
      cancel.addEventListener("click", () => {
        delete editState[definition.key];
        render();
      });
      actions.append(cancel);
    }
    form.append(actions);

    const message = element("p", "form-message");
    message.setAttribute("role", "status");
    message.setAttribute("aria-live", "polite");
    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      await saveRecord(definition, form, message, submit, record);
    });
    content.append(form, message);

    const heading = element("h3", "records-heading", `Registros (${(resourceState[definition.key] || []).length})`);
    content.append(heading, makeTable(definition));

    if (definition.key === "equipamentos") content.append(makeAssignmentForms());
    details.append(content);
    return details;
  }

  function rowKey(definition, row) {
    if (definition.keyFor) return definition.keyFor(row);
    return row.id;
  }

  function makeTable(definition) {
    const wrapper = element("div", "table-wrap");
    const table = document.createElement("table");
    const caption = element("caption", "visually-hidden", `Registros de ${definition.title}`);
    table.append(caption);
    const head = document.createElement("thead");
    const headRow = document.createElement("tr");
    for (const column of definition.columns) headRow.append(element("th", "", column.label));
    headRow.append(element("th", "", "Ações"));
    head.append(headRow);
    table.append(head);
    const body = document.createElement("tbody");
    const rows = resourceState[definition.key] || [];
    if (!rows.length) {
      const row = document.createElement("tr");
      const cell = element("td", "empty-cell", "Nenhum registro cadastrado.");
      cell.colSpan = definition.columns.length + 1;
      row.append(cell);
      body.append(row);
    }
    for (const item of rows) {
      const row = document.createElement("tr");
      for (const column of definition.columns) row.append(element("td", "", column.value(item) ?? "—"));
      const actionsCell = document.createElement("td");
      const actions = element("div", "row-actions");
      if (definition.update !== false) {
        const edit = element("button", "button button-secondary", "Editar");
        edit.type = "button";
        edit.setAttribute("aria-label", `Editar ${definition.singular}: ${definition.columns[0].value(item)}`);
        edit.addEventListener("click", () => {
          editState[definition.key] = rowKey(definition, item);
          sectionState[definition.key] = true;
          render();
          document.getElementById(`field-${definition.key}-${definition.fields[0].name}`).focus();
        });
        actions.append(edit);
      }
      const remove = element("button", "button button-danger", "Excluir");
      remove.type = "button";
      remove.setAttribute("aria-label", `Excluir ${definition.singular}: ${definition.columns[0].value(item)}`);
      remove.addEventListener("click", async () => {
        const identifyingText = definition.columns[0].value(item);
        if (!window.confirm(`Excluir ${definition.singular} “${identifyingText}”?`)) return;
        try {
          await request(deletePath(definition, item), { method: "DELETE" });
          delete editState[definition.key];
          setPageStatus(`${definition.singular} excluído.`, "success");
          await loadAll();
        } catch (error) {
          setPageStatus(`Não foi possível excluir ${definition.singular}: ${error.message}`, "error");
        }
      });
      actions.append(remove);
      actionsCell.append(actions);
      row.append(actionsCell);
      body.append(row);
    }
    table.append(body);
    wrapper.append(table);
    return wrapper;
  }

  function deletePath(definition, record) {
    if (definition.key === "habilitacoes") {
      return `${definition.endpoint}/${encodeURIComponent(record.docenteId)}/${encodeURIComponent(record.ucId)}`;
    }
    if (definition.key === "horarios-slots") {
      return `${definition.endpoint}/${encodeURIComponent(record.turno)}/${encodeURIComponent(record.slot)}`;
    }
    return `${definition.endpoint}/${encodeURIComponent(record.id)}`;
  }

  async function saveRecord(definition, form, message, submit, record) {
    if (!form.reportValidity()) return;
    const formData = new FormData(form);
    const payload = {};
    for (const field of definition.fields) {
      let value = formData.get(field.name);
      if (field.type === "number") value = Number(value);
      if (field.type === "datetime-local") value = new Date(value).toISOString();
      if (field.type === "time" && value && value.length === 5) value += ":00";
      payload[field.name] = value;
    }
    if (record && definition.key !== "horarios-slots") payload.id = record.id;
    const editing = Boolean(record);
    const path = editing
      ? `${definition.endpoint}/${definition.key === "horarios-slots"
        ? `${encodeURIComponent(record.turno)}/${encodeURIComponent(record.slot)}`
        : encodeURIComponent(record.id)}`
      : definition.endpoint;
    submit.disabled = true;
    try {
      await request(path, { method: editing ? "PUT" : "POST", body: JSON.stringify(payload) });
      delete editState[definition.key];
      setMessage(message, `${definition.singular} ${editing ? "atualizado" : "adicionado"} com sucesso.`, "success");
      setPageStatus(`${definition.title}: alterações salvas.`, "success");
      form.reset();
      await loadAll();
    } catch (error) {
      setMessage(message, error.message, "error");
      setPageStatus(`Não foi possível salvar ${definition.singular}.`, "error");
    } finally {
      submit.disabled = false;
    }
  }

  function makeAssignmentForms() {
    const grid = element("div", "assignment-grid");
    grid.append(
      makeAssignmentForm("ucs", "UC", "equipamentosRequeridos", "equipamentoId"),
      makeAssignmentForm("ambientes", "Ambiente", "equipamentosInstalados", "equipamentoId")
    );
    return grid;
  }

  function makeAssignmentForm(targetKey, targetLabel, relationKey, relationIdKey) {
    const card = element("section", "assignment-card");
    card.setAttribute("aria-labelledby", `assign-${targetKey}-title`);
    const title = element("h3", "", `Equipamentos por ${targetLabel.toLowerCase()}`);
    title.id = `assign-${targetKey}-title`;
    const form = element("form", "form-grid");
    const targetField = {
      name: targetKey === "ucs" ? "ucId" : "ambienteId",
      label: targetLabel,
      type: "select",
      options: targetKey,
      required: true,
      display: (item) => item.nome
    };
    const targetLabelNode = makeField({ key: `assign-${targetKey}` }, targetField);
    const targetSelect = targetLabelNode.querySelector("select");
    targetSelect.addEventListener("change", () => {
      equipmentSelect.value = "";
      const selected = (resourceState[targetKey] || []).find((row) => row.id === targetSelect.value);
      const relations = selected && selected[relationKey] ? selected[relationKey] : [];
      const ids = relations.map((relation) => relation[relationIdKey] || (relation.equipamento && relation.equipamento.id));
      for (const option of equipmentSelect.options) option.selected = ids.includes(option.value);
    });

    const equipmentLabel = element("label", "field", "Equipamentos");
    equipmentLabel.htmlFor = `assign-${targetKey}-equipment`;
    const equipmentSelect = document.createElement("select");
    equipmentSelect.id = `assign-${targetKey}-equipment`;
    equipmentSelect.name = "equipamentoIds";
    equipmentSelect.multiple = true;
    equipmentSelect.setAttribute("aria-describedby", `assign-${targetKey}-hint`);
    for (const equipment of resourceState.equipamentos || []) {
      const option = document.createElement("option");
      option.value = equipment.id;
      option.textContent = equipment.nome;
      equipmentSelect.append(option);
    }
    equipmentLabel.append(equipmentSelect);
    const hint = element("span", "section-description", "Use Ctrl (Windows) ou Command (Mac) para selecionar vários. Nenhuma seleção remove todos.");
    hint.id = `assign-${targetKey}-hint`;
    const submit = element("button", "button button-primary", "Salvar equipamentos");
    submit.type = "submit";
    const message = element("p", "form-message");
    message.setAttribute("role", "status");
    message.setAttribute("aria-live", "polite");
    form.append(targetLabelNode, equipmentLabel, hint, submit);
    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      if (!form.reportValidity()) return;
      const targetId = targetSelect.value;
      const ids = Array.from(equipmentSelect.selectedOptions, (option) => option.value);
      const path = targetKey === "ucs"
        ? `/api/equipamentos/ucs/${encodeURIComponent(targetId)}`
        : `/api/equipamentos/ambientes/${encodeURIComponent(targetId)}`;
      submit.disabled = true;
      try {
        await request(path, { method: "PUT", body: JSON.stringify(ids) });
        setMessage(message, "Equipamentos atualizados.", "success");
        setPageStatus("Atribuições de equipamentos salvas.", "success");
        await loadAll();
      } catch (error) {
        setMessage(message, error.message, "error");
        setPageStatus("Não foi possível salvar a atribuição.", "error");
      } finally {
        submit.disabled = false;
      }
    });
    card.append(title, form, message);
    return card;
  }

  function render() {
    nav.replaceChildren();
    container.replaceChildren();
    definitions.forEach((definition, index) => {
      const link = document.createElement("a");
      link.href = `#section-${definition.key}`;
      link.textContent = definition.title;
      nav.append(link);
      container.append(makeSection(definition, index));
    });
  }

  function loadManagement() {
    loadAll().catch((error) => setPageStatus(`Erro ao carregar dados: ${error.message}`, "error"));
  }

  window.addEventListener("appscreenchange", (event) => {
    if (event.detail?.screenId === "management-screen") loadManagement();
  });
  if (!document.getElementById("management-screen").hidden) loadManagement();
})();
