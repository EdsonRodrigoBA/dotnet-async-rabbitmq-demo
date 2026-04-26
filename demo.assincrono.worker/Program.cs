using demo.assincrono.data;
using demo.assincrono.worker;
using MassTransit;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddDbContext<DemoDbContext>(opt =>
{
    var cs = builder.Configuration.GetConnectionString("MySql")!;
    opt.UseMySql(cs, ServerVersion.AutoDetect(cs));
});

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<IniciarProcessamentoLicitacaoConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(new Uri(builder.Configuration!.GetConnectionString("RabbitMq")!));


        // Retry do worker (para demo)
        cfg.UseMessageRetry(r => r.Intervals(
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(5),
            TimeSpan.FromSeconds(10)
        ));

        cfg.ReceiveEndpoint("fila-processar-licitacao", e =>
        {
            e.ConfigureConsumer<IniciarProcessamentoLicitacaoConsumer>(context);
        });
    });
});

var host = builder.Build();
host.Run();
