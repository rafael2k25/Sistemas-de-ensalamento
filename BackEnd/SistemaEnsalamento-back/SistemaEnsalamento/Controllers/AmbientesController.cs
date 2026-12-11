using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/ambientes")]
public class AmbientesController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    public AmbientesController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Ambiente>>> GetAmbientes() =>
        await _context.Ambientes.AsNoTracking()
            .Include(a => a.EquipamentosInstalados)
                .ThenInclude(e => e.Equipamento)
            .ToListAsync();

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Ambiente>> GetAmbiente(Guid id)
    {
        var ambiente = await _context.Ambientes.AsNoTracking()
            .Include(a => a.EquipamentosInstalados)
                .ThenInclude(e => e.Equipamento)
            .FirstOrDefaultAsync(a => a.Id == id);
        return ambiente is null ? NotFound() : ambiente;
    }

    [HttpPost]
    [HttpPost("~/api/cadastros/ambientes")]
    public async Task<ActionResult<Ambiente>> PostAmbiente(Ambiente ambiente)
    {
        if (ambiente.Capacidade <= 0) return BadRequest("Capacidade deve ser maior que zero.");
        ambiente.Id = Guid.NewGuid();
        _context.Ambientes.Add(ambiente);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetAmbiente), new { id = ambiente.Id }, ambiente);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> PutAmbiente(Guid id, Ambiente ambiente)
    {
        if (id != ambiente.Id) return BadRequest();
        if (ambiente.Capacidade <= 0) return BadRequest("Capacidade deve ser maior que zero.");
        _context.Entry(ambiente).State = EntityState.Modified;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAmbiente(Guid id)
    {
        var ambiente = await _context.Ambientes.FindAsync(id);
        if (ambiente is null) return NotFound();
        _context.Ambientes.Remove(ambiente);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
