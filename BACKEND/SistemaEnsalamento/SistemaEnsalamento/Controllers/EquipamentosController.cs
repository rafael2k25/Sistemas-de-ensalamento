using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/equipamentos")]
public class EquipamentosController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;

    public EquipamentosController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Equipamento>>> GetEquipamentos() =>
        await _context.Equipamentos.AsNoTracking().OrderBy(e => e.Nome).ToListAsync();

    [HttpPost]
    public async Task<ActionResult<Equipamento>> PostEquipamento(Equipamento equipamento)
    {
        equipamento.Nome = equipamento.Nome.Trim();
        if (equipamento.Nome.Length == 0) return BadRequest("O nome do equipamento é obrigatório.");
        if (await _context.Equipamentos.AnyAsync(e => e.Nome == equipamento.Nome))
            return Conflict("Já existe um equipamento com esse nome.");

        equipamento.Id = Guid.NewGuid();
        _context.Equipamentos.Add(equipamento);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetEquipamentos), null, equipamento);
    }

    [HttpPut("ucs/{ucId:guid}")]
    public async Task<IActionResult> SetUcEquipamentos(Guid ucId, [FromBody] Guid[] equipamentoIds)
    {
        if (!await _context.Ucs.AnyAsync(u => u.Id == ucId)) return NotFound("UC não encontrada.");
        var ids = equipamentoIds.Distinct().ToArray();
        if (await _context.Equipamentos.CountAsync(e => ids.Contains(e.Id)) != ids.Length)
            return BadRequest("Um ou mais equipamentos não existem.");

        var current = await _context.UcEquipamentos.Where(e => e.UcId == ucId).ToListAsync();
        _context.UcEquipamentos.RemoveRange(current);
        _context.UcEquipamentos.AddRange(ids.Select(id => new UcEquipamento
        {
            UcId = ucId,
            EquipamentoId = id
        }));
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("ambientes/{ambienteId:guid}")]
    public async Task<IActionResult> SetAmbienteEquipamentos(Guid ambienteId, [FromBody] Guid[] equipamentoIds)
    {
        if (!await _context.Ambientes.AnyAsync(a => a.Id == ambienteId))
            return NotFound("Ambiente não encontrado.");
        var ids = equipamentoIds.Distinct().ToArray();
        if (await _context.Equipamentos.CountAsync(e => ids.Contains(e.Id)) != ids.Length)
            return BadRequest("Um ou mais equipamentos não existem.");

        var current = await _context.AmbienteEquipamentos
            .Where(e => e.AmbienteId == ambienteId)
            .ToListAsync();
        _context.AmbienteEquipamentos.RemoveRange(current);
        _context.AmbienteEquipamentos.AddRange(ids.Select(id => new AmbienteEquipamento
        {
            AmbienteId = ambienteId,
            EquipamentoId = id
        }));
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteEquipamento(Guid id)
    {
        var equipamento = await _context.Equipamentos.FindAsync(id);
        if (equipamento is null) return NotFound();
        _context.Equipamentos.Remove(equipamento);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
