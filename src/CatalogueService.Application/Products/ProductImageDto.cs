namespace CatalogueService.Application.Products;

public sealed record ProductImageDto(
    int Id,
    string BlobName,
    string? OriginalFileName,
    string ContentType,
    long FileSize,
    bool IsPrimary,
    DateTimeOffset CreatedAt);
