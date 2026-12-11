using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Services;

public class AlocacaoService : IAlocacaoService
{
    private readonly SistemaEnsalamentoDbContext _context;

    public AlocacaoService(SistemaEnsalamentoDbContext context) => _context = context;

    public async Task<IReadOnlyDictionary<string, string>> ValidateAsync(
        Alocacao alocacao,
        Guid? existingId = null,
        IReadOnlyCollection<Alocacao>? planned = null)
    {
        var errors = new Dictionary<string, string>();
        if (alocacao.Slot < 0)
            errors["Slot"] = "O slot deve ser maior ou igual a zero.";
        if (!alocacao.DataAula.HasValue)
            errors["DataAula"] = "A data da aula é obrigatória.";

        var turma = await _context.Turmas.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == alocacao.TurmaId);
        var uc = await _context.Ucs.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == alocacao.UcId);
        var docente = await _context.Docentes.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == alocacao.DocenteId);
        var ambiente = await _context.Ambientes.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == alocacao.AmbienteId);

        if (turma is null) errors["TurmaId"] = "Turma não encontrada.";
        if (uc is null) errors["UcId"] = "UC não encontrada.";
        if (docente is null) errors["DocenteId"] = "Docente não encontrado.";
        if (ambiente is null) errors["AmbienteId"] = "Ambiente não encontrado.";
        if (turma is null || uc is null || docente is null || ambiente is null || !alocacao.DataAula.HasValue)
            return errors;

        var date = alocacao.DataAula.Value;
        var canonicalDay = DayName(date.DayOfWeek);
        alocacao.DiaSemana = canonicalDay;
        alocacao.Turno = turma.Turno;

        if (date < turma.Inicio || date > turma.Fim)
            errors["DataAula"] = "A data da aula está fora do período da turma.";

        var turnoSlots = await _context.HorariosSlots.AsNoTracking()
            .Where(s => s.Slot == alocacao.Slot)
            .ToListAsync();
        var slot = turnoSlots.FirstOrDefault(s => Normalize(s.Turno) == Normalize(alocacao.Turno));
        if (slot is null)
        {
            errors["Slot"] = "O slot não está configurado para este turno.";
            return errors;
        }

        if (turma.CursoId != uc.CursoId)
            errors["UcId"] = "A UC não pertence ao curso da turma.";

        if (!string.Equals(Normalize(ambiente.Tipo), Normalize(uc.TipoAmbienteRequerido), StringComparison.Ordinal))
            errors["AmbienteId"] = "O ambiente não corresponde ao tipo requerido pela UC.";
        if (ambiente.Capacidade < turma.QtdAlunos)
            errors["AmbienteId"] = "A capacidade do ambiente é inferior à quantidade de alunos.";

        var habilitado = await _context.Habilitacoes.AsNoTracking()
            .AnyAsync(h => h.DocenteId == docente.Id && h.UcId == uc.Id);
        if (!habilitado)
            errors["DocenteId"] = "O docente não está habilitado para ministrar esta UC.";

        var disponibilidades = await _context.Disponibilidades.AsNoTracking()
            .Where(d => d.DocenteId == docente.Id)
            .ToListAsync();
        if (!disponibilidades.Any(d =>
                Normalize(d.DiaSemana) == Normalize(canonicalDay) &&
                Normalize(d.Turno) == Normalize(alocacao.Turno)))
            errors["DocenteId"] = "O docente não está disponível nesta data e turno.";

        var requeridos = await _context.UcEquipamentos.AsNoTracking()
            .Where(e => e.UcId == uc.Id)
            .Select(e => e.EquipamentoId)
            .ToListAsync();
        var instalados = await _context.AmbienteEquipamentos.AsNoTracking()
            .Where(e => e.AmbienteId == ambiente.Id)
            .Select(e => e.EquipamentoId)
            .ToListAsync();
        if (requeridos.Except(instalados).Any())
            errors["AmbienteId"] = "O ambiente não possui todos os equipamentos exigidos pela UC.";

        var start = date.ToDateTime(slot.Inicio);
        var end = date.ToDateTime(slot.Fim);
        var roomBlocked = await _context.Bloqueios.AsNoTracking().AnyAsync(b =>
            b.AmbienteId == ambiente.Id &&
            b.Inicio < end &&
            b.Fim > start);
        if (roomBlocked)
            errors["AmbienteId"] = "O ambiente está bloqueado durante este horário.";

        var weekStart = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
        var weekEnd = weekStart.AddDays(6);
        var existing = await _context.Alocacoes.AsNoTracking()
            .Where(a => a.Id != existingId &&
                        a.DataAula.HasValue &&
                        a.DataAula.Value >= weekStart &&
                        a.DataAula.Value <= weekEnd &&
                        (a.DocenteId == docente.Id ||
                         (a.DataAula == date &&
                          (a.TurmaId == turma.Id || a.AmbienteId == ambiente.Id))))
            .ToListAsync();

        var recurring = await _context.Alocacoes.AsNoTracking()
            .Where(a => !a.DataAula.HasValue &&
                        (a.DocenteId == docente.Id || a.TurmaId == turma.Id || a.AmbienteId == ambiente.Id))
            .ToListAsync();

        var reservations = existing
            .Concat(recurring.Where(a => Normalize(a.DiaSemana) == Normalize(canonicalDay)))
            .Concat(planned ?? Array.Empty<Alocacao>())
            .Where(a => a.Id != existingId)
            .DistinctBy(a => a.Id)
            .ToList();
        var reservationSlots = await _context.HorariosSlots.AsNoTracking().ToListAsync();
        var slotMap = reservationSlots.ToDictionary(s => (Normalize(s.Turno), s.Slot));

        foreach (var reservation in reservations.Where(a =>
                     a.DataAula == date ||
                     (!a.DataAula.HasValue && Normalize(a.DiaSemana) == Normalize(canonicalDay))))
        {
            if (!slotMap.TryGetValue((Normalize(reservation.Turno), reservation.Slot), out var reservedSlot))
                continue;

            var overlaps = slot.Inicio < reservedSlot.Fim && slot.Fim > reservedSlot.Inicio;
            if (!overlaps) continue;

            if (reservation.TurmaId == turma.Id)
                errors["TurmaId"] = "A turma já possui aula neste horário.";
            if (reservation.DocenteId == docente.Id)
                errors["DocenteId"] = "O docente já está ocupado neste horário.";
            if (reservation.AmbienteId == ambiente.Id)
                errors["AmbienteId"] = "O ambiente já está ocupado neste horário.";
        }

        var assignedMinutes = reservations
            .Where(a => a.DocenteId == docente.Id &&
                        (!a.DataAula.HasValue ||
                         (a.DataAula >= weekStart && a.DataAula <= weekEnd)))
            .Sum(a => slotMap.TryGetValue((Normalize(a.Turno), a.Slot), out var reservedSlot)
                ? (int)(reservedSlot.Fim.ToTimeSpan() - reservedSlot.Inicio.ToTimeSpan()).TotalMinutes
                : 0);
        var candidateMinutes = (int)(slot.Fim.ToTimeSpan() - slot.Inicio.ToTimeSpan()).TotalMinutes;
        if (assignedMinutes + candidateMinutes > docente.CargaMaximaSemanal * 60)
            errors["DocenteId"] = "A carga horária semanal máxima do docente seria excedida.";

        return errors;
    }

    public async Task<GradeGenerationResult?> GenerateForTurmaAsync(Guid turmaId)
    {
        var turma = await _context.Turmas.AsNoTracking().FirstOrDefaultAsync(t => t.Id == turmaId);
        if (turma is null) return null;

        var ucs = await _context.Ucs.AsNoTracking()
            .Where(u => u.CursoId == turma.CursoId)
            .OrderBy(u => u.Nome)
            .ToListAsync();
        var docentes = await _context.Docentes.AsNoTracking().ToListAsync();
        var ambientes = await _context.Ambientes.AsNoTracking().ToListAsync();
        var habilitacoes = await _context.Habilitacoes.AsNoTracking().ToListAsync();
        var disponibilidades = await _context.Disponibilidades.AsNoTracking().ToListAsync();
        var ambienteEquipamentos = await _context.AmbienteEquipamentos.AsNoTracking().ToListAsync();
        var ucEquipamentos = await _context.UcEquipamentos.AsNoTracking().ToListAsync();
        var allSlots = await _context.HorariosSlots.AsNoTracking().ToListAsync();
        var slots = allSlots
            .Where(s => Normalize(s.Turno) == Normalize(turma.Turno))
            .OrderBy(s => s.Slot)
            .ToList();

        var datesByWeek = EnumerateTeachingDates(turma.Inicio, turma.Fim)
            .GroupBy(d => WeekStart(d))
            .OrderBy(g => g.Key)
            .Select(g => g.ToList())
            .ToList();

        if (datesByWeek.Count == 0 || slots.Count == 0)
            return new GradeGenerationResult(Array.Empty<Alocacao>(),
                new[] { "Período da turma ou configuração de slots inválida." });

        var totalPeriodMinutes = ucs.ToDictionary(
            uc => uc.Id,
            uc => checked((long)uc.CargaHoraria * 60));
        var allocatedMinutes = ucs.ToDictionary(uc => uc.Id, _ => 0L);
        var reservations = await _context.Alocacoes.AsNoTracking()
            .Where(a => (a.DataAula.HasValue &&
                         a.DataAula.Value >= turma.Inicio &&
                         a.DataAula.Value <= turma.Fim) ||
                        !a.DataAula.HasValue)
            .ToListAsync();
        var allReservations = new List<Alocacao>(reservations);
        var allBlocks = await _context.Bloqueios.AsNoTracking().ToListAsync();
        var generated = new List<Alocacao>();
        var pending = new List<string>();
        var slotMap = allSlots.ToDictionary(s => (Normalize(s.Turno), s.Slot));
        var reservationsByDate = allReservations
            .Where(a => a.DataAula.HasValue)
            .GroupBy(a => a.DataAula!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());
        var recurringByDay = allReservations
            .Where(a => !a.DataAula.HasValue)
            .GroupBy(a => Normalize(a.DiaSemana))
            .ToDictionary(g => g.Key, g => g.ToList());
        var teacherWeeklyMinutes = new Dictionary<(Guid DocenteId, DateOnly Week), int>();
        var recurringTeacherMinutes = new Dictionary<Guid, int>();
        var roomUsage = new Dictionary<Guid, int>();

        foreach (var reservation in allReservations)
        {
            if (!slotMap.TryGetValue((Normalize(reservation.Turno), reservation.Slot), out var reservationSlot))
                continue;
            var durationMinutes = (int)(reservationSlot.Fim.ToTimeSpan() - reservationSlot.Inicio.ToTimeSpan()).TotalMinutes;

            if (reservation.DataAula.HasValue)
            {
                var key = (reservation.DocenteId, WeekStart(reservation.DataAula.Value));
                teacherWeeklyMinutes[key] = teacherWeeklyMinutes.GetValueOrDefault(key) + durationMinutes;
                roomUsage[reservation.AmbienteId] = roomUsage.GetValueOrDefault(reservation.AmbienteId) + 1;
            }
            else
            {
                recurringTeacherMinutes[reservation.DocenteId] =
                    recurringTeacherMinutes.GetValueOrDefault(reservation.DocenteId) + durationMinutes;
                roomUsage[reservation.AmbienteId] = roomUsage.GetValueOrDefault(reservation.AmbienteId) + 1;
            }
        }

        foreach (var uc in ucs)
        {
            var requiredEquipmentIds = ucEquipamentos
                .Where(e => e.UcId == uc.Id)
                .Select(e => e.EquipamentoId)
                .ToHashSet();
            var eligibleTeachers = docentes
                .Where(d => habilitacoes.Any(h => h.UcId == uc.Id && h.DocenteId == d.Id))
                .ToList();
            var eligibleRooms = ambientes
                .Where(a => Normalize(a.Tipo) == Normalize(uc.TipoAmbienteRequerido) &&
                            a.Capacidade >= turma.QtdAlunos &&
                            requiredEquipmentIds.IsSubsetOf(ambienteEquipamentos
                                .Where(e => e.AmbienteId == a.Id)
                                .Select(e => e.EquipamentoId)))
                .ToList();
            var existingDatedMinutes = allReservations
                .Where(a => a.TurmaId == turma.Id &&
                            a.UcId == uc.Id &&
                            a.DataAula.HasValue &&
                            a.DataAula.Value >= turma.Inicio &&
                            a.DataAula.Value <= turma.Fim)
                .Sum(a => slotMap.TryGetValue((Normalize(a.Turno), a.Slot), out var existingSlot)
                    ? (long)(existingSlot.Fim.ToTimeSpan() - existingSlot.Inicio.ToTimeSpan()).TotalMinutes
                    : 0L);
            var existingRecurringMinutes = allReservations
                .Where(a => a.TurmaId == turma.Id && a.UcId == uc.Id && !a.DataAula.HasValue)
                .Sum(a => slotMap.TryGetValue((Normalize(a.Turno), a.Slot), out var existingSlot)
                    ? (long)(existingSlot.Fim.ToTimeSpan() - existingSlot.Inicio.ToTimeSpan()).TotalMinutes * datesByWeek.Count
                    : 0L);
            var recurringMinutesPerWeek = datesByWeek.Count == 0
                ? 0
                : existingRecurringMinutes / datesByWeek.Count;
            allocatedMinutes[uc.Id] = existingDatedMinutes + existingRecurringMinutes;
            var remainingMinutes = Math.Max(0, totalPeriodMinutes[uc.Id] - allocatedMinutes[uc.Id]);

            for (var weekIndex = 0; weekIndex < datesByWeek.Count && remainingMinutes > 0; weekIndex++)
            {
                var weekEnd = datesByWeek[weekIndex][^1];
                var targetCumulative = (long)Math.Ceiling(
                    totalPeriodMinutes[uc.Id] * (weekIndex + 1d) / datesByWeek.Count);
                var weekCumulativeMinutes = allReservations
                    .Where(a => a.TurmaId == turma.Id &&
                                a.UcId == uc.Id &&
                                a.DataAula.HasValue &&
                                a.DataAula.Value >= turma.Inicio &&
                                a.DataAula.Value <= weekEnd)
                    .Sum(a => slotMap.TryGetValue((Normalize(a.Turno), a.Slot), out var existingSlot)
                        ? (long)(existingSlot.Fim.ToTimeSpan() - existingSlot.Inicio.ToTimeSpan()).TotalMinutes
                        : 0L)
                    + recurringMinutesPerWeek * (weekIndex + 1);

                if (weekCumulativeMinutes >= targetCumulative)
                    continue;

                foreach (var date in datesByWeek[weekIndex])
                {
                    if (remainingMinutes <= 0) break;
                    if (weekCumulativeMinutes >= targetCumulative) break;

                    var teachersAvailableOnDay = eligibleTeachers
                        .Where(d => disponibilidades.Any(a =>
                            a.DocenteId == d.Id &&
                            Normalize(a.DiaSemana) == Normalize(DayName(date.DayOfWeek)) &&
                            Normalize(a.Turno) == Normalize(turma.Turno)))
                        .ToList();

                    foreach (var slot in slots)
                    {
                        if (remainingMinutes <= 0 || weekCumulativeMinutes >= targetCumulative)
                            break;

                        var durationMinutes = (int)(slot.Fim.ToTimeSpan() - slot.Inicio.ToTimeSpan()).TotalMinutes;
                        if (durationMinutes <= 0 || durationMinutes > remainingMinutes)
                            continue;

                        var beforeDistance = Math.Abs(targetCumulative - weekCumulativeMinutes);
                        var afterDistance = Math.Abs(targetCumulative - (weekCumulativeMinutes + durationMinutes));
                        if (afterDistance >= beforeDistance)
                            continue;

                        var teacherCandidates = teachersAvailableOnDay
                            .OrderBy(d =>
                                recurringTeacherMinutes.GetValueOrDefault(d.Id) +
                                teacherWeeklyMinutes.GetValueOrDefault((d.Id, WeekStart(date))))
                            .ToList();
                        var roomCandidates = eligibleRooms
                            .OrderByDescending(r => roomUsage.GetValueOrDefault(r.Id))
                            .ToList();

                        var added = false;
                        foreach (var teacher in teacherCandidates)
                        {
                            foreach (var room in roomCandidates)
                            {
                                var candidate = new Alocacao
                                {
                                    Id = Guid.NewGuid(),
                                    TurmaId = turma.Id,
                                    UcId = uc.Id,
                                    DocenteId = teacher.Id,
                                    AmbienteId = room.Id,
                                    DiaSemana = DayName(date.DayOfWeek),
                                    Turno = turma.Turno,
                                    Slot = slot.Slot,
                                    DataAula = date
                                };

                                var dateReservations = reservationsByDate.GetValueOrDefault(date) ?? new List<Alocacao>();
                                var recurringReservations = recurringByDay.GetValueOrDefault(Normalize(candidate.DiaSemana))
                                    ?? new List<Alocacao>();
                                if (HasInMemoryConflict(candidate, slot, turma, teacher, room,
                                        dateReservations.Concat(recurringReservations), slotMap, allBlocks))
                                    continue;

                                var usedMinutes = recurringTeacherMinutes.GetValueOrDefault(teacher.Id) +
                                                  teacherWeeklyMinutes.GetValueOrDefault((teacher.Id, WeekStart(date)));
                                if (usedMinutes + durationMinutes > teacher.CargaMaximaSemanal * 60)
                                    continue;

                                var block = allBlocks.Any(b =>
                                    b.AmbienteId == room.Id &&
                                    b.Inicio < date.ToDateTime(slot.Fim) &&
                                    b.Fim > date.ToDateTime(slot.Inicio));
                                if (block) continue;

                                allReservations.Add(candidate);
                                if (!reservationsByDate.TryGetValue(date, out var dateList))
                                {
                                    dateList = new List<Alocacao>();
                                    reservationsByDate[date] = dateList;
                                }
                                dateList.Add(candidate);
                                var teacherWeekKey = (teacher.Id, WeekStart(date));
                                teacherWeeklyMinutes[teacherWeekKey] =
                                    teacherWeeklyMinutes.GetValueOrDefault(teacherWeekKey) + durationMinutes;
                                roomUsage[room.Id] = roomUsage.GetValueOrDefault(room.Id) + 1;
                                generated.Add(candidate);
                                allocatedMinutes[uc.Id] += durationMinutes;
                                weekCumulativeMinutes += durationMinutes;
                                remainingMinutes -= durationMinutes;
                                added = true;
                                break;
                            }
                            if (added) break;
                        }
                    }
                }
            }

            if (remainingMinutes > 0)
                pending.Add($"{uc.Nome}: carga não alocada de {remainingMinutes / 60d:0.##} hora(s).");
        }

        return new GradeGenerationResult(generated, pending);
    }

    private static bool HasInMemoryConflict(
        Alocacao candidate,
        HorarioSlot slot,
        Turma turma,
        Docente docente,
        Ambiente ambiente,
        IEnumerable<Alocacao> reservations,
        IReadOnlyDictionary<(string Turno, int Slot), HorarioSlot> slotMap,
        IEnumerable<Bloqueio> trackedBlocks)
    {
        foreach (var reservation in reservations)
        {
            var sameOccurrence = reservation.DataAula == candidate.DataAula;
            var sameRecurringSlot = !reservation.DataAula.HasValue &&
                                    Normalize(reservation.DiaSemana) == Normalize(candidate.DiaSemana);
            if (!sameOccurrence && !sameRecurringSlot) continue;
            if (!slotMap.TryGetValue((Normalize(reservation.Turno), reservation.Slot), out var other))
                continue;

            var overlaps = slot.Inicio < other.Fim && slot.Fim > other.Inicio;
            if (overlaps &&
                (reservation.TurmaId == turma.Id ||
                 reservation.DocenteId == docente.Id ||
                 reservation.AmbienteId == ambiente.Id))
                return true;
        }

        var start = candidate.DataAula!.Value.ToDateTime(slot.Inicio);
        var end = candidate.DataAula.Value.ToDateTime(slot.Fim);
        return trackedBlocks.Any(b =>
            b.AmbienteId == ambiente.Id && b.Inicio < end && b.Fim > start);
    }

    internal static List<DateOnly> EnumerateTeachingDates(DateOnly start, DateOnly end)
    {
        var dates = new List<DateOnly>();
        for (var date = start; date <= end;)
        {
            if (date.DayOfWeek is >= DayOfWeek.Monday and <= DayOfWeek.Friday)
                dates.Add(date);
            if (date == end) break;
            date = date.AddDays(1);
        }
        return dates;
    }

    internal static DateOnly WeekStart(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    internal static string DayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Segunda",
        DayOfWeek.Tuesday => "Terca",
        DayOfWeek.Wednesday => "Quarta",
        DayOfWeek.Thursday => "Quinta",
        DayOfWeek.Friday => "Sexta",
        DayOfWeek.Saturday => "Sabado",
        DayOfWeek.Sunday => "Domingo",
        _ => throw new ArgumentOutOfRangeException(nameof(day))
    };

    internal static string Normalize(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(character));
        }
        return builder.ToString().Normalize(NormalizationForm.FormC).Trim();
    }
}
