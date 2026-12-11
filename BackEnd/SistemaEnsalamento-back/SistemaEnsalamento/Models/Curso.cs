namespace SistemaEnsalamento.Models;

public class Curso
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string TipoOferta { get; set; } = string.Empty;

    public ICollection<Uc> Ucs { get; set; } = new List<Uc>();
    public ICollection<Turma> Turmas { get; set; } = new List<Turma>();
}
