namespace CatalogueService.Application.Products;
public sealed record CreateImageCommand(
    Guid ProductId,
    string BlobName,
    string? OriginalFileName,
    string ContentType,
    long FileSize,
    bool? IsPrimary);