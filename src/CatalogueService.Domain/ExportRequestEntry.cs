namespace CatalogueService.Domain;

public sealed class ExportRequestEntry
{
    private ExportRequestEntry()
    {
    }

    public ExportRequestEntry(string exportType, string? searchTerm)
    {
        ExportId = Guid.NewGuid();
        ExportType = exportType;
        RequestedTime = DateTimeOffset.UtcNow;
        SearchTerm = searchTerm;
        ExportStatus = ExportStatus.Queued;
        BlobName = "";
    }

    public Guid ExportId { get; private set; }
    public string ExportType { get; private set; } = string.Empty;
    public DateTimeOffset RequestedTime { get; private set; }
    public string? SearchTerm { get; private set; }
    public ExportStatus ExportStatus { get; private set; }
    public string BlobName { get; private set;}

    public void MarkExported(string blobName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(blobName);
        BlobName = blobName;
        ExportStatus = ExportStatus.Exported;
    }
}
