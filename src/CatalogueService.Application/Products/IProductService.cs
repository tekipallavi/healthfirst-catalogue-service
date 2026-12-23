namespace CatalogueService.Application.Products;

public interface IProductService
{
    Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductDto>> GetAllAsync(string search, string sortBy, string sortOrder, CancellationToken cancellationToken = default);
    Task<ProductDto> CreateAsync(CreateProductCommand command, CancellationToken cancellationToken = default);

    Task<string> AddImageAsync(Stream image, CreateImageCommand command, CancellationToken cancellationToken = default);
    Task<int> GetProductsCount(CancellationToken cancellationToken);

    Task<string?> DeleteImageAsync(string blobName, CancellationToken cancellationToken);

    Task<bool> UpdateImageAsync(string fileId, string oldBlobName, Stream file, UpdateImageCommand command, CancellationToken cancellationToken);

    Task<Stream> ExportProducts();

    Task<Guid> ExportProductsOffline(CreateExportRequestCommand command, CancellationToken cancellationToken = default);

    Task<bool> SaveExportFileAsync(Guid exportId, CancellationToken cancellationToken = default);
}
