namespace SistemaEnsalamento.Models;

public class Bloqueio
{
    public Guid Id { get; set; }
    public Guid AmbienteId { get; set; }
    public DateTime Inicio { get; set; }
    public DateTime Fim { get; set; }
    public string Motivo { get; set; } = string.Empty;

    public Ambiente Ambiente { get; set; } = null!;
}
