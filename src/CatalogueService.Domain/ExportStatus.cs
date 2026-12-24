namespace CatalogueService.Domain;

public enum ExportStatus
{
    Requested,
    Queued,
    Processing,
    ExportInitiated,
    Exported,
    Error
}
