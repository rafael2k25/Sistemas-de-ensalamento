namespace SistemaEnsalamento.Models;

public class Alocacao
{
    public Guid Id { get; set; }
    public Guid TurmaId { get; set; }
    public Guid UcId { get; set; }
    public Guid DocenteId { get; set; }
    public Guid AmbienteId { get; set; }
    public string DiaSemana { get; set; } = string.Empty;
    public string Turno { get; set; } = string.Empty;
    public int Slot { get; set; }
    public DateOnly? DataAula { get; set; }

    public Turma Turma { get; set; } = null!;
    public Uc Uc { get; set; } = null!;
    public Docente Docente { get; set; } = null!;
    public Ambiente Ambiente { get; set; } = null!;
    public ICollection<Aviso> Avisos { get; set; } = new List<Aviso>();
}
