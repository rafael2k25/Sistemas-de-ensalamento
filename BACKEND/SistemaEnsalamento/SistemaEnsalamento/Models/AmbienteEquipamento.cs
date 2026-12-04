namespace SistemaEnsalamento.Models;

public class AmbienteEquipamento
{
    public Guid AmbienteId { get; set; }
    public Guid EquipamentoId { get; set; }

    public Ambiente Ambiente { get; set; } = null!;
    public Equipamento Equipamento { get; set; } = null!;
}
