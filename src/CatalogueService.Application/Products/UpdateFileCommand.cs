namespace CatalogueService.Application.Products;
public sealed record UpdateImageCommand(
    string BlobName,
    string? OriginalFileName,
    string? ContentType,
    long? FileSize,
    bool? IsPrimary);