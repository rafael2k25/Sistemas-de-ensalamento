using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/cursos")]
public class CursosController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;

    public CursosController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Curso>>> GetCursos() =>
        await _context.Cursos.AsNoTracking().ToListAsync();

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Curso>> GetCurso(Guid id)
    {
        var curso = await _context.Cursos.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        return curso is null ? NotFound() : curso;
    }

    [HttpPost]
    public async Task<ActionResult<Curso>> PostCurso(Curso curso)
    {
        curso.Id = Guid.NewGuid();
        _context.Cursos.Add(curso);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetCurso), new { id = curso.Id }, curso);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> PutCurso(Guid id, Curso curso)
    {
        if (id != curso.Id) return BadRequest();
        _context.Entry(curso).State = EntityState.Modified;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteCurso(Guid id)
    {
        var curso = await _context.Cursos.FindAsync(id);
        if (curso is null) return NotFound();
        _context.Cursos.Remove(curso);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
