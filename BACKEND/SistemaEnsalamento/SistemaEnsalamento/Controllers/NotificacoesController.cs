using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Controllers;

[ApiController]
[Route("api/notificacoes")]
public class NotificacoesController : ControllerBase
{
    private readonly SistemaEnsalamentoDbContext _context;
    public NotificacoesController(SistemaEnsalamentoDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Notificacao>>> GetNotificacoes() =>
        await _context.Notificacoes.AsNoTracking().ToListAsync();

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Notificacao>> GetNotificacao(Guid id)
    {
        var notificacao = await _context.Notificacoes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == id);
        return notificacao is null ? NotFound() : notificacao;
    }

    [HttpPost]
    public async Task<ActionResult<Notificacao>> PostNotificacao(Notificacao notificacao)
    {
        notificacao.Id = Guid.NewGuid();
        _context.Notificacoes.Add(notificacao);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetNotificacao), new { id = notificacao.Id }, notificacao);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> PutNotificacao(Guid id, Notificacao notificacao)
    {
        if (id != notificacao.Id) return BadRequest();
        _context.Entry(notificacao).State = EntityState.Modified;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteNotificacao(Guid id)
    {
        var notificacao = await _context.Notificacoes.FindAsync(id);
        if (notificacao is null) return NotFound();
        _context.Notificacoes.Remove(notificacao);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
