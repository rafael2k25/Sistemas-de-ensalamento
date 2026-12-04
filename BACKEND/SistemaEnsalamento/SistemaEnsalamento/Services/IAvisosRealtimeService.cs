using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Services;

public interface IAvisosRealtimeService
{
    Aviso Create(string tipo, string mensagem, Guid? alocacaoId = null);
    Task PublishAvisoAsync(Aviso aviso);
    Task PublishAlocacaoAsync(Alocacao alocacao);
    Task PublishAlocacoesAsync(IReadOnlyCollection<Alocacao> alocacoes, Aviso aviso);
    Task PublishAlocacaoRemovidaAsync(Guid alocacaoId, Aviso aviso);
}
