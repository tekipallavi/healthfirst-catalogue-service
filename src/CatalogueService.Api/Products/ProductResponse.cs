using CatalogueService.Domain;

namespace CatalogueService.Api.Products;

/// <summary>Contains the product details returned by the API.</summary>
public sealed record ProductResponse(
    Guid Id,
    string Name,
    string Description,
    decimal Price,
    int Quantity,
    ProductStatus Status,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ProductImageResponse> Images);

/// <summary>Contains image metadata associated with a product.</summary>
public sealed record ProductImageResponse(
    int Id,
    string BlobName,
    string? OriginalFileName,
    string ContentType,
    long FileSize,
    bool IsPrimary,
    DateTimeOffset CreatedAt);

public sealed record ProductSeedResponse(string RunId, int Count);
