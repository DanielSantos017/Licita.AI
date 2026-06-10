namespace PdfProcessingSystem.Contracts;

public record PdfUploadedEvent(
    Guid FileId,
    string OriginalFileName,
    string FilePath,
    int PagesPerBatch = 5
);
