(() => {
  'use strict';

  const API_BASE = 'https://localhost:7092/api';
  const POLLING_INTERVAL_MS = 15000;
  const TV_PAGE_SIZE = 6;
  const TV_ROTATE_MS = 10000;

  const TURNOS = {
    1: 'Manhã',
    2: 'Tarde',
    3: 'Noite'
  };

  const DIAS_SEMANA = ['Domingo', 'Segunda-feira', 'Terça-feira', 'Quarta-feira', 'Quinta-feira', 'Sexta-feira', 'Sábado'];

  const state = {
    activeScreen: 'dashboard-view',
    allocations: [],
    notices: [],
    classes: [],
    courses: [],
    teachers: [],
    environments: [],
    ucs: [],
    blocks: [],
    slots: [],
    selectedAllocation: null,
    tvPageIndex: 0
  };

  const $ = (id) => document.getElementById(id);

  // =========================================================================
  // INICIALIZAÇÃO E NAVEGAÇÃO
  // =========================================================================
  function init() {
    setupDefaultDates();
    bindNavigation();
    bindDashboardEvents();
    startClock();
    setupRealtime();
    loadAllData();

    setInterval(() => {
      loadAllData(true);
    }, POLLING_INTERVAL_MS);

    setInterval(() => {
      if (state.activeScreen === 'panel-screen') {
        rotateTvPage();
      }
    }, TV_ROTATE_MS);
  }

  function setupDefaultDates() {
    const today = new Date();
    const nextWeek = new Date(today);
    nextWeek.setDate(today.getDate() + 7);

    $('date-from').value = toIsoDate(today);
    $('date-to').value = toIsoDate(nextWeek);
    $('class-start').value = toIsoDate(today);

    const semesterEnd = new Date(today);
    semesterEnd.setMonth(today.getMonth() + 5);
    $('class-end').value = toIsoDate(semesterEnd);
  }

  function bindNavigation() {
    document.querySelectorAll('.topbar-link[data-screen]').forEach((btn) => {
      btn.addEventListener('click', () => switchScreen(btn.dataset.screen));
    });

    document.querySelector('[data-nav-home]')?.addEventListener('click', (e) => {
      e.preventDefault();
      switchScreen('dashboard-view');
    });

    // Atalho ESC sai do modo tela cheia TV
    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape' && state.activeScreen === 'panel-screen') {
        switchScreen('dashboard-view');
      }
    });
  }

  function switchScreen(screenId) {
    state.activeScreen = screenId;

    const screens = ['dashboard-view', 'management-screen', 'panel-screen'];
    screens.forEach((id) => {
      const el = $(id);
      if (el) el.hidden = id !== screenId;
    });

    document.querySelectorAll('.topbar-link[data-screen]').forEach((btn) => {
      if (btn.dataset.screen === screenId) {
        btn.setAttribute('aria-current', 'page');
      } else {
        btn.removeAttribute('aria-current');
      }
    });

    document.body.classList.toggle('is-panel-mode', screenId === 'panel-screen');

    if (screenId === 'management-screen') {
      renderManagementSections();
    } else if (screenId === 'panel-screen') {
      renderTvPanel();
    }
  }

  // =========================================================================
  // COMUNICAÇÃO COM API E SIGNALR
  // =========================================================================
  async function apiFetch(path, options = {}) {
    const res = await fetch(`${API_BASE}${path}`, {
      headers: { 'Content-Type': 'application/json', ...(options.headers || {}) },
      ...options
    });
    if (!res.ok) {
      let msg = `Erro HTTP ${res.status}`;
      try {
        const err = await res.json();
        const errors = err.errors && typeof err.errors === 'object'
          ? Object.values(err.errors).flat().join(' | ')
          : '';
        msg = err.mensagem || err.detail || err.title || err.message || errors ||
          (Array.isArray(err.erros) ? err.erros.join(' | ') : msg);
      } catch (_) {}
      throw new Error(msg);
    }
    if (res.status === 204) return null;
    return res.json();
  }

  async function loadAllData(silent = false) {
    const loadErrorEl = $('load-error');
    if (!silent && loadErrorEl) loadErrorEl.hidden = true;

    try {
      const [cadastros, grade, avisos] = await Promise.all([
        apiFetch('/cadastros/resumo'),
        apiFetch('/ensalamento/grade'),
        apiFetch('/avisos')
      ]);

      state.courses = cadastros.cursos || [];
      state.ucs = cadastros.unidadesCurriculares || [];
      state.classes = cadastros.turmas || [];
      state.teachers = cadastros.docentes || [];
      state.environments = cadastros.ambientes || [];
      state.blocks = cadastros.bloqueios || [];
      state.slots = cadastros.horariosSlots || [];
      state.allocations = Array.isArray(grade) ? grade : [];
      state.notices = Array.isArray(avisos) ? avisos : [];

      populateSelects();
      renderDashboard();
      renderTvPanel();

      if (state.activeScreen === 'management-screen') {
        renderManagementSections();
      }

      $('last-updated').textContent = `Atualizado às ${new Date().toLocaleTimeString('pt-BR')}`;
      $('page-status').textContent = 'Dados sincronizados com o servidor.';
    } catch (err) {
      if (!silent && loadErrorEl) {
        loadErrorEl.textContent = `Falha ao carregar dados: ${err.message}`;
        loadErrorEl.hidden = false;
      }
      $('page-status').textContent = `Erro ao sincronizar: ${err.message}`;
    }
  }

  function setupRealtime() {
    if (!window.signalR) {
      setConnectionStatus('polling', 'Polling (15s)');
      return;
    }

    const hub = new signalR.HubConnectionBuilder()
      .withUrl('https://localhost:7092/hubs/mural')
      .withAutomaticReconnect()
      .build();

    hub.on('ReceberAtualizacao', (evento) => {
      showTopNotice(evento?.resumo || 'Grade atualizada em tempo real.');
      loadAllData(true);
    });

    hub.onreconnecting(() => setConnectionStatus('connecting', 'Reconectando...'));
    hub.onreconnected(() => {
      setConnectionStatus('connected', 'Conectado (Tempo real)');
      loadAllData(true);
    });
    hub.onclose(() => setConnectionStatus('polling', 'Polling ativo'));

    hub.start()
      .then(() => setConnectionStatus('connected', 'Conectado (Tempo real)'))
      .catch(() => setConnectionStatus('polling', 'Polling (15s)'));
  }

  function setConnectionStatus(stateName, label) {
    const conn = $('connection-status');
    const connLabel = $('connection-label');
    const tvStatus = $('tv-status');

    if (conn) conn.dataset.state = stateName;
    if (connLabel) connLabel.textContent = label;
    if (tvStatus) {
      tvStatus.dataset.state = stateName;
      tvStatus.textContent = label;
    }
  }

  function showTopNotice(message) {
    const region = $('notice-region');
    if (!region) return;
    region.innerHTML = `<div class="banner">${escapeHtml(message)}</div>`;
    setTimeout(() => {
      region.innerHTML = '';
    }, 8000);
  }

  // =========================================================================
  // MURAL: DASHBOARD, FILTROS, GERAÇÃO E MODAIS
  // =========================================================================
  function bindDashboardEvents() {
    $('refresh-button').addEventListener('click', () => loadAllData());

    $('filters-form').addEventListener('submit', (e) => {
      e.preventDefault();
      renderScheduleTable();
    });

    $('search-filter').addEventListener('input', () => renderScheduleTable());
    $('shift-filter').addEventListener('change', () => renderScheduleTable());

    // Gerar grade com OR-Tools
    $('generation-form').addEventListener('submit', async (e) => {
      e.preventDefault();
      const btn = $('generate-button');
      const resultEl = $('generation-result');
      const turmaId = $('generation-class').value;

      btn.disabled = true;
      resultEl.textContent = 'Otimizando grade com OR-Tools...';

      try {
        resultEl.textContent = turmaId === 'all'
          ? 'Otimizando grade da unidade...'
          : 'Gerando grade da turma...';
        const res = await apiFetch('/ensalamento/resolver', {
          method: 'POST',
          body: JSON.stringify({
            turmaId: turmaId && turmaId !== 'all' ? turmaId : null
          })
        });
        resultEl.textContent = `${res.mensagem} (${res.tempoMs}ms)`;
        await loadAllData(true);
      } catch (err) {
        resultEl.textContent = `Erro: ${err.message}`;
      } finally {
        btn.disabled = false;
      }
    });

    // Subtela Cadastro de Turma
    $('open-class-registration').addEventListener('click', () => {
      $('dashboard-screen').hidden = true;
      $('class-registration-screen').hidden = false;
      $('class-form-result').textContent = '';
    });

    $('cancel-class-registration').addEventListener('click', () => {
      $('class-registration-screen').hidden = true;
      $('dashboard-screen').hidden = false;
    });

    $('class-form').addEventListener('submit', async (e) => {
      e.preventDefault();
      const btn = $('class-submit-button');
      const resultEl = $('class-form-result');
      btn.disabled = true;

      const payload = {
        cursoId: $('class-course').value,
        turno: $('class-shift').value,
        qtdAlunos: Number($('class-students').value),
        inicio: $('class-start').value,
        fim: $('class-end').value
      };

      try {
        const created = await apiFetch('/cadastros/turmas', {
          method: 'POST',
          body: JSON.stringify(payload)
        });
        resultEl.textContent = `Turma ${created.codigo} cadastrada com sucesso!`;
        e.target.reset();
        setupDefaultDates();
        await loadAllData(true);
      } catch (err) {
        resultEl.textContent = `Erro ao salvar turma: ${err.message}`;
      } finally {
        btn.disabled = false;
      }
    });

    // Modal Reagendamento / Substituição
    $('close-allocation-dialog').addEventListener('click', () => $('allocation-dialog').close());

    $('reschedule-form').addEventListener('submit', async (e) => {
      e.preventDefault();
      const alloc = state.selectedAllocation;
      if (!alloc) return;

      const resultEl = $('allocation-action-result');
      resultEl.hidden = false;
      resultEl.textContent = 'Validando conflitos e salvando...';

      const newSlot = Number($('reschedule-slot').value);
      const newEnvId = $('reschedule-environment').value || null;

      try {
        await apiFetch(`/alocacoes/${alloc.id}/reagendar`, {
          method: 'POST',
          body: JSON.stringify({
            dataAula: $('reschedule-date').value,
            slot: newSlot,
            ambienteId: newEnvId
          })
        });
        resultEl.textContent = 'Reagendamento concluído sem conflitos!';
        await loadAllData(true);
        setTimeout(() => $('allocation-dialog').close(), 900);
      } catch (err) {
        resultEl.textContent = `Bloqueado: ${err.message}`;
      }
    });

    $('substitution-form').addEventListener('submit', async (e) => {
      e.preventDefault();
      const alloc = state.selectedAllocation;
      if (!alloc) return;

      const resultEl = $('allocation-action-result');
      resultEl.hidden = false;
      resultEl.textContent = 'Aplicando substituição docente...';

      try {
        await apiFetch(`/alocacoes/${alloc.id}/substituir-docente`, {
          method: 'POST',
          body: JSON.stringify({
            docenteId: $('substitute-teacher').value
          })
        });
        resultEl.textContent = 'Substituição salva com sucesso!';
        await loadAllData(true);
        setTimeout(() => $('allocation-dialog').close(), 900);
      } catch (err) {
        resultEl.textContent = `Erro: ${err.message}`;
      }
    });
  }

  function populateSelects() {
    const genSelect = $('generation-class');
    if (genSelect) {
      genSelect.innerHTML = `<option value="all">Todas as turmas (${state.classes.length})</option>` +
        state.classes.map((c) => `<option value="${escapeHtml(c.id)}">${escapeHtml(c.codigo)} — ${escapeHtml(c.curso?.nome || '')}</option>`).join('');
    }

    const courseSelect = $('class-course');
    if (courseSelect) {
      courseSelect.innerHTML = `<option value="">Selecione um curso</option>` +
        state.courses.map((c) => `<option value="${escapeHtml(c.id)}">${escapeHtml(c.nome)}</option>`).join('');
    }

    const shiftSelect = $('class-shift');
    if (shiftSelect) {
      const shifts = [...new Set(state.slots.map((slot) => slot.turno))];
      shiftSelect.innerHTML = `<option value="">Selecione um turno</option>` +
        shifts.map((turno) => `<option value="${escapeHtml(turno)}">${escapeHtml(turno)}</option>`).join('');
    }

    const slotSelect = $('reschedule-slot');
    if (slotSelect) {
      slotSelect.innerHTML = `<option value="">Selecione um horário</option>` +
        state.slots.map((slot) =>
          `<option value="${slot.slot}">${escapeHtml(getSlotLabel(slot.slot, slot.turno))}</option>`
        ).join('');
    }

    const envSelect = $('reschedule-environment');
    if (envSelect) {
      envSelect.innerHTML = `<option value="">Manter ambiente atual</option>` +
        state.environments.map((a) => `<option value="${escapeHtml(a.id)}">${escapeHtml(a.nome)} (Cap: ${a.capacidade})</option>`).join('');
    }
  }

  function renderDashboard() {
    renderSummary();
    renderPending();
    renderScheduleTable();
    renderNotices();
  }

  function renderSummary() {
    const distinctClasses = new Set(state.allocations.map((a) => a.turmaCodigo)).size;
    $('lesson-count').textContent = state.allocations.length;
    $('class-count').textContent = distinctClasses;

    const first = state.allocations[0];
    $('next-lesson').textContent = first
      ? `${first.turmaCodigo} • ${getSlotLabel(first.slot).split(' ')[0]}`
      : 'Nenhuma';

    const pendencias = computePendingItems();
    $('pending-total').textContent = pendencias.length;
  }

  function computePendingItems() {
    const items = [];
    const allocatedClassIds = new Set(state.allocations.map((a) => a.turmaId));

    state.classes.forEach((t) => {
      if (!allocatedClassIds.has(t.id)) {
        items.push(`Turma ${t.codigo} (${t.curso?.nome || 'Curso'}) ainda não possui aulas alocadas.`);
      }
    });

    state.blocks.forEach((b) => {
      items.push(`Ambiente ${b.ambiente?.nome || b.ambienteId} com bloqueio ativo: ${b.motivo}.`);
    });

    return items;
  }

  function renderPending() {
    const pendencias = computePendingItems();
    const panel = $('pending-panel');
    if (!pendencias.length) {
      panel.hidden = true;
      return;
    }

    panel.hidden = false;
    $('pending-pill').textContent = `${pendencias.length} item(ns)`;
    $('pending-list').innerHTML = pendencias.map((p) => `<li>${escapeHtml(p)}</li>`).join('');
  }

  function renderScheduleTable() {
    const tbody = $('schedule-body');
    const shiftFilter = $('shift-filter').value;
    const search = $('search-filter').value.trim().toLowerCase();

    const filtered = state.allocations.filter((a) => {
      if (shiftFilter && String(a.turno) !== shiftFilter) return false;
      if (search) {
        const hay = `${a.turmaCodigo} ${a.ucNome} ${a.docenteNome} ${a.ambienteNome}`.toLowerCase();
        if (!hay.includes(search)) return false;
      }
      const dateFrom = $('date-from').value;
      const dateTo = $('date-to').value;
      if (a.dataAula && dateFrom && a.dataAula < dateFrom) return false;
      if (a.dataAula && dateTo && a.dataAula > dateTo) return false;
      return true;
    });

    if (!filtered.length) {
      tbody.innerHTML = `<tr><td class="empty-state" colspan="6">Nenhuma aula encontrada para os filtros selecionados.</td></tr>`;
      return;
    }

    tbody.innerHTML = filtered.map((a) => `
      <tr>
        <td>
          <strong>${DIAS_SEMANA[a.diaSemana] || `Dia ${a.diaSemana}`}</strong><br />
          <small class="muted-copy">${escapeHtml(a.horarioLabel || getSlotLabel(a.slot, a.turnoTexto))}</small>
        </td>
        <td>
          <span class="badge">${escapeHtml(a.turmaCodigo)}</span><br />
          <strong>${escapeHtml(a.ucNome)}</strong>
        </td>
        <td>${escapeHtml(a.docenteNome)}</td>
        <td>${escapeHtml(a.ambienteNome)}</td>
        <td>${TURNOS[a.turno] || '—'}</td>
        <td>
          <div class="row-actions">
            <button class="button button-outline button-sm" type="button" data-action="reschedule" data-id="${a.id}">Reagendar</button>
            <button class="button button-outline button-sm" type="button" data-action="substitute" data-id="${a.id}">Substituir</button>
          </div>
        </td>
      </tr>
    `).join('');

    tbody.querySelectorAll('button[data-action]').forEach((btn) => {
      btn.addEventListener('click', () => {
        const alloc = state.allocations.find((x) => String(x.id) === btn.dataset.id);
        if (alloc) openAllocationDialog(alloc, btn.dataset.action);
      });
    });
  }

  async function openAllocationDialog(alloc, mode) {
    state.selectedAllocation = alloc;
    const dialog = $('allocation-dialog');
    const resForm = $('reschedule-form');
    const subForm = $('substitution-form');
    const resultEl = $('allocation-action-result');

    resultEl.hidden = true;
    resForm.hidden = mode !== 'reschedule';
    subForm.hidden = mode !== 'substitute';

    $('allocation-dialog-details').textContent =
      `${alloc.turmaCodigo} • ${alloc.ucNome} | Atual: ${DIAS_SEMANA[alloc.diaSemana]}, ${alloc.horarioLabel || getSlotLabel(alloc.slot, alloc.turnoTexto)} — ${alloc.ambienteNome}`;

    if (mode === 'reschedule') {
      $('allocation-dialog-title').textContent = 'Reagendar aula';
      $('reschedule-date').value = alloc.dataAula || nextDateForWeekday(alloc.diaSemana);
      const availableSlots = state.slots.filter((slot) => slot.turno === alloc.turnoTexto);
      $('reschedule-slot').innerHTML = `<option value="">Selecione um horário</option>` +
        availableSlots.map((slot) =>
          `<option value="${slot.slot}">${escapeHtml(getSlotLabel(slot.slot, slot.turno))}</option>`
        ).join('');
      $('reschedule-slot').value = String(alloc.slot);
    } else {
      $('allocation-dialog-title').textContent = 'Substituir docente';
      const subSelect = $('substitute-teacher');
      subSelect.innerHTML = `<option value="">Buscando docentes aptos...</option>`;

      try {
        const aptos = await apiFetch(`/ensalamento/substitutos?alocacaoId=${encodeURIComponent(alloc.id)}`);
        if (aptos.length) {
          subSelect.innerHTML = aptos.map((d) =>
            `<option value="${escapeHtml(d.docenteId)}">${escapeHtml(d.docenteNome)}</option>`
          ).join('');
        } else {
          subSelect.innerHTML = `<option value="">Nenhum docente apto disponível</option>`;
          resultEl.hidden = false;
          resultEl.textContent = 'Nenhum docente habilitado e sem conflito está disponível para esta aula.';
        }
      } catch (err) {
        subSelect.innerHTML = `<option value="">Não foi possível carregar docentes</option>`;
        resultEl.hidden = false;
        resultEl.textContent = `Erro ao consultar docentes aptos: ${err.message}`;
      }
    }

    dialog.showModal();
  }

  function renderNotices() {
    const container = $('notices-list');
    if (!state.notices.length) {
      container.innerHTML = `<p class="muted-copy">Nenhum aviso publicado no momento.</p>`;
      return;
    }

    container.innerHTML = state.notices.map((n) => `
      <article class="notice-card">
        <span class="badge">${escapeHtml(n.tipo || 'Geral')}</span>
        <strong>${escapeHtml(n.tipo || 'Aviso')}</strong>
        <p>${escapeHtml(n.mensagem)}</p>
        <time>${new Date(n.criadoEm).toLocaleString('pt-BR')}</time>
      </article>
    `).join('');
  }

  // =========================================================================
  // TELA 2: GESTÃO DE CADASTROS
  // =========================================================================
  function renderManagementSections() {
    const nav = $('section-nav');
    const container = $('management-sections');

    const sections = [
      { id: 'sec-ambientes', label: `Ambientes (${state.environments.length})` },
      { id: 'sec-docentes', label: `Docentes (${state.teachers.length})` },
      { id: 'sec-ucs', label: `Unidades Curriculares (${state.ucs.length})` },
      { id: 'sec-avisos', label: `Avisos (${state.notices.length})` }
    ];

    nav.innerHTML = sections.map((s) => `<a href="#${s.id}">${s.label}</a>`).join('');

    container.innerHTML = `
      <article id="sec-ambientes" class="panel">
        <h2>Ambientes e Laboratórios</h2>
        <form id="mgmt-env-form" class="management-grid">
          <label>Nome <input name="nome" required placeholder="Lab. Automação 02" /></label>
          <label>Tipo <input name="tipo" required placeholder="Lab Automação" /></label>
          <label>Capacidade <input name="capacidade" type="number" value="25" min="1" required /></label>
          <div style="display:flex;align-items:flex-end;">
            <button class="button button-primary" type="submit">Adicionar ambiente</button>
          </div>
        </form>
        <div class="table-wrap">
          <table>
            <thead><tr><th>Nome</th><th>Tipo</th><th>Capacidade</th></tr></thead>
            <tbody>
              ${state.environments.map((e) => `<tr><td>${escapeHtml(e.nome)}</td><td>${escapeHtml(e.tipo)}</td><td>${e.capacidade}</td></tr>`).join('')}
            </tbody>
          </table>
        </div>
      </article>

      <article id="sec-docentes" class="panel">
        <h2>Docentes</h2>
        <form id="mgmt-teacher-form" class="management-grid">
          <label>Nome <input name="nome" required placeholder="Prof. Marcos Lima" /></label>
          <label>Carga Máx (horas semanais) <input name="cargaMaximaSemanal" type="number" value="16" min="1" required /></label>
          <div style="display:flex;align-items:flex-end;">
            <button class="button button-primary" type="submit">Adicionar docente</button>
          </div>
        </form>
        <div class="table-wrap">
          <table>
            <thead><tr><th>Nome</th><th>Carga Máx.</th></tr></thead>
            <tbody>
              ${state.teachers.map((t) => `<tr><td>${escapeHtml(t.nome)}</td><td>${t.cargaMaximaSemanal} horas/semana</td></tr>`).join('')}
            </tbody>
          </table>
        </div>
      </article>

      <article id="sec-ucs" class="panel">
        <h2>Unidades Curriculares</h2>
        <form id="mgmt-uc-form" class="management-grid">
          <label>Curso
            <select name="cursoId" required>
              <option value="">Selecione um curso</option>
              ${state.courses.map((c) => `<option value="${escapeHtml(c.id)}">${escapeHtml(c.nome)}</option>`).join('')}
            </select>
          </label>
          <label>Nome da UC <input name="nome" required placeholder="CLP Avançado" /></label>
          <label>Carga horária (horas) <input name="cargaHoraria" type="number" value="2" min="1" required /></label>
          <label>Ambiente Requerido <input name="tipoAmbienteRequerido" required placeholder="Lab Automação" /></label>
          <div style="display:flex;align-items:flex-end;">
            <button class="button button-primary" type="submit">Adicionar UC</button>
          </div>
        </form>
        <div class="table-wrap">
          <table>
            <thead><tr><th>UC</th><th>Curso</th><th>Carga</th><th>Ambiente Requerido</th></tr></thead>
            <tbody>
              ${state.ucs.map((u) => `<tr><td>${escapeHtml(u.nome)}</td><td>${escapeHtml(u.curso?.nome || '')}</td><td>${u.cargaHorariaSlots} horas</td><td>${escapeHtml(u.tipoAmbienteRequerido)}</td></tr>`).join('')}
            </tbody>
          </table>
        </div>
      </article>

      <article id="sec-avisos" class="panel">
        <h2>Publicar Aviso no Mural</h2>
        <form id="mgmt-notice-form" class="management-grid">
          <label>Tipo
            <select name="tipo">
              <option value="Geral">Geral</option>
              <option value="Troca de Sala">Troca de Sala</option>
              <option value="Urgente">Urgente</option>
            </select>
          </label>
          <label>Mensagem <input name="mensagem" required placeholder="Turma TAI-M1 realocada para Lab. 02" /></label>
          <div style="display:flex;align-items:flex-end;">
            <button class="button button-primary" type="submit">Publicar aviso</button>
          </div>
        </form>
      </article>
    `;

    bindManagementForms();
  }

  function bindManagementForms() {
    $('mgmt-env-form')?.addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      await saveManagementForm('/cadastros/ambientes', {
          nome: fd.get('nome'),
          tipo: fd.get('tipo'),
          capacidade: Number(fd.get('capacidade'))
      });
    });

    $('mgmt-teacher-form')?.addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      await saveManagementForm('/cadastros/docentes', {
          nome: fd.get('nome'),
          cargaMaximaSemanal: Number(fd.get('cargaMaximaSemanal'))
      });
    });

    $('mgmt-uc-form')?.addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      await saveManagementForm('/cadastros/ucs', {
          cursoId: fd.get('cursoId'),
          nome: fd.get('nome'),
          cargaHoraria: Number(fd.get('cargaHoraria')),
          tipoAmbienteRequerido: fd.get('tipoAmbienteRequerido')
      });
    });

    $('mgmt-notice-form')?.addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      await saveManagementForm('/avisos', {
          tipo: fd.get('tipo'),
          mensagem: fd.get('mensagem')
      });
    });
  }

  async function saveManagementForm(path, payload) {
    try {
      await apiFetch(path, {
        method: 'POST',
        body: JSON.stringify(payload)
      });
      await loadAllData(true);
    } catch (err) {
      $('page-status').textContent = `Erro ao salvar: ${err.message}`;
    }
  }

  // =========================================================================
  // TELA 3: PAINEL DE SALAS (TV / QUIOSQUE)
  // =========================================================================
  function startClock() {
    const update = () => {
      const now = new Date();
      const timeEl = $('tv-time');
      const dateEl = $('tv-date');
      if (timeEl) timeEl.textContent = now.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' });
      if (dateEl) {
        dateEl.textContent = now.toLocaleDateString('pt-BR', {
          weekday: 'long', day: '2-digit', month: 'long'
        });
      }
    };
    update();
    setInterval(update, 1000);
  }

  function rotateTvPage() {
    const totalPages = Math.max(1, Math.ceil(state.allocations.length / TV_PAGE_SIZE));
    state.tvPageIndex = (state.tvPageIndex + 1) % totalPages;
    renderTvPanel();
  }

  function renderTvPanel() {
    const grid = $('tv-grid');
    const emptyEl = $('tv-empty');
    const subtitle = $('tv-subtitle');
    const pageEl = $('tv-page');
    const noticeText = $('tv-notice-text');

    if (!grid) return;

    subtitle.textContent = `${state.allocations.length} aula(s) programada(s) • Pressione ESC para sair`;

    if (state.notices.length) {
      noticeText.textContent = state.notices.map((n) => `${n.tipo}: ${n.mensagem}`).join('  •  ');
    } else {
      noticeText.textContent = 'Sem avisos no momento.';
    }

    if (!state.allocations.length) {
      grid.innerHTML = '';
      emptyEl.hidden = false;
      pageEl.textContent = '';
      return;
    }

    emptyEl.hidden = true;
    const totalPages = Math.ceil(state.allocations.length / TV_PAGE_SIZE);
    if (state.tvPageIndex >= totalPages) state.tvPageIndex = 0;

    const start = state.tvPageIndex * TV_PAGE_SIZE;
    const slice = state.allocations.slice(start, start + TV_PAGE_SIZE);

    pageEl.textContent = `Página ${state.tvPageIndex + 1} de ${totalPages}`;

    grid.innerHTML = slice.map((a) => `
      <article class="tv-card">
        <div class="tv-card-top">
          <span class="tv-room">${escapeHtml(a.ambienteNome)}</span>
          <span class="tv-time-slot">${DIAS_SEMANA[a.diaSemana]?.slice(0, 3).toUpperCase()} • ${escapeHtml(a.horarioLabel || getSlotLabel(a.slot, a.turnoTexto))}</span>
        </div>
        <div class="tv-class">${escapeHtml(a.turmaCodigo)}</div>
        <div class="tv-uc">${escapeHtml(a.ucNome)}</div>
        <div class="tv-teacher">Docente: ${escapeHtml(a.docenteNome)}</div>
      </article>
    `).join('');
  }

  // =========================================================================
  // UTILITÁRIOS
  // =========================================================================
  function getSlotLabel(slotId, turno) {
    const slot = state.slots.find((item) =>
      String(item.slot) === String(slotId) && (!turno || item.turno === turno));
    if (!slot) return `Slot ${slotId}`;
    const start = String(slot.inicio).slice(0, 5);
    const end = String(slot.fim).slice(0, 5);
    return `${start} - ${end} (${slot.turno})`;
  }

  function nextDateForWeekday(weekday) {
    const date = new Date();
    date.setHours(12, 0, 0, 0);
    for (let offset = 0; offset < 7; offset += 1) {
      if (date.getDay() === Number(weekday)) return toIsoDate(date);
      date.setDate(date.getDate() + 1);
    }
    return toIsoDate(date);
  }

  function toIsoDate(date) {
    return date.toISOString().split('T')[0];
  }

  function escapeHtml(value) {
    return String(value ?? '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  document.addEventListener('DOMContentLoaded', init);
})();