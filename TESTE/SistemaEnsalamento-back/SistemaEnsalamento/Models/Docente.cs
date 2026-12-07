namespace SistemaEnsalamento.Models;

public class Docente
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public int CargaMaximaSemanal { get; set; }

    public ICollection<Habilitacao> Habilitacoes { get; set; } = new List<Habilitacao>();
    public ICollection<Disponibilidade> Disponibilidades { get; set; } = new List<Disponibilidade>();
    public ICollection<Alocacao> Alocacoes { get; set; } = new List<Alocacao>();
}
