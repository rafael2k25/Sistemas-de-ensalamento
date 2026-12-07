namespace SistemaEnsalamento.Contracts;

/// <summary>Resumo do resultado da auto-alocação global.</summary>
public sealed record AutoAlocarResponse(
    int Criadas,
    long MinutosAlocados,
    string SolverStatus,
    IReadOnlyList<AutoAlocarPendenciaResponse> Pendencias);

/// <summary>Carga que permaneceu sem horário para uma turma e UC.</summary>
public sealed record AutoAlocarPendenciaResponse(
    Guid TurmaId,
    string TurmaCodigo,
    Guid UcId,
    string UcNome,
    long MinutosPendentes);
