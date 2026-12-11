namespace SistemaEnsalamento.Models;

public class Ambiente
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public int Capacidade { get; set; }

    public ICollection<Bloqueio> Bloqueios { get; set; } = new List<Bloqueio>();
    public ICollection<Alocacao> Alocacoes { get; set; } = new List<Alocacao>();
    public ICollection<AmbienteEquipamento> EquipamentosInstalados { get; set; } = new List<AmbienteEquipamento>();
}
