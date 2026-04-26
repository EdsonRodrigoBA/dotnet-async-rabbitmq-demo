using demo.assincrono.data;
using demo.assincrono.domain;
using MassTransit;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;

namespace demo.assincrono.Controllers
{
    [Route("api/licitacoes")]
    [ApiController]
    public class LicitacoesController : ControllerBase
    {
        private readonly DemoDbContext _db;
        private readonly IPublishEndpoint _publish;
        private readonly ILogger<LicitacoesController> _logger;

        public LicitacoesController(DemoDbContext db, IPublishEndpoint publish, ILogger<LicitacoesController> logger)
        {
            _db = db;
            _publish = publish;
            _logger = logger;
        }

        /// <summary>
        /// Trava o front com requisição sincrona longa
        /// </summary>
        /// <param name="delayPorItemMs"></param>
        /// <returns></returns>
        [HttpPost("sincrono")]
        public async Task<IActionResult> Sincrono([FromQuery] int delayPorItemMs = 100)
        {
            var lic = CriarLicitacaoCom100Itens();

            // salva (opcional) só para ficar “real”
            _db.Licitacoes.Add(lic);
            await _db.SaveChangesAsync();

            _logger.LogInformation("🔴 Início síncrono Licitacao={Numero}", lic.Numero);

            foreach (var item in lic.Itens)
                await Task.Delay(delayPorItemMs);

            _logger.LogInformation("🔴 Fim síncrono Licitacao={Numero}", lic.Numero);

            return Ok(new
            {
                mensagem = "Síncrono finalizado (demorado).",
                licitacaoId = lic.Id,
                totalItens = lic.Itens.Count
            });
        }
        /// <summary>
        /// simular processamento sincrono com erro 500 e duplicidade de registro ao refazer
        /// </summary>
        /// <param name="delayPorItemMs"></param>
        /// <returns></returns>
        [HttpPost("sincrono-erro")]
        public async Task<IActionResult> SincronoComErro([FromQuery] int delayPorItemMs = 150)
        {
            var lic = CriarLicitacaoCom100Itens(true);
            _db.Licitacoes.Add(lic);
            await _db.SaveChangesAsync();

            // Simula etapas (e demora)
            for (int i = 1; i <= 100; i++)
            {
                await Task.Delay(delayPorItemMs);

                // Falha proposital no meio (ex: item 40)
                if (i == 40)
                {
                    return StatusCode(500, new
                    {
                        mensagem = "Falha simulada no meio do processamento. O usuário precisará refazer a solicitação.",
                        passo = i
                    });
                }
            }

            return Ok(new { mensagem = "Não era para chegar aqui no demo 😅" });
        }
        /// <summary>
        /// Assíncrono (cria processo + publica fila + consulta andamento)
        /// </summary>
        /// <param name="delayPorItemMs"></param>
        /// <param name="simularFalha"></param>
        /// <returns></returns>
        [HttpPost("assinc")]
        public async Task<IActionResult> Assincrono(
            [FromQuery] int delayPorItemMs = 80,
            [FromQuery] bool simularFalha = true)
        {
            var lic = CriarLicitacaoCom100Itens();
            _db.Licitacoes.Add(lic);

            var processo = new Processo
            {
                Id = Guid.NewGuid(),
                LicitacaoId = lic.Id,
                Status = StatusProcesso.Criado,
                TotalItens = lic.Itens.Count,
                ItensProcessados = 0,
                Tentativa = 0,
                Mensagem = "Criado e enviado para fila.",
                CriadoEmUtc = DateTime.UtcNow,
                AtualizadoEmUtc = DateTime.UtcNow
            };

            _db.Processos.Add(processo);
            await _db.SaveChangesAsync();

            _logger.LogInformation("🟢 Processo criado {ProcessoId} para licitação {Numero}", processo.Id, lic.Numero);

            await _publish.Publish(new IniciarProcessamentoLicitacao
            {
                ProcessoId = processo.Id,
                LicitacaoId = lic.Id,
                DelayPorItemMs = delayPorItemMs,
                SimularFalhaNaPrimeiraTentativa = simularFalha
            });

            return Accepted(new
            {
                processoId = processo.Id,
                mensagem = "Processo criado e enviado para a fila.",
                licitacaoNumero = lic.Numero,
                totalItens = lic.Itens.Count
            });
        }

        /// <summary>
        /// Consulta status
        /// </summary>
        /// <param name="processoId"></param>
        /// <returns></returns>
        [HttpGet("/api/processos/{processoId:guid}")]
        public async Task<IActionResult> Status(Guid processoId)
        {
            var proc = await _db.Processos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == processoId);
            if (proc is null)
                return NotFound(new { mensagem = "Processo não encontrado." });

            var percentual = proc.TotalItens == 0 ? 0 : (int)Math.Round((double)proc.ItensProcessados * 100 / proc.TotalItens);

            return Ok(new
            {
                processoId = proc.Id,
                status = proc.Status.ToString(),
                tentativaAtual = proc.Tentativa,
                totalItens = proc.TotalItens,
                itensProcessados = proc.ItensProcessados,
                percentual,
                mensagem = proc.Mensagem,
                atualizadoEmUtc = proc.AtualizadoEmUtc
            });
        }

        private static Licitacao CriarLicitacaoCom100Itens(bool simularErroComDuplicidade = false)
        {
            var lic = new Licitacao
            {
                Id = Guid.NewGuid(),
                Numero = simularErroComDuplicidade ? "LIC - ERRO SINC" : "LIC-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"),
                Observacao = "Licitação de demo (100 itens).",
                CriadoEm = DateTime.Now
            };

            for (int i = 1; i <= 100; i++)
            {
                lic.Itens.Add(new ItemLicitacao
                {
                    LicitacaoId = lic.Id,
                    Codigo = i,
                    Nome = $"Item {i}",
                    Valor = Math.Round(i * 10.23m, 2)
                });
            }

            return lic;
        }
    }
}
