using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Services;

public interface IAutoAlocacaoService
{
    Task<AutoAlocacaoSolution> SolveAsync(CancellationToken cancellationToken);
}

public sealed record AutoAlocacaoPendencia(
    Guid TurmaId,
    string TurmaCodigo,
    Guid UcId,
    string UcNome,
    long MinutosPendentes);

public sealed record AutoAlocacaoSolution(
    bool HasSolution,
    string SolverStatus,
    long MinutosAlocados,
    IReadOnlyList<Alocacao> Alocacoes,
    IReadOnlyList<AutoAlocacaoPendencia> Pendencias);
