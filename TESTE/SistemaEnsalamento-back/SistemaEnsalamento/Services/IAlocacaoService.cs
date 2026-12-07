using SistemaEnsalamento.Models;

namespace SistemaEnsalamento.Services;

public interface IAlocacaoService
{
    Task<IReadOnlyDictionary<string, string>> ValidateAsync(
        Alocacao alocacao,
        Guid? existingId = null,
        IReadOnlyCollection<Alocacao>? planned = null);

    Task<GradeGenerationResult?> GenerateForTurmaAsync(Guid turmaId);
}

public sealed record GradeGenerationResult(
    IReadOnlyList<Alocacao> Alocacoes,
    IReadOnlyList<string> Pendencias);
