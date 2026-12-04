namespace SistemaEnsalamento.Models;

public class Uc
{
    public Guid Id { get; set; }
    public Guid CursoId { get; set; }
    public string Nome { get; set; } = string.Empty;
    public int CargaHoraria { get; set; }
    public string TipoAmbienteRequerido { get; set; } = string.Empty;

    public Curso Curso { get; set; } = null!;
    public ICollection<Habilitacao> Habilitacoes { get; set; } = new List<Habilitacao>();
    public ICollection<Alocacao> Alocacoes { get; set; } = new List<Alocacao>();
    public ICollection<UcEquipamento> EquipamentosRequeridos { get; set; } = new List<UcEquipamento>();
}
