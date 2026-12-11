namespace SistemaEnsalamento.Models;

public class UcEquipamento
{
    public Guid UcId { get; set; }
    public Guid EquipamentoId { get; set; }

    public Uc Uc { get; set; } = null!;
    public Equipamento Equipamento { get; set; } = null!;
}
