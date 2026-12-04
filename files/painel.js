const { HubConnectionBuilder, LogLevel } = window.signalR;

// Parâmetros opcionais: ?turno=Noturno  &data=2026-12-04  &api=http://localhost:5143
const params = new URLSearchParams(location.search);
const apiUrl = params.get("api") || "http://localhost:5143";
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

let allocations = [];
let slots = new Map();
let notices = [];
let page = 0;
let noticeIndex = 0;
let refreshTimer;

function pad(n) { return String(n).padStart(2, "0"); }
function isoDate(d) { return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`; }
function viewDate() { return dateParam || isoDate(new Date()); }
function toMinutes(hhmm) { const [h, m] = hhmm.split(":").map(Number); return h * 60 + m; }

function setStatus(state, label) {
  el.status.dataset.state = state;
  el.status.textContent = label;
}

async function api(path) {
  const response = await fetch(`${apiUrl}${path}`);
  if (!response.ok) throw new Error(`HTTP ${response.status}`);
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
    slots = new Map(slotItems.map((s) => [`${s.turno}|${s.slot}`, s]));
    notices = noticeItems;
    setStatus("connected", "Atualizações ao vivo");
  } catch {
    setStatus("offline", "Sem conexão — exibindo últimos dados");
  }
  render();
  renderNotice(true);
}

function slotOf(item) {
  const s = slots.get(`${item.turno}|${item.slot}`);
  return s ? { start: s.inicio.slice(0, 5), end: s.fim.slice(0, 5) } : null;
}

function stateOf(item, now) {
  if (viewDate() !== isoDate(now)) return "";
  const t = slotOf(item);
  if (!t) return "";
  const current = now.getHours() * 60 + now.getMinutes();
  if (current >= toMinutes(t.end)) return "done";
  if (current >= toMinutes(t.start)) return "now";
  return toMinutes(t.start) - current <= SOON_MIN ? "soon" : "";
}

function visibleLessons(now) {
  return allocations
    .filter((item) => !shiftParam || item.turno === shiftParam)
    .map((item) => ({ item, time: slotOf(item), state: stateOf(item, now) }))
    .sort((a, b) =>
      (a.state === "done") - (b.state === "done") ||
      (a.time?.start || "99:99").localeCompare(b.time?.start || "99:99") ||
      (a.item.ambiente?.nome || "").localeCompare(b.item.ambiente?.nome || "", "pt-BR", { numeric: true }));
}

function pageSize() {
  const columns = Math.max(1, Math.floor(el.grid.clientWidth / 440));
  const rows = Math.max(1, Math.floor(el.grid.clientHeight / 150));
  return columns * rows;
}

function render() {
  const now = new Date();
  const lessons = visibleLessons(now);
  const size = pageSize();
  const pages = Math.max(1, Math.ceil(lessons.length / size));
  if (page >= pages) page = 0;

  el.title.textContent = shiftParam ? `Painel de salas · ${shiftParam}` : "Painel de salas";
  el.subtitle.textContent = lessons.length
    ? `${lessons.length} aula${lessons.length > 1 ? "s" : ""} hoje`
    : "Sem aulas hoje";
  el.empty.hidden = lessons.length > 0;
  el.page.textContent = pages > 1 ? `Página ${page + 1} de ${pages}` : "";

  el.grid.replaceChildren(...lessons.slice(page * size, (page + 1) * size).map(({ item, time, state }) => lessonCard(item, time, state)));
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
  if (!recent.length) { el.noticeText.textContent = "Sem avisos no momento."; return; }
  el.noticeText.textContent = recent[noticeIndex % recent.length].mensagem || "Aviso da unidade";
  el.noticeText.classList.remove("is-new");
  void el.noticeText.offsetWidth;
  el.noticeText.classList.add("is-new");
}

function addNotice(notice) {
  if (!notice?.id) return;
  notices = [notice, ...notices.filter((n) => n.id !== notice.id)].slice(0, 50);
  renderNotice(true);
}

function tickClock() {
  const now = new Date();
  el.time.textContent = `${pad(now.getHours())}:${pad(now.getMinutes())}`;
  el.date.textContent = now.toLocaleDateString("pt-BR", { weekday: "long", day: "numeric", month: "long" });
}

function scheduleRefresh() {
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
  connection.on("GradeAtualizada", (e) => { if (e?.aviso) addNotice(e.aviso); scheduleRefresh(); });
  connection.on("AlocacaoRemovida", (e) => { if (e?.aviso) addNotice(e.aviso); scheduleRefresh(); });
  connection.on("AvisoRecebido", addNotice);
  connection.on("AvisoAtualizado", addNotice);
  connection.onreconnecting(() => setStatus("connecting", "Reconectando..."));
  connection.onreconnected(load);
  connection.onclose(() => setStatus("offline", "Sem conexão em tempo real"));

  try { await connection.start(); setStatus("connected", "Atualizações ao vivo"); }
  catch { setStatus("offline", "API indisponível"); }
}

// Rotinas periódicas
window.setInterval(tickClock, 1000);
window.setInterval(render, 30000); // atualiza "em andamento" / "encerrada"
window.setInterval(load, 5 * 60 * 1000); // garantia caso o SignalR perca algum evento
window.setInterval(() => {
  const size = pageSize();
  if (visibleLessons(new Date()).length > size) {
    page += 1;
    render();
    el.grid.classList.remove("is-turning");
    void el.grid.offsetWidth;
    el.grid.classList.add("is-turning");
  }
}, PAGE_MS);
window.setInterval(() => { noticeIndex += 1; renderNotice(); }, NOTICE_MS);
window.addEventListener("resize", render);
window.addEventListener("keydown", (e) => {
  if (e.key.toLowerCase() === "f") document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen?.();
});

tickClock();
connectHub().then(load);
