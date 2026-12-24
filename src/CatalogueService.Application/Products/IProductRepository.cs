using CatalogueService.Domain;

namespace CatalogueService.Application.Products;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Product>> GetAllAsync(string search, string sortBy, string sortOrder, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Product>> GetAllProductsAsync(CancellationToken cancellationToken = default);
    Task AddAsync(Product product, CancellationToken cancellationToken = default);

    Task AddImageAsync(ProductImage productImage, CancellationToken cancellationToken = default);

    Task<bool> DeleteProductFileAsync(string blobName, CancellationToken cancellationToken = default);

    Task<bool> UpdateFileDataAsync(string fileId, UpdateImageCommand command, CancellationToken cancellationToken = default);
    Task<int> GetProductsCountAsync();
    Task AddExportRequestAsync(ExportRequestEntry exportRequest, CancellationToken cancellationToken = default);
    Task<ExportRequestEntry?> GetExportRequestAsync(Guid exportId, CancellationToken cancellationToken = default);
    Task UpdateExportRequestAsync(ExportRequestEntry exportRequest, CancellationToken cancellationToken = default);
    Task<ExportStatus?> RequestExportProcessingAsync(
        Guid exportId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ExportClaim>> ClaimProcessingExportsAsync(
        int batchSize,
        DateTimeOffset initiatedAt,
        CancellationToken cancellationToken = default);
    Task<bool> RenewExportClaimAsync(
        Guid exportId,
        Guid claimToken,
        DateTimeOffset renewedAt,
        CancellationToken cancellationToken = default);
    Task<int> RequeueStaleExportsAsync(
        DateTimeOffset initiatedBefore,
        CancellationToken cancellationToken = default);
    Task ReleaseExportClaimAsync(
        Guid exportId,
        Guid claimToken,
        CancellationToken cancellationToken = default);
}