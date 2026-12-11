namespace SistemaEnsalamento.Models;

public class Equipamento
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;

    public ICollection<AmbienteEquipamento> Ambientes { get; set; } = new List<AmbienteEquipamento>();
    public ICollection<UcEquipamento> Ucs { get; set; } = new List<UcEquipamento>();
}
