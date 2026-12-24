using CatalogueService.Domain;

namespace CatalogueService.Application.Products;

public sealed record ExportRequestStatusDto(
    Guid ExportId,
    ExportStatus Status,
    string? BlobName);
