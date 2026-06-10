using System.Threading.Channels;
using PdfProcessingSystem.Contracts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using System.Text;

namespace PdfProcessingSystem.Api;

public class LocalEventProcessor : BackgroundService
{
    private readonly ChannelReader<PdfUploadedEvent> _reader;
    private readonly ILogger<LocalEventProcessor> _logger;

    public LocalEventProcessor(ChannelReader<PdfUploadedEvent> reader, ILogger<LocalEventProcessor> logger)
    {
        _reader = reader;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Iniciando processador local de eventos de PDF...");

        await foreach (var message in _reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessPdfEventAsync(message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao processar PDF localmente: {FileId}", message.FileId);
            }
        }
    }

    private async Task ProcessPdfEventAsync(PdfUploadedEvent message)
    {
        _logger.LogInformation("Processando PDF: {FileId} - {OriginalFileName}", message.FileId, message.OriginalFileName);

        if (!File.Exists(message.FilePath))
        {
            _logger.LogError("Arquivo não encontrado: {FilePath}", message.FilePath);
            return;
        }

        var directory = Path.GetDirectoryName(message.FilePath)!;

        using var pdfDocument = PdfDocument.Open(message.FilePath);
        int totalPages = pdfDocument.NumberOfPages;
        int batchSize = message.PagesPerBatch;
        int currentBatch = 1;

        _logger.LogInformation("PDF contém {TotalPages} páginas. Dividindo em lotes de {BatchSize}.", totalPages, batchSize);

        for (int i = 1; i <= totalPages; i += batchSize)
        {
            int endPage = Math.Min(i + batchSize - 1, totalPages);
            await ProcessBatchAsync(pdfDocument, message, directory, currentBatch, i, endPage);
            currentBatch++;
        }

        _logger.LogInformation("Processamento concluído para o PDF: {FileId}", message.FileId);
    }

    private async Task ProcessBatchAsync(PdfDocument pdfDocument, PdfUploadedEvent message, string directory, int currentBatch, int startPage, int endPage)
    {
        string batchTxtPath = Path.Combine(directory, $"{message.FileId}_parte{currentBatch}.txt");
        var sb = new StringBuilder();
        sb.AppendLine($"--- LOTE {currentBatch} (Páginas {startPage} até {endPage}) ---");

        for (int p = startPage; p <= endPage; p++)
        {
            var page = pdfDocument.GetPage(p);
            sb.AppendLine($"[Página {p}]");
            
            ExtractTextAndTables(page, sb);
            await ExtractImagesAsync(page, directory, message.FileId.ToString(), currentBatch);
        }

        await File.WriteAllTextAsync(batchTxtPath, sb.ToString());
        _logger.LogInformation("Lote {CurrentBatch} salvo em {BatchTxtPath}", currentBatch, batchTxtPath);
    }

    private static void ExtractTextAndTables(Page page, StringBuilder sb)
    {
        var text = string.Join(" ", page.GetWords().Select(w => w.Text));
        sb.AppendLine(text);
        sb.AppendLine();

        var lines = page.GetWords()
            .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 5) * 5)
            .OrderByDescending(g => g.Key)
            .ToList();

        sb.AppendLine("--- Possível Tabela/CSV ---");
        foreach (var line in lines)
        {
            var orderedWords = line.OrderBy(w => w.BoundingBox.Left).ToList();
            if (orderedWords.Count > 1) 
            {
                var csvLine = string.Join(";", orderedWords.Select(w => w.Text.Replace(";", ",")));
                sb.AppendLine(csvLine);
            }
        }
        sb.AppendLine("---------------------------");
    }

    private static async Task ExtractImagesAsync(Page page, string directory, string fileId, int currentBatch)
    {
        int imgIndex = 1;
        foreach (var image in page.GetImages())
        {
            if (image.TryGetPng(out byte[]? pngBytes) && pngBytes != null)
            {
                string imgPath = Path.Combine(directory, $"{fileId}_parte{currentBatch}_img{imgIndex}.png");
                await File.WriteAllBytesAsync(imgPath, pngBytes);
                imgIndex++;
            }
        }
    }
}
