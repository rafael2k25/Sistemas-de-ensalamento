namespace SistemaEnsalamento.Models;

public class Turma
{
    public Guid Id { get; set; }
    public Guid CursoId { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Turno { get; set; } = string.Empty;
    public int QtdAlunos { get; set; }
    public DateOnly Inicio { get; set; }
    public DateOnly Fim { get; set; }

    public Curso Curso { get; set; } = null!;
    public ICollection<Alocacao> Alocacoes { get; set; } = new List<Alocacao>();
}
