using CatalogueService.Domain;

namespace CatalogueService.Application.Products;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Product>> GetAllAsync(string search, string sortBy, string sortOrder, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Product>> GetAllProductsAsync();
    Task AddAsync(Product product, CancellationToken cancellationToken = default);

    Task AddImageAsync(ProductImage productImage, CancellationToken cancellationToken = default);

    Task<bool> DeleteProductFileAsync(string blobName, CancellationToken cancellationToken = default);

    Task<bool> UpdateFileDataAsync(string fileId, UpdateImageCommand command, CancellationToken cancellationToken = default);
    Task<int> GetProductsCountAsync();
    Task AddExportRequestAsync(ExportRequestEntry exportRequest, CancellationToken cancellationToken = default);
    Task<ExportRequestEntry?> GetExportRequestAsync(Guid exportId, CancellationToken cancellationToken = default);
    Task UpdateExportRequestAsync(ExportRequestEntry exportRequest, CancellationToken cancellationToken = default);
}