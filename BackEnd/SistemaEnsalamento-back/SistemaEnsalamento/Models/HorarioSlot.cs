namespace SistemaEnsalamento.Models;

public class HorarioSlot
{
    public string Turno { get; set; } = string.Empty;
    public int Slot { get; set; }
    public TimeOnly Inicio { get; set; }
    public TimeOnly Fim { get; set; }
}
