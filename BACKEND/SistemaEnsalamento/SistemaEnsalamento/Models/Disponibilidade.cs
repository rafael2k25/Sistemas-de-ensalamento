namespace SistemaEnsalamento.Models;

public class Disponibilidade
{
    public Guid Id { get; set; }
    public Guid DocenteId { get; set; }
    public string DiaSemana { get; set; } = string.Empty;
    public string Turno { get; set; } = string.Empty;

    public Docente Docente { get; set; } = null!;
}
