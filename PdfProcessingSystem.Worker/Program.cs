using MassTransit;
using PdfProcessingSystem.Worker;

var builder = Host.CreateApplicationBuilder(args);

// Configuração MassTransit
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<PdfUploadedConsumer>();
    
    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h => {
            h.Username("guest");
            h.Password("guest");
        });
        cfg.ConfigureEndpoints(context);
    });
});

var host = builder.Build();
await host.RunAsync();
