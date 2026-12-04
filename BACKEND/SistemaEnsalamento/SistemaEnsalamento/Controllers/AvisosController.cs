using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;
using SistemaEnsalamento.Services;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/avisos")]
public class AvisosController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    private readonly IAvisosRealtimeService _avisos;

    public AvisosController(
        SistemaEnsalamentoDbContext context,
        IAvisosRealtimeService avisos)
    {
        _context = context;
        _avisos = avisos;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Aviso>>> GetAvisos() =>
        await _context.Avisos.AsNoTracking()
            .OrderByDescending(a => a.CriadoEm)
            .Take(100)
            .ToListAsync();

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Aviso>> GetAviso(Guid id)
    {
        var aviso = await _context.Avisos.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        return aviso is null ? NotFound() : aviso;
    }

    [HttpPost]
    public async Task<ActionResult<Aviso>> PostAviso(Aviso aviso)
    {
        var created = _avisos.Create(aviso.Tipo, aviso.Mensagem, aviso.AlocacaoId);
        await _context.SaveChangesAsync();
        await _avisos.PublishAvisoAsync(created);
        return CreatedAtAction(nameof(GetAviso), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> PutAviso(Guid id, Aviso aviso)
    {
        if (id != aviso.Id) return BadRequest();
        var current = await _context.Avisos.FindAsync(id);
        if (current is null) return NotFound();

        current.Tipo = aviso.Tipo;
        current.Mensagem = aviso.Mensagem;
        current.AlocacaoId = aviso.AlocacaoId;
        await _context.SaveChangesAsync();
        await _avisos.PublishAvisoAsync(current);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteAviso(Guid id)
    {
        var aviso = await _context.Avisos.FindAsync(id);
        if (aviso is null) return NotFound();
        _context.Avisos.Remove(aviso);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
