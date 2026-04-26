

namespace demo.assincrono.domain
{
    public class IniciarProcessamentoLicitacao
    {
        public Guid ProcessoId { get; set; }
        public Guid LicitacaoId { get; set; }

        public int DelayPorItemMs { get; set; } = 80;

        // demo
        public bool SimularFalhaNaPrimeiraTentativa { get; set; } = false;
    }
}
