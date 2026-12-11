using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SistemaEnsalamento.Data;
using SistemaEnsalamento.Hubs;
using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Services;

public class AvisosRealtimeService : IAvisosRealtimeService
{
    private readonly SistemaEnsalamentoDbContext _context;
    private readonly IHubContext<AvisosHub> _hub;

    public AvisosRealtimeService(
        SistemaEnsalamentoDbContext context,
        IHubContext<AvisosHub> hub)
    {
        _context = context;
        _hub = hub;
    }

    public Aviso Create(string tipo, string mensagem, Guid? alocacaoId = null)
    {
        var aviso = new Aviso
        {
            Id = Guid.NewGuid(),
            AlocacaoId = alocacaoId,
            Tipo = tipo,
            Mensagem = mensagem,
            CriadoEm = DateTime.UtcNow
        };

        _context.Avisos.Add(aviso);
        _context.Notificacoes.Add(new Notificacao
        {
            Id = Guid.NewGuid(),
            AvisoId = aviso.Id,
            Canal = "SignalR",
            Status = "Enfileirada"
        });

        return aviso;
    }

    public async Task PublishAvisoAsync(Aviso aviso)
    {
        await _hub.Clients.All.SendAsync("AvisoRecebido", aviso);
        await _hub.Clients.All.SendAsync("ReceberAtualizacao", new { resumo = aviso.Mensagem });
        await MarkSentAsync(aviso.Id);
    }

    public Task PublishAlocacaoAsync(Alocacao alocacao) =>
        _hub.Clients.All.SendAsync("AlocacaoAtualizada", alocacao);

    public async Task PublishAlocacoesAsync(IReadOnlyCollection<Alocacao> alocacoes, Aviso aviso)
    {
        await _hub.Clients.All.SendAsync("GradeAtualizada", new { alocacoes, aviso });
        await _hub.Clients.All.SendAsync("ReceberAtualizacao", new { resumo = aviso.Mensagem });
        await MarkSentAsync(aviso.Id);
    }

    public async Task PublishAlocacaoRemovidaAsync(Guid alocacaoId, Aviso aviso)
    {
        await _hub.Clients.All.SendAsync("AlocacaoRemovida", new { alocacaoId, aviso });
        await _hub.Clients.All.SendAsync("ReceberAtualizacao", new { resumo = aviso.Mensagem });
        await MarkSentAsync(aviso.Id);
    }

    private async Task MarkSentAsync(Guid avisoId)
    {
        var notifications = await _context.Notificacoes
            .Where(n => n.AvisoId == avisoId && n.Canal == "SignalR")
            .ToListAsync();
        foreach (var notification in notifications)
            notification.Status = "Enviada";
        await _context.SaveChangesAsync();
    }
}
