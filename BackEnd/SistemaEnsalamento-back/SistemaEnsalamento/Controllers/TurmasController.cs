using System.Data;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/turmas")]
public class TurmasController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    public TurmasController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Turma>>> GetTurmas() =>
        await _context.Turmas.AsNoTracking().ToListAsync();

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Turma>> GetTurma(Guid id)
    {
        var turma = await _context.Turmas.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
        return turma is null ? NotFound() : turma;
    }

    [HttpPost]
    [HttpPost("~/api/cadastros/turmas")]
    public async Task<ActionResult<Turma>> PostTurma(Turma turma)
    {
        if (turma.QtdAlunos <= 0) return BadRequest("QtdAlunos deve ser maior que zero.");
        turma.Turno = turma.Turno?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(turma.Turno) || turma.Turno.Length > 40)
            return BadRequest("Turno é obrigatório e deve ter no máximo 40 caracteres.");
        if (turma.Inicio == default || turma.Fim == default || turma.Fim < turma.Inicio)
            return BadRequest("Informe um período válido para a turma.");
        var curso = await _context.Cursos.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == turma.CursoId);
        if (curso is null)
            return BadRequest("Curso não encontrado.");
        if (!await _context.HorariosSlots.AnyAsync(s => s.Turno == turma.Turno))
            return BadRequest("O turno não possui horários configurados.");

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable)
            : null;
        turma.Codigo = await GenerateCodeAsync(curso.Nome);
        turma.Id = Guid.NewGuid();
        _context.Turmas.Add(turma);
        await _context.SaveChangesAsync();
        if (transaction is not null)
            await transaction.CommitAsync();

        return CreatedAtAction(nameof(GetTurma), new { id = turma.Id }, turma);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> PutTurma(Guid id, Turma turma)
    {
        if (id != turma.Id) return BadRequest();
        if (turma.QtdAlunos <= 0) return BadRequest("QtdAlunos deve ser maior que zero.");
        _context.Entry(turma).State = EntityState.Modified;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteTurma(Guid id)
    {
        var turma = await _context.Turmas.FindAsync(id);
        if (turma is null) return NotFound();
        _context.Turmas.Remove(turma);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    private async Task<string> GenerateCodeAsync(string courseName)
    {
        var prefix = CreateCodePrefix(courseName);
        var datePrefix = $"{prefix}-{DateTime.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}-";
        var existingCodes = await _context.Turmas.AsNoTracking()
            .Where(t => t.Codigo.StartsWith(datePrefix))
            .Select(t => t.Codigo)
            .ToListAsync();
        var sequence = existingCodes
            .Select(code => int.TryParse(
                code.Substring(datePrefix.Length),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var number)
                    ? number
                    : 0)
            .DefaultIfEmpty()
            .Max() + 1;

        return $"{datePrefix}{sequence:D3}";
    }

    private static string CreateCodePrefix(string courseName)
    {
        var characters = courseName.Normalize(NormalizationForm.FormD)
            .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            .Where(char.IsLetterOrDigit)
            .Take(8)
            .Select(char.ToUpperInvariant)
            .ToArray();

        return characters.Length == 0 ? "TURMA" : new string(characters);
    }
}
