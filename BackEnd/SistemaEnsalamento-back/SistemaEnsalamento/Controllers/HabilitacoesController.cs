using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/habilitacoes")]
public class HabilitacoesController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    public HabilitacoesController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Habilitacao>>> GetHabilitacoes() =>
        await _context.Habilitacoes.AsNoTracking().ToListAsync();

    [HttpGet("{docenteId:guid}/{ucId:guid}")]
    public async Task<ActionResult<Habilitacao>> GetHabilitacao(Guid docenteId, Guid ucId)
    {
        var habilitacao = await _context.Habilitacoes
            .AsNoTracking()
            .FirstOrDefaultAsync(h => h.DocenteId == docenteId && h.UcId == ucId);

        return habilitacao is null ? NotFound() : habilitacao;
    }

    [HttpPost]
    public async Task<ActionResult<Habilitacao>> PostHabilitacao(Habilitacao habilitacao)
    {
        var exists = await _context.Habilitacoes.AnyAsync(h =>
            h.DocenteId == habilitacao.DocenteId && h.UcId == habilitacao.UcId);

        if (exists) return Conflict("Essa habilitação já existe.");
        _context.Habilitacoes.Add(habilitacao);
        await _context.SaveChangesAsync();
        return CreatedAtAction(
            nameof(GetHabilitacao),
            new { docenteId = habilitacao.DocenteId, ucId = habilitacao.UcId },
            habilitacao);
    }

    [HttpDelete("{docenteId:guid}/{ucId:guid}")]
    public async Task<IActionResult> DeleteHabilitacao(Guid docenteId, Guid ucId)
    {
        var habilitacao = await _context.Habilitacoes.FindAsync(docenteId, ucId);
        if (habilitacao is null) return NotFound();
        _context.Habilitacoes.Remove(habilitacao);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
