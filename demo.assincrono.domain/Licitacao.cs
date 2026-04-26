

namespace demo.assincrono.domain
{
    public class Licitacao
    {
        public Guid Id { get; set; }
        public string Numero { get; set; } = "";
        public string Observacao { get; set; } = "";
        public DateTime? CriadoEm { get; set; }
        public List<ItemLicitacao> Itens { get; set; } = new();
    }
}
