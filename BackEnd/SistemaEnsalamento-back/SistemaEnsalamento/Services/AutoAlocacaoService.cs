using Google.OrTools.Sat;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Services;

public sealed class AutoAlocacaoService : IAutoAlocacaoService
{
    private const double PrimarySolveSeconds = 15;
    private const double BalanceSolveSeconds = 5;

    private readonly SistemaEnsalamentoDbContext _context;

    public AutoAlocacaoService(SistemaEnsalamentoDbContext context) => _context = context;

    public async Task<AutoAlocacaoSolution> SolveAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var turmas = await _context.Turmas.AsNoTracking()
            .Where(t => t.Fim >= today && t.Inicio <= t.Fim)
            .OrderBy(t => t.Codigo)
            .ToListAsync(cancellationToken);

        if (turmas.Count == 0)
            return new AutoAlocacaoSolution(
                true, "NoActiveTurmas", 0, Array.Empty<Alocacao>(), Array.Empty<AutoAlocacaoPendencia>());

        var ucs = await _context.Ucs.AsNoTracking().ToListAsync(cancellationToken);
        var docentes = await _context.Docentes.AsNoTracking().ToListAsync(cancellationToken);
        var ambientes = await _context.Ambientes.AsNoTracking().ToListAsync(cancellationToken);
        var habilitacoes = await _context.Habilitacoes.AsNoTracking().ToListAsync(cancellationToken);
        var disponibilidades = await _context.Disponibilidades.AsNoTracking().ToListAsync(cancellationToken);
        var bloqueios = await _context.Bloqueios.AsNoTracking().ToListAsync(cancellationToken);
        var alocacoesExistentes = await _context.Alocacoes.AsNoTracking().ToListAsync(cancellationToken);
        var ucEquipamentos = await _context.UcEquipamentos.AsNoTracking().ToListAsync(cancellationToken);
        var ambienteEquipamentos = await _context.AmbienteEquipamentos.AsNoTracking().ToListAsync(cancellationToken);
        var horarios = await _context.HorariosSlots.AsNoTracking().ToListAsync(cancellationToken);

        var slotMap = horarios
            .GroupBy(s => (AlocacaoService.Normalize(s.Turno), s.Slot))
            .ToDictionary(g => g.Key, g => g.First());
        var durationBySlot = slotMap.ToDictionary(
            pair => pair.Key,
            pair => (int)(pair.Value.Fim.ToTimeSpan() - pair.Value.Inicio.ToTimeSpan()).TotalMinutes);
        var ucsByCourse = ucs.ToLookup(u => u.CursoId);
        var qualifications = habilitacoes
            .Select(h => (h.UcId, h.DocenteId))
            .ToHashSet();
        var availability = disponibilidades
            .Select(d => (
                d.DocenteId,
                Day: AlocacaoService.Normalize(d.DiaSemana),
                Turno: AlocacaoService.Normalize(d.Turno)))
            .ToHashSet();
        var requiredEquipmentByUc = ucEquipamentos
            .GroupBy(e => e.UcId)
            .ToDictionary(g => g.Key, g => g.Select(e => e.EquipamentoId).ToHashSet());
        var installedEquipmentByRoom = ambienteEquipamentos
            .GroupBy(e => e.AmbienteId)
            .ToDictionary(g => g.Key, g => g.Select(e => e.EquipamentoId).ToHashSet());
        var teacherRecurringMinutes = alocacoesExistentes
            .Where(a => !a.DataAula.HasValue)
            .GroupBy(a => a.DocenteId)
            .ToDictionary(g => g.Key, g => g.Sum(a => GetDuration(a, durationBySlot)));
        var teacherMinutesByWeek = alocacoesExistentes
            .Where(a => a.DataAula.HasValue)
            .GroupBy(a => (a.DocenteId, Week: AlocacaoService.WeekStart(a.DataAula!.Value)))
            .ToDictionary(g => g.Key, g => g.Sum(a => GetDuration(a, durationBySlot)));
        var teacherById = docentes.ToDictionary(d => d.Id);
        var nowMinutes = (int)DateTime.Now.TimeOfDay.TotalMinutes;

        var model = new CpModel();
        var lessonDecisions = new List<LessonDecision>();
        var remainingMinutesByLoad = new Dictionary<LoadKey, long>();
        var loadInfoByKey = new Dictionary<LoadKey, (Turma Turma, Uc Uc)>();
        foreach (var turma in turmas)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var courseUcs = ucsByCourse[turma.CursoId].ToList();
            var periodDates = AlocacaoService.EnumerateTeachingDates(turma.Inicio, turma.Fim);
            var periodWeekCount = periodDates
                .Select(AlocacaoService.WeekStart)
                .Distinct()
                .Count();
            var futureDates = periodDates.Where(date => date >= today).ToList();
            var slots = horarios
                .Where(slot => AlocacaoService.Normalize(slot.Turno) == AlocacaoService.Normalize(turma.Turno))
                .Where(slot => slot.Fim > slot.Inicio)
                .OrderBy(slot => slot.Slot)
                .ToList();

            foreach (var uc in courseUcs)
            {
                var loadKey = new LoadKey(turma.Id, uc.Id);
                var totalRequiredMinutes = checked((long)uc.CargaHoraria * 60);
                var existingDatedMinutes = alocacoesExistentes
                    .Where(a => a.TurmaId == turma.Id &&
                                a.UcId == uc.Id &&
                                a.DataAula.HasValue &&
                                a.DataAula.Value >= turma.Inicio &&
                                a.DataAula.Value <= turma.Fim)
                    .Sum(a => (long)GetDuration(a, durationBySlot));
                var recurringMinutesPerWeek = alocacoesExistentes
                    .Where(a => a.TurmaId == turma.Id && a.UcId == uc.Id && !a.DataAula.HasValue)
                    .Sum(a => (long)GetDuration(a, durationBySlot));
                var remainingMinutes = Math.Max(
                    0,
                    totalRequiredMinutes - existingDatedMinutes - recurringMinutesPerWeek * periodWeekCount);

                remainingMinutesByLoad[loadKey] = remainingMinutes;
                loadInfoByKey[loadKey] = (turma, uc);

                if (remainingMinutes == 0 || futureDates.Count == 0 || slots.Count == 0)
                    continue;

                var requiredEquipment = requiredEquipmentByUc.GetValueOrDefault(uc.Id) ?? new HashSet<Guid>();
                var eligibleRooms = ambientes
                    .Where(room =>
                        AlocacaoService.Normalize(room.Tipo) == AlocacaoService.Normalize(uc.TipoAmbienteRequerido) &&
                        room.Capacidade >= turma.QtdAlunos &&
                        requiredEquipment.IsSubsetOf(
                            installedEquipmentByRoom.GetValueOrDefault(room.Id) ?? new HashSet<Guid>()))
                    .ToList();
                if (eligibleRooms.Count == 0)
                    continue;

                foreach (var date in futureDates)
                {
                    var dayName = AlocacaoService.DayName(date.DayOfWeek);
                    var week = AlocacaoService.WeekStart(date);
                    var dayAvailability = availability
                        .Where(a => a.Day == AlocacaoService.Normalize(dayName) &&
                                    a.Turno == AlocacaoService.Normalize(turma.Turno))
                        .Select(a => a.DocenteId)
                        .ToHashSet();

                    foreach (var slot in slots)
                    {
                        var durationMinutes = (int)(slot.Fim.ToTimeSpan() - slot.Inicio.ToTimeSpan()).TotalMinutes;
                        if (durationMinutes <= 0 ||
                            durationMinutes > remainingMinutes ||
                            (date == today && (int)slot.Inicio.ToTimeSpan().TotalMinutes < nowMinutes))
                            continue;

                        var startMinute = (int)slot.Inicio.ToTimeSpan().TotalMinutes;
                        var endMinute = (int)slot.Fim.ToTimeSpan().TotalMinutes;
                        if (HasExistingConflict(
                                alocacoesExistentes, slotMap, turma.Id, null, null,
                                date, startMinute, endMinute))
                            continue;

                        var eligibleTeachers = docentes
                            .Where(teacher =>
                                teacher.CargaMaximaSemanal > 0 &&
                                qualifications.Contains((uc.Id, teacher.Id)) &&
                                dayAvailability.Contains(teacher.Id) &&
                                GetRemainingTeacherMinutes(
                                    teacher, week, teacherMinutesByWeek, teacherRecurringMinutes) >= durationMinutes &&
                                !HasExistingConflict(
                                    alocacoesExistentes, slotMap, turma.Id, teacher.Id, null,
                                    date, startMinute, endMinute))
                            .ToList();
                        if (eligibleTeachers.Count == 0)
                            continue;

                        var eligibleRoomsForSlot = eligibleRooms
                            .Where(room =>
                                !HasExistingConflict(
                                    alocacoesExistentes, slotMap, turma.Id, null, room.Id,
                                    date, startMinute, endMinute) &&
                                !bloqueios.Any(block =>
                                    block.AmbienteId == room.Id &&
                                    block.Inicio < date.ToDateTime(slot.Fim) &&
                                    block.Fim > date.ToDateTime(slot.Inicio)))
                            .ToList();
                        if (eligibleRoomsForSlot.Count == 0)
                            continue;

                        var decision = new LessonDecision(
                            new LessonCandidate(
                                turma, uc, date, week, slot, durationMinutes, startMinute, endMinute),
                            model.NewBoolVar($"lesson_{lessonDecisions.Count}"));

                        foreach (var teacher in eligibleTeachers)
                        {
                            decision.Teachers.Add(new TeacherChoice(
                                teacher.Id,
                                week,
                                durationMinutes,
                                startMinute,
                                endMinute,
                                model.NewBoolVar($"teacher_{lessonDecisions.Count}_{teacher.Id:N}")));
                        }

                        foreach (var room in eligibleRoomsForSlot)
                        {
                            decision.Rooms.Add(new RoomChoice(
                                room.Id,
                                startMinute,
                                endMinute,
                                model.NewBoolVar($"room_{lessonDecisions.Count}_{room.Id:N}")));
                        }

                        model.Add(LinearExpr.Sum(decision.Teachers.Select(choice => (LinearExpr)choice.Variable)) ==
                                  decision.Scheduled);
                        model.Add(LinearExpr.Sum(decision.Rooms.Select(choice => (LinearExpr)choice.Variable)) ==
                                  decision.Scheduled);
                        lessonDecisions.Add(decision);
                    }
                }
            }
        }

        if (lessonDecisions.Count == 0)
        {
            return CreateSolution(
                true,
                "NoCandidates",
                0,
                Array.Empty<Alocacao>(),
                durationBySlot,
                remainingMinutesByLoad,
                loadInfoByKey);
        }

        AddNoOverlap(
            model,
            lessonDecisions.Select(decision => new ResourceInterval(
                decision.Candidate.Turma.Id,
                decision.Candidate.Date,
                decision.Candidate.StartMinute,
                decision.Candidate.EndMinute,
                decision.Scheduled)));
        AddNoOverlap(
            model,
            lessonDecisions.SelectMany(decision => decision.Teachers.Select(choice => new ResourceInterval(
                choice.TeacherId,
                decision.Candidate.Date,
                choice.StartMinute,
                choice.EndMinute,
                choice.Variable))));
        AddNoOverlap(
            model,
            lessonDecisions.SelectMany(decision => decision.Rooms.Select(choice => new ResourceInterval(
                choice.RoomId,
                decision.Candidate.Date,
                choice.StartMinute,
                choice.EndMinute,
                choice.Variable))));

        foreach (var group in lessonDecisions.GroupBy(d => new LoadKey(d.Candidate.Turma.Id, d.Candidate.Uc.Id)))
        {
            var expression = WeightedMinutes(group.Select(d => d.Scheduled), group.Select(d => d.Candidate.DurationMinutes));
            model.Add(expression <= remainingMinutesByLoad[group.Key]);
        }

        var teacherChoicesByWeek = lessonDecisions
            .SelectMany(decision => decision.Teachers.Select(choice => new
            {
                Decision = decision,
                Choice = choice
            }))
            .GroupBy(item => (item.Choice.TeacherId, item.Choice.Week))
            .ToList();
        var teacherLoadsByWeek = new Dictionary<DateOnly, List<IntVar>>();
        var teacherLoadUpperBoundsByWeek = new Dictionary<DateOnly, List<long>>();

        foreach (var group in teacherChoicesByWeek)
        {
            var teacher = teacherById[group.Key.TeacherId];
            var fixedMinutes = teacherMinutesByWeek.GetValueOrDefault((teacher.Id, group.Key.Week)) +
                               teacherRecurringMinutes.GetValueOrDefault(teacher.Id);
            var availableMinutes = GetRemainingTeacherMinutes(
                teacher, group.Key.Week, teacherMinutesByWeek, teacherRecurringMinutes);
            var choices = group.ToList();
            var assignedMinutes = WeightedMinutes(
                choices.Select(item => item.Choice.Variable),
                choices.Select(item => item.Choice.DurationMinutes));
            model.Add(assignedMinutes <= availableMinutes);

            var load = model.NewIntVar(
                fixedMinutes,
                fixedMinutes + availableMinutes,
                $"teacher_load_{teacher.Id:N}_{group.Key.Week:yyyyMMdd}");
            model.Add(load == fixedMinutes + assignedMinutes);
            if (!teacherLoadsByWeek.TryGetValue(group.Key.Week, out var weeklyLoads))
            {
                weeklyLoads = new List<IntVar>();
                teacherLoadsByWeek[group.Key.Week] = weeklyLoads;
            }
            weeklyLoads.Add(load);
            if (!teacherLoadUpperBoundsByWeek.TryGetValue(group.Key.Week, out var weeklyUpperBounds))
            {
                weeklyUpperBounds = new List<long>();
                teacherLoadUpperBoundsByWeek[group.Key.Week] = weeklyUpperBounds;
            }
            weeklyUpperBounds.Add(fixedMinutes + availableMinutes);
        }

        var weeklySpreads = new List<IntVar>();
        foreach (var (week, loads) in teacherLoadsByWeek)
        {
            if (loads.Count < 2)
                continue;

            var maxBound = teacherLoadUpperBoundsByWeek[week].Max();
            var maximum = model.NewIntVar(0, maxBound, $"max_teacher_load_{week:yyyyMMdd}");
            var minimum = model.NewIntVar(0, maxBound, $"min_teacher_load_{week:yyyyMMdd}");
            var spread = model.NewIntVar(0, maxBound, $"teacher_load_spread_{week:yyyyMMdd}");
            model.AddMaxEquality(maximum, loads);
            model.AddMinEquality(minimum, loads);
            model.Add(spread == maximum - minimum);
            weeklySpreads.Add(spread);
        }

        var totalMinutesExpression = WeightedMinutes(
            lessonDecisions.Select(decision => decision.Scheduled),
            lessonDecisions.Select(decision => decision.Candidate.DurationMinutes));
        model.Maximize(totalMinutesExpression);

        cancellationToken.ThrowIfCancellationRequested();
        var primarySolver = CreateSolver(PrimarySolveSeconds);
        var primaryStatus = primarySolver.Solve(model);
        if (primaryStatus == CpSolverStatus.ModelInvalid)
            throw new InvalidOperationException($"O modelo de auto-alocação é inválido: {primarySolver.ResponseStats()}");

        if (primaryStatus is not (CpSolverStatus.Optimal or CpSolverStatus.Feasible))
        {
            return CreateSolution(
                false,
                primaryStatus.ToString(),
                0,
                Array.Empty<Alocacao>(),
                durationBySlot,
                remainingMinutesByLoad,
                loadInfoByKey);
        }

        var selectedSolver = primarySolver;
        var selectedStatus = primaryStatus;
        var bestMinutes = primarySolver.Value(totalMinutesExpression);
        if (weeklySpreads.Count > 0)
        {
            model.Add(totalMinutesExpression == bestMinutes);
            model.Minimize(LinearExpr.Sum(weeklySpreads));
            cancellationToken.ThrowIfCancellationRequested();
            var balanceSolver = CreateSolver(BalanceSolveSeconds);
            var balanceStatus = balanceSolver.Solve(model);
            if (balanceStatus is CpSolverStatus.Optimal or CpSolverStatus.Feasible)
            {
                selectedSolver = balanceSolver;
                selectedStatus = balanceStatus;
            }
        }

        var generated = lessonDecisions
            .Where(decision => selectedSolver.BooleanValue(decision.Scheduled))
            .Select(decision => ToAllocation(decision, selectedSolver))
            .ToList();
        var actualMinutes = generated.Sum(allocation =>
            GetDuration(allocation, durationBySlot));

        cancellationToken.ThrowIfCancellationRequested();
        return CreateSolution(
            true,
            selectedStatus.ToString(),
            actualMinutes,
            generated,
            durationBySlot,
            remainingMinutesByLoad,
            loadInfoByKey);
    }

    private static AutoAlocacaoSolution CreateSolution(
        bool hasSolution,
        string solverStatus,
        long allocatedMinutes,
        IReadOnlyList<Alocacao> generated,
        IReadOnlyDictionary<(string Turno, int Slot), int> durationBySlot,
        IReadOnlyDictionary<LoadKey, long> remainingMinutesByLoad,
        IReadOnlyDictionary<LoadKey, (Turma Turma, Uc Uc)> loadInfoByKey)
    {
        var newMinutesByLoad = generated
            .GroupBy(a => new LoadKey(a.TurmaId, a.UcId))
            .ToDictionary(g => g.Key, g => g.Sum(a => GetDuration(a, durationBySlot)));
        var pending = remainingMinutesByLoad
            .Select(pair => new AutoAlocacaoPendencia(
                pair.Key.TurmaId,
                loadInfoByKey[pair.Key].Turma.Codigo,
                pair.Key.UcId,
                loadInfoByKey[pair.Key].Uc.Nome,
                Math.Max(0, pair.Value - newMinutesByLoad.GetValueOrDefault(pair.Key))))
            .Where(item => item.MinutosPendentes > 0)
            .OrderBy(item => item.TurmaCodigo)
            .ThenBy(item => item.UcNome)
            .ToList();

        return new AutoAlocacaoSolution(
            hasSolution,
            solverStatus,
            allocatedMinutes,
            generated,
            pending);
    }

    private static Alocacao ToAllocation(LessonDecision decision, CpSolver solver)
    {
        var candidate = decision.Candidate;
        var teacher = decision.Teachers.Single(choice => solver.BooleanValue(choice.Variable));
        var room = decision.Rooms.Single(choice => solver.BooleanValue(choice.Variable));

        return new Alocacao
        {
            Id = Guid.NewGuid(),
            TurmaId = candidate.Turma.Id,
            UcId = candidate.Uc.Id,
            DocenteId = teacher.TeacherId,
            AmbienteId = room.RoomId,
            DiaSemana = AlocacaoService.DayName(candidate.Date.DayOfWeek),
            Turno = candidate.Turma.Turno,
            Slot = candidate.Slot.Slot,
            DataAula = candidate.Date
        };
    }

    private static bool HasExistingConflict(
        IEnumerable<Alocacao> existing,
        IReadOnlyDictionary<(string Turno, int Slot), HorarioSlot> slotMap,
        Guid turmaId,
        Guid? docenteId,
        Guid? ambienteId,
        DateOnly date,
        int startMinute,
        int endMinute)
    {
        var day = AlocacaoService.Normalize(AlocacaoService.DayName(date.DayOfWeek));
        foreach (var reservation in existing)
        {
            var appliesOnDate = reservation.DataAula == date ||
                               (!reservation.DataAula.HasValue &&
                                AlocacaoService.Normalize(reservation.DiaSemana) == day);
            if (!appliesOnDate ||
                (reservation.TurmaId != turmaId &&
                 (!docenteId.HasValue || reservation.DocenteId != docenteId.Value) &&
                 (!ambienteId.HasValue || reservation.AmbienteId != ambienteId.Value)) ||
                !slotMap.TryGetValue((AlocacaoService.Normalize(reservation.Turno), reservation.Slot), out var slot))
                continue;

            var reservedStart = (int)slot.Inicio.ToTimeSpan().TotalMinutes;
            var reservedEnd = (int)slot.Fim.ToTimeSpan().TotalMinutes;
            if (startMinute < reservedEnd && endMinute > reservedStart)
                return true;
        }

        return false;
    }

    private static long GetRemainingTeacherMinutes(
        Docente teacher,
        DateOnly week,
        IReadOnlyDictionary<(Guid DocenteId, DateOnly Week), long> datedMinutes,
        IReadOnlyDictionary<Guid, long> recurringMinutes)
    {
        var available = (long)teacher.CargaMaximaSemanal * 60 -
                        datedMinutes.GetValueOrDefault((teacher.Id, week)) -
                        recurringMinutes.GetValueOrDefault(teacher.Id);
        return Math.Max(0, available);
    }

    private static long GetDuration(
        Alocacao allocation,
        IReadOnlyDictionary<(string Turno, int Slot), int> durationBySlot) =>
        durationBySlot.GetValueOrDefault((AlocacaoService.Normalize(allocation.Turno), allocation.Slot));

    private static LinearExpr WeightedMinutes(IEnumerable<BoolVar> variables, IEnumerable<int> minutes) =>
        LinearExpr.WeightedSum(
            variables.Cast<LinearExpr>().ToArray(),
            minutes.Select(value => (long)value).ToArray());

    private static void AddNoOverlap(CpModel model, IEnumerable<ResourceInterval> intervals)
    {
        foreach (var group in intervals.GroupBy(interval => (interval.ResourceId, interval.Date)))
        {
            var ordered = group.OrderBy(interval => interval.StartMinute).ToList();
            for (var left = 0; left < ordered.Count; left++)
            {
                for (var right = left + 1;
                     right < ordered.Count && ordered[right].StartMinute < ordered[left].EndMinute;
                     right++)
                {
                    model.Add(ordered[left].Presence + ordered[right].Presence <= 1);
                }
            }
        }
    }

    private static CpSolver CreateSolver(double timeLimitSeconds)
    {
        var solver = new CpSolver
        {
            StringParameters =
                $"max_time_in_seconds:{timeLimitSeconds}\nnum_search_workers:1\nrandom_seed:1"
        };
        return solver;
    }

    private readonly record struct LoadKey(Guid TurmaId, Guid UcId);

    private sealed record LessonCandidate(
        Turma Turma,
        Uc Uc,
        DateOnly Date,
        DateOnly Week,
        HorarioSlot Slot,
        int DurationMinutes,
        int StartMinute,
        int EndMinute);

    private sealed class LessonDecision
    {
        public LessonDecision(LessonCandidate candidate, BoolVar scheduled)
        {
            Candidate = candidate;
            Scheduled = scheduled;
        }

        public LessonCandidate Candidate { get; }
        public BoolVar Scheduled { get; }
        public List<TeacherChoice> Teachers { get; } = new();
        public List<RoomChoice> Rooms { get; } = new();
    }

    private sealed record TeacherChoice(
        Guid TeacherId,
        DateOnly Week,
        int DurationMinutes,
        int StartMinute,
        int EndMinute,
        BoolVar Variable);

    private sealed record RoomChoice(
        Guid RoomId,
        int StartMinute,
        int EndMinute,
        BoolVar Variable);

    private sealed record ResourceInterval(
        Guid ResourceId,
        DateOnly Date,
        int StartMinute,
        int EndMinute,
        BoolVar Presence);
}
