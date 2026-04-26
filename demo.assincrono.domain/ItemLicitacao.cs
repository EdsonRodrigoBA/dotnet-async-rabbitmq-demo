
namespace demo.assincrono.domain
{
    public class ItemLicitacao
    {
        public long Id { get; set; }               
        public Guid LicitacaoId { get; set; }      
        public int Codigo { get; set; }
        public string Nome { get; set; } = "";
        public decimal Valor { get; set; }
        public string? StatusItens { get; set; }
        public Licitacao? Licitacao { get; set; }
    }
}
