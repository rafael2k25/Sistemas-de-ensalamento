namespace SistemaEnsalamento.Models;

public class Aviso
{
    public Guid Id { get; set; }
    public Guid? AlocacaoId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Mensagem { get; set; } = string.Empty;
    public DateTime CriadoEm { get; set; }

    public Alocacao? Alocacao { get; set; }
    public ICollection<Notificacao> Notificacoes { get; set; } = new List<Notificacao>();
}
