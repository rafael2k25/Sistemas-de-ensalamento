namespace SistemaEnsalamento.Models;

public class Habilitacao
{
    public Guid DocenteId { get; set; }
    public Guid UcId { get; set; }

    public Docente Docente { get; set; } = null!;
    public Uc Uc { get; set; } = null!;
}
