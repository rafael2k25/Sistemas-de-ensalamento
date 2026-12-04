// Painel de pendências: turmas sem aulas no período e aulas sem docente ou ambiente.
// Reaproveita os formulários existentes (geração de grade, reagendar, substituir docente).
(function () {
  const MAX_ITEMS = 30;

  const panel = document.createElement("section");
  panel.className = "panel pending-panel";
  panel.hidden = true;
  panel.setAttribute("aria-labelledby", "pending-title");
  panel.innerHTML =
    '<div class="panel-heading"><div><p class="eyebrow">ATENÇÃO</p><h2 id="pending-title">Pendências</h2></div>' +
    '<span id="pending-pill" class="pending-pill"></span></div><ul id="pending-list" class="pending-list"></ul>';
  document.querySelector(".content-grid").before(panel);

  const card = document.createElement("article");
  card.className = "summary-card";
  card.innerHTML = '<span class="summary-label">Pendências</span><strong id="pending-total">—</strong>';
  document.querySelector(".summary-grid").append(card);

  const list = panel.querySelector("#pending-list");
  const pill = panel.querySelector("#pending-pill");
  const total = card.querySelector("#pending-total");

  function shortDate(value) {
    return value ? new Date(`${value}T12:00:00`).toLocaleDateString("pt-BR", { day: "2-digit", month: "2-digit" }) : "";
  }

  // Dispara o mesmo fluxo dos botões da tabela, mesmo que a linha esteja filtrada.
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

  window.renderPendencias = function ({ allocations, classes, start, end }) {
    const items = [];
    const withLessons = new Set(allocations.map((a) => a.turmaId));

    for (const turma of classes) {
      if (turma.fim >= start && turma.inicio <= end && !withLessons.has(turma.id)) {
        items.push({
          text: `Turma ${turma.codigo} (${turma.turno}) não tem aulas no período`,
          label: "Gerar grade",
          run: () => focusGeneration(turma.id),
        });
      }
    }
    for (const a of allocations) {
      const who = `${a.turma?.codigo || "Turma"} · ${a.uc?.nome || "UC"} · ${shortDate(a.dataAula)}`;
      if (!a.docente?.nome) items.push({ text: `${who} está sem docente`, label: "Definir docente", run: () => openAction("substitute", a.id) });
      if (!a.ambiente?.nome) items.push({ text: `${who} está sem ambiente`, label: "Definir ambiente", run: () => openAction("reschedule", a.id) });
    }

    total.textContent = String(items.length);
    card.dataset.alert = String(items.length > 0);
    panel.hidden = items.length === 0;
    pill.textContent = `${items.length} pendente${items.length === 1 ? "" : "s"}`;

    list.replaceChildren();
    for (const item of items.slice(0, MAX_ITEMS)) {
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
    if (items.length > MAX_ITEMS) {
      const more = document.createElement("li");
      more.className = "pending-more";
      more.textContent = `E mais ${items.length - MAX_ITEMS} pendência(s).`;
      list.append(more);
    }
  };
})();
