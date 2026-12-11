using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/docentes")]
public class DocentesController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    public DocentesController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Docente>>> GetDocentes() =>
        await _context.Docentes.AsNoTracking().ToListAsync();

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Docente>> GetDocente(Guid id)
    {
        var docente = await _context.Docentes.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
        return docente is null ? NotFound() : docente;
    }

    [HttpPost]
    [HttpPost("~/api/cadastros/docentes")]
    public async Task<ActionResult<Docente>> PostDocente(Docente docente)
    {
        docente.Id = Guid.NewGuid();
        _context.Docentes.Add(docente);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetDocente), new { id = docente.Id }, docente);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> PutDocente(Guid id, Docente docente)
    {
        if (id != docente.Id) return BadRequest();
        _context.Entry(docente).State = EntityState.Modified;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteDocente(Guid id)
    {
        var docente = await _context.Docentes.FindAsync(id);
        if (docente is null) return NotFound();
        _context.Docentes.Remove(docente);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
