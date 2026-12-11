using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;
using SistemaEnsalamento.Services;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api")]
public sealed class MuralController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    private readonly IAlocacaoService _alocacaoService;
    private readonly IAutoAlocacaoService _autoAlocacaoService;
    private readonly IAvisosRealtimeService _avisos;

    public MuralController(
        SistemaEnsalamentoDbContext context,
        IAlocacaoService alocacaoService,
        IAutoAlocacaoService autoAlocacaoService,
        IAvisosRealtimeService avisos)
    {
        _context = context;
        _alocacaoService = alocacaoService;
        _autoAlocacaoService = autoAlocacaoService;
        _avisos = avisos;
    }

    [HttpGet("cadastros/resumo")]
    public async Task<IActionResult> GetResumo(CancellationToken cancellationToken)
    {
        var cursos = await _context.Cursos.AsNoTracking()
            .OrderBy(c => c.Nome)
            .Select(c => new { c.Id, c.Nome })
            .ToListAsync(cancellationToken);

        var ucs = await _context.Ucs.AsNoTracking()
            .Include(u => u.Curso)
            .OrderBy(u => u.Nome)
            .Select(u => new
            {
                u.Id,
                u.CursoId,
                u.Nome,
                cargaHorariaSlots = u.CargaHoraria,
                u.TipoAmbienteRequerido,
                curso = new { u.Curso.Id, u.Curso.Nome }
            })
            .ToListAsync(cancellationToken);

        var turmas = await _context.Turmas.AsNoTracking()
            .Include(t => t.Curso)
            .OrderBy(t => t.Codigo)
            .Select(t => new
            {
                t.Id,
                t.CursoId,
                t.Codigo,
                t.Turno,
                t.QtdAlunos,
                t.Inicio,
                t.Fim,
                curso = new { t.Curso.Id, t.Curso.Nome }
            })
            .ToListAsync(cancellationToken);

        var docentes = await _context.Docentes.AsNoTracking()
            .OrderBy(d => d.Nome)
            .Select(d => new { d.Id, d.Nome, d.CargaMaximaSemanal })
            .ToListAsync(cancellationToken);

        var ambientes = await _context.Ambientes.AsNoTracking()
            .OrderBy(a => a.Nome)
            .Select(a => new { a.Id, a.Nome, a.Tipo, a.Capacidade })
            .ToListAsync(cancellationToken);

        var now = DateTime.Now;
        var bloqueios = await _context.Bloqueios.AsNoTracking()
            .Include(b => b.Ambiente)
            .Where(b => b.Inicio <= now && b.Fim >= now)
            .OrderBy(b => b.Inicio)
            .Select(b => new
            {
                b.Id,
                b.AmbienteId,
                b.Inicio,
                b.Fim,
                b.Motivo,
                ambiente = new { b.Ambiente.Id, b.Ambiente.Nome }
            })
            .ToListAsync(cancellationToken);

        var horariosSlots = await _context.HorariosSlots.AsNoTracking()
            .OrderBy(s => s.Turno)
            .ThenBy(s => s.Slot)
            .Select(s => new { s.Turno, s.Slot, s.Inicio, s.Fim })
            .ToListAsync(cancellationToken);

        return Ok(new
        {
            cursos,
            unidadesCurriculares = ucs,
            turmas,
            docentes,
            ambientes,
            bloqueios,
            horariosSlots
        });
    }

    [HttpGet("ensalamento/grade")]
    public async Task<IActionResult> GetGrade(CancellationToken cancellationToken)
    {
        var allocations = await _context.Alocacoes.AsNoTracking()
            .Include(a => a.Turma)
            .Include(a => a.Uc)
            .Include(a => a.Docente)
            .Include(a => a.Ambiente)
            .OrderBy(a => a.DataAula)
            .ThenBy(a => a.Turno)
            .ThenBy(a => a.Slot)
            .ToListAsync(cancellationToken);

        var slots = await _context.HorariosSlots.AsNoTracking()
            .ToListAsync(cancellationToken);
        var slotMap = slots
            .GroupBy(s => (Normalize(s.Turno), s.Slot))
            .ToDictionary(g => g.Key, g => g.First());

        return Ok(allocations.Select(a =>
        {
            slotMap.TryGetValue((Normalize(a.Turno), a.Slot), out var slot);
            var day = a.DataAula.HasValue
                ? (int)a.DataAula.Value.DayOfWeek
                : DayNumber(a.DiaSemana);

            return new
            {
                a.Id,
                a.TurmaId,
                unidadeCurricularId = a.UcId,
                a.DocenteId,
                a.AmbienteId,
                turmaCodigo = a.Turma.Codigo,
                ucNome = a.Uc.Nome,
                docenteNome = a.Docente.Nome,
                ambienteNome = a.Ambiente.Nome,
                turno = ShiftNumber(a.Turno),
                turnoTexto = a.Turno,
                diaSemana = day,
                a.Slot,
                a.DataAula,
                horarioLabel = slot is null
                    ? $"Slot {a.Slot}"
                    : $"{slot.Inicio.ToString("HH:mm", CultureInfo.InvariantCulture)} - " +
                      $"{slot.Fim.ToString("HH:mm", CultureInfo.InvariantCulture)} ({a.Turno})"
            };
        }));
    }

    [HttpGet("ensalamento/substitutos")]
    public async Task<IActionResult> GetSubstitutos(
        [FromQuery] Guid alocacaoId,
        CancellationToken cancellationToken)
    {
        if (alocacaoId == Guid.Empty)
            return BadRequest("Informe uma alocação válida.");

        var allocation = await _context.Alocacoes.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == alocacaoId, cancellationToken);
        if (allocation is null) return NotFound("Aula não encontrada.");

        var turma = await _context.Turmas.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == allocation.TurmaId, cancellationToken);
        if (turma is null) return NotFound("Turma não encontrada.");

        var validationDate = FindValidationDate(allocation, turma);
        if (!validationDate.HasValue)
            return BadRequest("Não há uma data letiva futura para validar a substituição.");

        var candidates = await _context.Docentes.AsNoTracking()
            .Where(d => d.Id != allocation.DocenteId &&
                        _context.Habilitacoes.Any(h =>
                            h.DocenteId == d.Id && h.UcId == allocation.UcId))
            .OrderBy(d => d.Nome)
            .ToListAsync(cancellationToken);

        var eligible = new List<object>();
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var proposed = new Alocacao
            {
                Id = allocation.Id,
                TurmaId = allocation.TurmaId,
                UcId = allocation.UcId,
                DocenteId = candidate.Id,
                AmbienteId = allocation.AmbienteId,
                DiaSemana = allocation.DiaSemana,
                Turno = allocation.Turno,
                Slot = allocation.Slot,
                DataAula = validationDate
            };

            var errors = await _alocacaoService.ValidateAsync(proposed, allocation.Id);
            if (errors.Count == 0)
                eligible.Add(new { docenteId = candidate.Id, docenteNome = candidate.Nome });
        }

        return Ok(eligible);
    }

    [HttpPost("ensalamento/resolver")]
    public async Task<IActionResult> Resolver(
        [FromBody] ResolverGradeRequest request,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        if (request.TurmaId.HasValue)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);
            var result = await _alocacaoService.GenerateForTurmaAsync(request.TurmaId.Value);
            if (result is null) return NotFound("Turma não encontrada.");

            if (result.Alocacoes.Count > 0)
            {
                _context.Alocacoes.AddRange(result.Alocacoes);
                var aviso = _avisos.Create(
                    "GradeGerada",
                    $"A geração da grade criou {result.Alocacoes.Count} aula(s).");
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                await _avisos.PublishAlocacoesAsync(result.Alocacoes, aviso);
            }
            else
            {
                await transaction.CommitAsync(cancellationToken);
            }

            stopwatch.Stop();
            return Ok(new
            {
                mensagem = $"Grade da turma processada. {result.Alocacoes.Count} aula(s) criada(s).",
                tempoMs = stopwatch.ElapsedMilliseconds,
                alocacoesCriadas = result.Alocacoes.Count,
                pendencias = result.Pendencias
            });
        }

        await using (var transaction = await _context.Database.BeginTransactionAsync(
                         IsolationLevel.Serializable,
                         cancellationToken))
        {
            var result = await _autoAlocacaoService.SolveAsync(cancellationToken);
            if (!result.HasSolution)
            {
                await transaction.RollbackAsync(cancellationToken);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
                {
                    Status = StatusCodes.Status503ServiceUnavailable,
                    Title = "A auto-alocação não encontrou uma solução viável.",
                    Detail = "Nenhuma aula foi salva. Revise as disponibilidades e os horários."
                });
            }

            if (result.Alocacoes.Count > 0)
            {
                _context.Alocacoes.AddRange(result.Alocacoes);
                var aviso = _avisos.Create(
                    "AutoAlocacaoConcluida",
                    $"A auto-alocação criou {result.Alocacoes.Count} aula(s).");
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                await _avisos.PublishAlocacoesAsync(result.Alocacoes, aviso);
            }
            else
            {
                await transaction.CommitAsync(cancellationToken);
            }

            stopwatch.Stop();
            return Ok(new
            {
                mensagem = $"Auto-alocação concluída: {result.Alocacoes.Count} aula(s) criada(s).",
                tempoMs = stopwatch.ElapsedMilliseconds,
                alocacoesCriadas = result.Alocacoes.Count,
                solverStatus = result.SolverStatus,
                pendencias = result.Pendencias.Select(p => new
                {
                    p.TurmaId,
                    p.TurmaCodigo,
                    p.UcId,
                    p.UcNome,
                    p.MinutosPendentes
                })
            });
        }
    }

    private static DateOnly? FindValidationDate(Alocacao allocation, Turma turma)
    {
        if (allocation.DataAula.HasValue) return allocation.DataAula;
        var day = DayNumber(allocation.DiaSemana);
        if (day < 0) return null;

        var start = DateOnly.FromDateTime(DateTime.Today);
        if (start < turma.Inicio) start = turma.Inicio;
        for (var offset = 0; offset < 7; offset++)
        {
            var candidate = start.AddDays(offset);
            if (candidate > turma.Fim) return null;
            if ((int)candidate.DayOfWeek == day) return candidate;
        }

        return null;
    }

    private static int ShiftNumber(string turno) => Normalize(turno) switch
    {
        "manha" or "1" => 1,
        "tarde" or "2" => 2,
        "noite" or "3" => 3,
        _ => 0
    };

    private static int DayNumber(string day) => Normalize(day) switch
    {
        "domingo" or "0" => 0,
        "segunda" or "segunda-feira" or "1" => 1,
        "terca" or "terca-feira" or "2" => 2,
        "quarta" or "quarta-feira" or "3" => 3,
        "quinta" or "quinta-feira" or "4" => 4,
        "sexta" or "sexta-feira" or "5" => 5,
        "sabado" or "6" => 6,
        _ => -1
    };

    private static string Normalize(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }
}

public sealed class ResolverGradeRequest
{
    public Guid? TurmaId { get; set; }
}
