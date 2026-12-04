using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/horarios-slots")]
public class HorariosSlotsController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;

    public HorariosSlotsController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<HorarioSlot>>> GetSlots([FromQuery] string? turno)
    {
        var query = _context.HorariosSlots.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(turno))
            query = query.Where(s => s.Turno == turno);
        return await query.OrderBy(s => s.Turno).ThenBy(s => s.Inicio).ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<HorarioSlot>> PostSlot(HorarioSlot slot)
    {
        slot.Turno = slot.Turno.Trim();
        if (slot.Turno.Length == 0 || slot.Slot < 0 || slot.Fim <= slot.Inicio)
            return BadRequest("Informe turno, slot e intervalo horário válido.");
        if (await _context.HorariosSlots.AnyAsync(s => s.Turno == slot.Turno && s.Slot == slot.Slot))
            return Conflict("Esse slot já existe para o turno.");
        if (await HasOverlappingSlot(slot, null))
            return Conflict("O horário se sobrepõe a outro slot do turno.");

        _context.HorariosSlots.Add(slot);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetSlots), new { turno = slot.Turno }, slot);
    }

    [HttpPut("{turno}/{slot:int}")]
    public async Task<IActionResult> PutSlot(string turno, int slot, HorarioSlot updated)
    {
        if (!string.Equals(turno, updated.Turno, StringComparison.OrdinalIgnoreCase) || slot != updated.Slot)
            return BadRequest("A chave do slot não pode ser alterada.");

        var current = await _context.HorariosSlots.FindAsync(turno, slot);
        if (current is null) return NotFound();
        if (updated.Fim <= updated.Inicio) return BadRequest("O fim deve ser posterior ao início.");
        if (await _context.Alocacoes.AnyAsync(a => a.Turno == turno && a.Slot == slot))
            return Conflict("Não é possível alterar o horário enquanto houver alocações usando esse slot.");
        if (await HasOverlappingSlot(updated, slot))
            return Conflict("O horário se sobrepõe a outro slot do turno.");

        current.Inicio = updated.Inicio;
        current.Fim = updated.Fim;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{turno}/{slot:int}")]
    public async Task<IActionResult> DeleteSlot(string turno, int slot)
    {
        var current = await _context.HorariosSlots.FindAsync(turno, slot);
        if (current is null) return NotFound();
        if (await _context.Alocacoes.AnyAsync(a => a.Turno == turno && a.Slot == slot))
            return Conflict("Não é possível excluir um slot que possui alocações.");

        _context.HorariosSlots.Remove(current);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    private Task<bool> HasOverlappingSlot(HorarioSlot slot, int? excludedSlot) =>
        _context.HorariosSlots.AnyAsync(other =>
            other.Turno == slot.Turno &&
            (!excludedSlot.HasValue || other.Slot != excludedSlot.Value) &&
            other.Inicio < slot.Fim &&
            other.Fim > slot.Inicio);
}
