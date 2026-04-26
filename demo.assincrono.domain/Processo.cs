
namespace demo.assincrono.domain
{
    public enum StatusProcesso
    {
        Criado = 0,
        Processando = 1,
        Concluido = 2,
        Falhou = 3
    }

    public class Processo
    {
        public Guid Id { get; set; }
        public Guid LicitacaoId { get; set; }
        public Licitacao? Licitacao { get; set; }

        public StatusProcesso Status { get; set; } = StatusProcesso.Criado;

        public int TotalItens { get; set; }
        public int ItensProcessados { get; set; }

        public int Tentativa { get; set; }
        public string Mensagem { get; set; } = "Criado.";

        public DateTime CriadoEmUtc { get; set; } = DateTime.UtcNow;
        public DateTime AtualizadoEmUtc { get; set; } = DateTime.UtcNow;
    }
}
