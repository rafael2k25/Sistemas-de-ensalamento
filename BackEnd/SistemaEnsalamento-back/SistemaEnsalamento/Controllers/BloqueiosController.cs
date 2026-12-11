using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/bloqueios")]
public class BloqueiosController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    public BloqueiosController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Bloqueio>>> GetBloqueios() =>
        await _context.Bloqueios.AsNoTracking().ToListAsync();

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Bloqueio>> GetBloqueio(Guid id)
    {
        var bloqueio = await _context.Bloqueios.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
        return bloqueio is null ? NotFound() : bloqueio;
    }

    [HttpPost]
    public async Task<ActionResult<Bloqueio>> PostBloqueio(Bloqueio bloqueio)
    {
        if (bloqueio.Fim <= bloqueio.Inicio) return BadRequest("Fim deve ser posterior a Inicio.");
        bloqueio.Id = Guid.NewGuid();
        _context.Bloqueios.Add(bloqueio);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetBloqueio), new { id = bloqueio.Id }, bloqueio);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> PutBloqueio(Guid id, Bloqueio bloqueio)
    {
        if (id != bloqueio.Id) return BadRequest();
        if (bloqueio.Fim <= bloqueio.Inicio) return BadRequest("Fim deve ser posterior a Inicio.");
        _context.Entry(bloqueio).State = EntityState.Modified;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteBloqueio(Guid id)
    {
        var bloqueio = await _context.Bloqueios.FindAsync(id);
        if (bloqueio is null) return NotFound();
        _context.Bloqueios.Remove(bloqueio);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
