using MassTransit;
using PdfProcessingSystem.Contracts;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Channels;
using PdfProcessingSystem.Api;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// Setup CORS to allow Next.js frontend
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", builder =>
    {
        builder.AllowAnyOrigin()
               .AllowAnyMethod()
               .AllowAnyHeader();
    });
});

// Substituindo MassTransit por Channel (Mensageria In-Memory Nativa do C#) para testes locais

var channel = Channel.CreateUnbounded<PdfUploadedEvent>();
builder.Services.AddSingleton(channel.Writer);
builder.Services.AddSingleton(channel.Reader);
builder.Services.AddHostedService<LocalEventProcessor>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// app.UseHttpsRedirection(); // Removido para testes locais
app.UseCors("AllowAll");

// Configure the file upload endpoint
app.MapPost("/api/upload", async (
    IFormFile file, 
    [FromServices] ChannelWriter<PdfUploadedEvent> eventWriter,
    [FromServices] IConfiguration config) =>
{
    if (file == null || file.Length == 0)
        return Results.BadRequest("Nenhum arquivo enviado.");

    if (file.ContentType != "application/pdf")
        return Results.BadRequest("Apenas arquivos PDF são aceitos.");

    var fileId = Guid.NewGuid();
    var storageFolder = config.GetValue<string>("StoragePath") ?? Path.Combine(Directory.GetCurrentDirectory(), "Storage");
    
    var fileFolder = Path.Combine(storageFolder, fileId.ToString());
    Directory.CreateDirectory(fileFolder);

    var filePath = Path.Combine(fileFolder, "original.pdf");

    using (var stream = new FileStream(filePath, FileMode.Create))
    {
        await file.CopyToAsync(stream);
    }

    // Publish the event locally using Channel
    await eventWriter.WriteAsync(new PdfUploadedEvent(
        FileId: fileId,
        OriginalFileName: file.FileName,
        FilePath: filePath,
        PagesPerBatch: 5 // Default batch size
    ));

    return Results.Ok(new { FileId = fileId, Message = "Arquivo recebido com sucesso e enfileirado para processamento." });
})
.DisableAntiforgery();

await app.RunAsync();
