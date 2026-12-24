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
    public string BlobName { get; private set; } = string.Empty;
    public DateTimeOffset? ExportInitiatedAt { get; private set; }
    public Guid? ExportClaimToken { get; private set; }

    public void MarkProcessing()
    {
        if (ExportStatus is ExportStatus.Processing or ExportStatus.ExportInitiated)
        {
            return;
        }

        if (ExportStatus is not (
            ExportStatus.Requested or
            ExportStatus.Queued or
            ExportStatus.Exported or
            ExportStatus.Error))
        {
            throw new InvalidOperationException(
                $"An export in status '{ExportStatus}' cannot be queued for processing.");
        }

        BlobName = string.Empty;
        ExportInitiatedAt = null;
        ExportClaimToken = null;
        ExportStatus = ExportStatus.Processing;
    }

    public void MarkExportInitiated(DateTimeOffset initiatedAt, Guid claimToken)
    {
        if (ExportStatus != ExportStatus.Processing)
        {
            throw new InvalidOperationException(
                $"An export in status '{ExportStatus}' cannot be marked as initiated.");
        }

        ExportInitiatedAt = initiatedAt;
        ExportClaimToken = claimToken;
        ExportStatus = ExportStatus.ExportInitiated;
    }

    public void MarkExported(string blobName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(blobName);
        if (ExportStatus != ExportStatus.ExportInitiated)
        {
            throw new InvalidOperationException(
                $"An export in status '{ExportStatus}' cannot be marked as exported.");
        }

        BlobName = blobName;
        ExportInitiatedAt = null;
        ExportClaimToken = null;
        ExportStatus = ExportStatus.Exported;
    }

    public void MarkError()
    {
        if (ExportStatus is not (
            ExportStatus.Queued or
            ExportStatus.Processing or
            ExportStatus.ExportInitiated or
            ExportStatus.Exported))
        {
            throw new InvalidOperationException(
                $"An export in status '{ExportStatus}' cannot be marked as failed.");
        }

        BlobName = string.Empty;
        ExportInitiatedAt = null;
        ExportClaimToken = null;
        ExportStatus = ExportStatus.Error;
    }
}
