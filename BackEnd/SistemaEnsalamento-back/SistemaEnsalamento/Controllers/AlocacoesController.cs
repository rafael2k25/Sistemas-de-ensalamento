using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Contracts;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;
using SistemaEnsalamento.Services;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/alocacoes")]
public class AlocacoesController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    private readonly IAlocacaoService _alocacaoService;
    private readonly IAutoAlocacaoService _autoAlocacaoService;
    private readonly IAvisosRealtimeService _avisos;

    public AlocacoesController(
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

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Alocacao>>> GetAlocacoes(
        [FromQuery] DateOnly? inicio,
        [FromQuery] DateOnly? fim,
        [FromQuery] Guid? turmaId,
        [FromQuery] Guid? docenteId,
        [FromQuery] Guid? ambienteId)
    {
        var query = AllocationQuery();
        if (inicio.HasValue) query = query.Where(a => a.DataAula >= inicio.Value);
        if (fim.HasValue) query = query.Where(a => a.DataAula <= fim.Value);
        if (turmaId.HasValue) query = query.Where(a => a.TurmaId == turmaId.Value);
        if (docenteId.HasValue) query = query.Where(a => a.DocenteId == docenteId.Value);
        if (ambienteId.HasValue) query = query.Where(a => a.AmbienteId == ambienteId.Value);

        return await query.OrderBy(a => a.DataAula).ThenBy(a => a.Turno).ThenBy(a => a.Slot).ToListAsync();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Alocacao>> GetAlocacao(Guid id)
    {
        var alocacao = await AllocationQuery().FirstOrDefaultAsync(a => a.Id == id);
        return alocacao is null ? NotFound() : alocacao;
    }

    [HttpPost]
    public async Task<ActionResult<Alocacao>> PostAlocacao(Alocacao alocacao)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        alocacao.Id = Guid.NewGuid();
        var errors = await _alocacaoService.ValidateAsync(alocacao);
        if (errors.Count > 0) return BadRequest(errors);

        _context.Alocacoes.Add(alocacao);
        var aviso = _avisos.Create("AlocacaoCriada", "Uma aula foi adicionada à grade.", alocacao.Id);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        await _avisos.PublishAlocacaoAsync(alocacao);
        await _avisos.PublishAvisoAsync(aviso);
        return CreatedAtAction(nameof(GetAlocacao), new { id = alocacao.Id }, alocacao);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> PutAlocacao(Guid id, Alocacao alocacao)
    {
        if (id != alocacao.Id) return BadRequest();
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await _context.Alocacoes.AnyAsync(a => a.Id == id)) return NotFound();

        var errors = await _alocacaoService.ValidateAsync(alocacao, id);
        if (errors.Count > 0) return BadRequest(errors);

        _context.Entry(alocacao).State = EntityState.Modified;
        var aviso = _avisos.Create("AlocacaoAlterada", "Uma aula da grade foi alterada.", alocacao.Id);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        await _avisos.PublishAlocacaoAsync(alocacao);
        await _avisos.PublishAvisoAsync(aviso);
        return NoContent();
    }

    [HttpPost("{id:guid}/reagendar")]
    public async Task<IActionResult> Reagendar(Guid id, [FromBody] ReagendamentoRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var alocacao = await _context.Alocacoes.FindAsync(id);
        if (alocacao is null) return NotFound();

        alocacao.DataAula = request.DataAula;
        alocacao.Slot = request.Slot;
        if (request.AmbienteId.HasValue) alocacao.AmbienteId = request.AmbienteId.Value;

        var errors = await _alocacaoService.ValidateAsync(alocacao, id);
        if (errors.Count > 0) return BadRequest(errors);

        var aviso = _avisos.Create("AulaReagendada", "Uma aula foi reagendada.", alocacao.Id);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        await _avisos.PublishAlocacaoAsync(alocacao);
        await _avisos.PublishAvisoAsync(aviso);
        return Ok(alocacao);
    }

    [HttpPost("{id:guid}/substituir-docente")]
    public async Task<IActionResult> SubstituirDocente(
        Guid id,
        [FromBody] SubstituicaoDocenteRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var alocacao = await _context.Alocacoes.FindAsync(id);
        if (alocacao is null) return NotFound();

        var dataValidacao = alocacao.DataAula ??
            await FindValidationDateAsync(alocacao);
        if (!dataValidacao.HasValue)
            return BadRequest("Não há uma data letiva futura para validar a substituição.");

        var proposta = new Alocacao
        {
            Id = alocacao.Id,
            TurmaId = alocacao.TurmaId,
            UcId = alocacao.UcId,
            DocenteId = request.DocenteId,
            AmbienteId = alocacao.AmbienteId,
            DiaSemana = alocacao.DiaSemana,
            Turno = alocacao.Turno,
            Slot = alocacao.Slot,
            DataAula = dataValidacao
        };
        var errors = await _alocacaoService.ValidateAsync(proposta, id);
        if (errors.Count > 0) return BadRequest(errors);

        alocacao.DocenteId = request.DocenteId;
        var aviso = _avisos.Create("DocenteSubstituido", "O docente de uma aula foi substituído.", alocacao.Id);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        await _avisos.PublishAlocacaoAsync(alocacao);
        await _avisos.PublishAvisoAsync(aviso);
        return Ok(alocacao);
    }

    private async Task<DateOnly?> FindValidationDateAsync(Alocacao alocacao)
    {
        var turma = await _context.Turmas.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == alocacao.TurmaId);
        if (turma is null) return null;

        var targetDay = AlocacaoService.Normalize(alocacao.DiaSemana) switch
        {
            "domingo" => DayOfWeek.Sunday,
            "segunda" or "segunda-feira" => DayOfWeek.Monday,
            "terca" or "terca-feira" => DayOfWeek.Tuesday,
            "quarta" or "quarta-feira" => DayOfWeek.Wednesday,
            "quinta" or "quinta-feira" => DayOfWeek.Thursday,
            "sexta" or "sexta-feira" => DayOfWeek.Friday,
            "sabado" => DayOfWeek.Saturday,
            _ => (DayOfWeek?)null
        };
        if (!targetDay.HasValue) return null;

        var start = DateOnly.FromDateTime(DateTime.Today);
        if (start < turma.Inicio) start = turma.Inicio;
        for (var offset = 0; offset < 7; offset++)
        {
            var candidate = start.AddDays(offset);
            if (candidate > turma.Fim) return null;
            if (candidate.DayOfWeek == targetDay.Value) return candidate;
        }

        return null;
    }

    [HttpPost("gerar")]
    public async Task<IActionResult> GerarGrade([FromBody] GerarGradeRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _alocacaoService.GenerateForTurmaAsync(request.TurmaId);
        if (result is null) return NotFound("Turma não encontrada.");

        if (result.Alocacoes.Count > 0)
        {
            _context.Alocacoes.AddRange(result.Alocacoes);
            var aviso = _avisos.Create(
                "GradeGerada",
                $"A geração da grade criou {result.Alocacoes.Count} aula(s).");
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            await _avisos.PublishAlocacoesAsync(result.Alocacoes, aviso);
        }

        return Ok(new
        {
            Criadas = result.Alocacoes.Count,
            Alocacoes = result.Alocacoes,
            Pendencias = result.Pendencias
        });
    }

    /// <summary>
    /// Aloca aulas para todas as turmas ativas, preservando as aulas existentes.
    /// </summary>
    [HttpPost("auto-alocar")]
    [ProducesResponseType(typeof(AutoAlocarResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AutoAlocarResponse>> AutoAlocar(CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var result = await _autoAlocacaoService.SolveAsync(cancellationToken);

        if (!result.HasSolution)
        {
            await transaction.RollbackAsync(cancellationToken);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "A auto-alocação não encontrou uma solução viável.",
                Detail = "Nenhuma aula foi salva. Tente novamente ou revise as disponibilidades e os horários."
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

        return Ok(new AutoAlocarResponse(
            result.Alocacoes.Count,
            result.MinutosAlocados,
            result.SolverStatus,
            result.Pendencias
                .Select(p => new AutoAlocarPendenciaResponse(
                    p.TurmaId, p.TurmaCodigo, p.UcId, p.UcNome, p.MinutosPendentes))
                .ToList()));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAlocacao(Guid id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var alocacao = await _context.Alocacoes.FindAsync(id);
        if (alocacao is null) return NotFound();

        var aviso = _avisos.Create("AulaRemovida", "Uma aula foi removida da grade.");
        _context.Alocacoes.Remove(alocacao);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        await _avisos.PublishAlocacaoRemovidaAsync(id, aviso);
        return NoContent();
    }

    private IQueryable<Alocacao> AllocationQuery() =>
        _context.Alocacoes
            .AsNoTracking()
            .Include(a => a.Turma)
            .Include(a => a.Uc)
            .Include(a => a.Docente)
            .Include(a => a.Ambiente);
}

public sealed class ReagendamentoRequest
{
    public DateOnly DataAula { get; set; }
    public int Slot { get; set; }
    public Guid? AmbienteId { get; set; }
}

public sealed class SubstituicaoDocenteRequest
{
    public Guid DocenteId { get; set; }
}

public sealed class GerarGradeRequest
{
    public Guid TurmaId { get; set; }
}
