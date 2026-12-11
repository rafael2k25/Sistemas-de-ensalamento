using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/ucs")]
public class UcsController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    public UcsController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Uc>>> GetUcs() =>
        await _context.Ucs.AsNoTracking()
            .Include(u => u.EquipamentosRequeridos)
                .ThenInclude(e => e.Equipamento)
            .ToListAsync();

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Uc>> GetUc(Guid id)
    {
        var uc = await _context.Ucs.AsNoTracking()
            .Include(u => u.EquipamentosRequeridos)
                .ThenInclude(e => e.Equipamento)
            .FirstOrDefaultAsync(u => u.Id == id);
        return uc is null ? NotFound() : uc;
    }

    [HttpPost]
    [HttpPost("~/api/cadastros/ucs")]
    public async Task<ActionResult<Uc>> PostUc(Uc uc)
    {
        if (uc.CargaHoraria <= 0) return BadRequest("CargaHoraria deve ser maior que zero.");
        uc.Id = Guid.NewGuid();
        _context.Ucs.Add(uc);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetUc), new { id = uc.Id }, uc);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> PutUc(Guid id, Uc uc)
    {
        if (id != uc.Id) return BadRequest();
        if (uc.CargaHoraria <= 0) return BadRequest("CargaHoraria deve ser maior que zero.");
        _context.Entry(uc).State = EntityState.Modified;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteUc(Guid id)
    {
        var uc = await _context.Ucs.FindAsync(id);
        if (uc is null) return NotFound();
        _context.Ucs.Remove(uc);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
