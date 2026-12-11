namespace SistemaEnsalamento.Models;

public class Notificacao
{
    public Guid Id { get; set; }
    public Guid AvisoId { get; set; }
    public string Canal { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    public Aviso Aviso { get; set; } = null!;
}
