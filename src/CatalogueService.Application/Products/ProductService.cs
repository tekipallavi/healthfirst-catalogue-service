using CatalogueService.Domain;

namespace CatalogueService.Application.Products;


public sealed class ProductService(IProductRepository productRepository, IBlobStorage blobStorage) : IProductService
{
    
    public async Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var product = await productRepository.GetByIdAsync(id, cancellationToken);
        return product is null ? null : ToDto(product);
    }

    public async Task<IReadOnlyList<ProductDto>> GetAllAsync(string search, string sortBy, string sortOrder, CancellationToken cancellationToken = default)
    {
        
        var products = await productRepository.GetAllAsync(search, sortBy, sortOrder, cancellationToken);
        return products.Select(ToDto).ToArray();
    }

    public async Task<ProductDto> CreateAsync(
        CreateProductCommand command,
        CancellationToken cancellationToken = default)
    {
        var product = new Product(command.Name, command.Description, command.Price, command.Status, command.Quantity);
        await productRepository.AddAsync(product, cancellationToken);
        return ToDto(product);
    }

    public async Task<int> GetProductsCount(CancellationToken cancellationToken) => await productRepository.GetProductsCountAsync();

    public async Task<string> AddImageAsync(Stream image, CreateImageCommand command, CancellationToken cancellationToken = default)
    {
        var blobName = await blobStorage.UploadFileAsync(image, command.BlobName, command.ContentType, cancellationToken);
        ProductImage productImage;
        try
        {
            productImage = new ProductImage(
                command.ProductId,
                blobName,
                command.OriginalFileName,
                command.ContentType,
                command.FileSize,
                command.IsPrimary
            );
            await productRepository.AddImageAsync(productImage, cancellationToken);
        }
        catch (Exception metadataException)
        {
            try
            {
                await blobStorage.DeleteFileAsync(blobName, CancellationToken.None);
            }
            catch (Exception cleanupException)
            {
                throw new AggregateException(
                    $"Registering image metadata failed and uploaded blob '{blobName}' could not be removed.",
                    metadataException,
                    cleanupException);
            }

            throw;
        }

        return productImage.BlobName;
    }

    public async Task<string?> DeleteImageAsync(string blobName, CancellationToken cancellationToken)

    {
        var  productImageDeleted = await productRepository.DeleteProductFileAsync(blobName, cancellationToken);
        var blobDeleted = false;
        if(productImageDeleted)
        {
            blobDeleted = await blobStorage.DeleteFileAsync(blobName, cancellationToken);
 
        }

        return blobDeleted ? blobName : null;
    }

    public async Task<bool> UpdateImageAsync(string fileId, string oldBlobName, Stream file, UpdateImageCommand command, CancellationToken cancellationToken)
    {
        var newBlobName = await blobStorage.UploadFileAsync(file, command.BlobName, command.ContentType, cancellationToken);
        if (newBlobName is null)
        {
            return false;
        }

        if (!await blobStorage.DeleteFileAsync(oldBlobName, cancellationToken))
        {
            return false;
        }

        return await productRepository.UpdateFileDataAsync(fileId, command, cancellationToken);
    }

    private static ProductDto ToDto(Product product) =>
        new(
            product.Id,
            product.Name,
            product.Description,
            product.Price,
            product.Quantity,
            product.Status,
            new DateTimeOffset(product.CreatedAt, TimeSpan.Zero),
            product.Images.Select(image => new ProductImageDto(
                image.id,
                image.BlobName,
                image.originalFileName,
                image.ContentType,
                image.FileSize,
                image.isPrimary,
                new DateTimeOffset(image.createdAt, TimeSpan.Zero))).ToArray());
}
