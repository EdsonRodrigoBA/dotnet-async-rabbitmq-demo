using demo.assincrono.data;
using demo.assincrono.domain;
using MassTransit;
using Microsoft.EntityFrameworkCore;


namespace demo.assincrono.worker
{
    public class IniciarProcessamentoLicitacaoConsumer : IConsumer<IniciarProcessamentoLicitacao>
    {
        private readonly DemoDbContext _db;
        private readonly ILogger<IniciarProcessamentoLicitacaoConsumer> _logger;

        public IniciarProcessamentoLicitacaoConsumer(DemoDbContext db, ILogger<IniciarProcessamentoLicitacaoConsumer> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task Consume(ConsumeContext<IniciarProcessamentoLicitacao> context)
        {
            var msg = context.Message;

            var proc = await _db.Processos.FirstOrDefaultAsync(x => x.Id == msg.ProcessoId);
            if (proc is null)
            {
                _logger.LogWarning("Processo não encontrado {ProcessoId}", msg.ProcessoId);
                return;
            }

            // Incrementa tentativa (vai subir a cada retry)
            proc.Tentativa++;
            proc.Status = StatusProcesso.Processando;
            proc.ItensProcessados = 0; // simples para demo
            proc.Mensagem = $"Iniciando processamento (tentativa {proc.Tentativa})...";
            proc.AtualizadoEmUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            _logger.LogInformation("📩 Worker recebeu ProcessoId={Id} Tentativa={Tentativa}", proc.Id, proc.Tentativa);

            // Falha simulada na primeira tentativa
            if (msg.SimularFalhaNaPrimeiraTentativa && proc.Tentativa == 1)
            {
                proc.Mensagem = "⚠️ Falha simulada na 1ª tentativa. O retry vai continuar o processamento...";
                proc.AtualizadoEmUtc = DateTime.UtcNow;
                await _db.SaveChangesAsync();

                _logger.LogWarning("💥 Falha simulada no ProcessoId={Id} (tentativa 1) - entrando em retry", proc.Id);
                throw new Exception("Falha simulada para demonstrar retry.");
            }

            // Carrega os itens normalizados (tabela itens_licitacao)
            var itens = await _db.ItensLicitacao
                .AsNoTracking()
                .Where(x => x.LicitacaoId == msg.LicitacaoId)
                .OrderBy(x => x.Codigo)
                .ToListAsync();

            proc.TotalItens = itens.Count;
            await _db.SaveChangesAsync();

            for (int i = 0; i < itens.Count; i++)
            {
                await Task.Delay(msg.DelayPorItemMs);

                proc.ItensProcessados = i + 1;
                proc.Mensagem = $"Processando item {itens[i].Codigo} - {itens[i].Nome} ({proc.ItensProcessados}/{proc.TotalItens})";
                proc.AtualizadoEmUtc = DateTime.UtcNow;

                // para demo: salva a cada item (simples e visível)
                await _db.SaveChangesAsync();

                if ((i + 1) % 10 == 0 || (i + 1) == itens.Count)
                {
                    _logger.LogInformation("⏳ ProcessoId={Id} Progresso={Atual}/{Total}",
                        proc.Id, i + 1, itens.Count);
                }
            }

            proc.Status = StatusProcesso.Concluido;
            proc.Mensagem = "✅ Concluído com sucesso.";
            proc.AtualizadoEmUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            _logger.LogInformation("✅ Concluído ProcessoId={Id}", proc.Id);
        }
    }
}
