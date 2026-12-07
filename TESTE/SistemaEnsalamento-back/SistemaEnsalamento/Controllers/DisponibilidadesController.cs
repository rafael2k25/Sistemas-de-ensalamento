using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/disponibilidades")]
public class DisponibilidadesController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    public DisponibilidadesController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Disponibilidade>>> GetDisponibilidades() =>
        await _context.Disponibilidades.AsNoTracking().ToListAsync();

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Disponibilidade>> GetDisponibilidade(Guid id)
    {
        var disponibilidade = await _context.Disponibilidades.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
        return disponibilidade is null ? NotFound() : disponibilidade;
    }

    [HttpPost]
    public async Task<ActionResult<Disponibilidade>> PostDisponibilidade(Disponibilidade disponibilidade)
    {
        disponibilidade.Id = Guid.NewGuid();
        _context.Disponibilidades.Add(disponibilidade);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetDisponibilidade), new { id = disponibilidade.Id }, disponibilidade);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> PutDisponibilidade(Guid id, Disponibilidade disponibilidade)
    {
        if (id != disponibilidade.Id) return BadRequest();
        _context.Entry(disponibilidade).State = EntityState.Modified;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteDisponibilidade(Guid id)
    {
        var disponibilidade = await _context.Disponibilidades.FindAsync(id);
        if (disponibilidade is null) return NotFound();
        _context.Disponibilidades.Remove(disponibilidade);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
