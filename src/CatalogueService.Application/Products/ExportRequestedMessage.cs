namespace CatalogueService.Application.Products;

public sealed record ExportRequestedMessage(
    Guid ExportId,
    string ExportType,
    string? SearchTerm);
