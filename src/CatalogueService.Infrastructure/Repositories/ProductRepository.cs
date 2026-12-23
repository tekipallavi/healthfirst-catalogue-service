using CatalogueService.Application.Products;
using CatalogueService.Domain;
using CatalogueService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CatalogueService.Infrastructure.Repositories;

public sealed class ProductRepository(
    CatalogueDbContext dbContext,
    ILogger<ProductRepository> logger) : IProductRepository
{
    public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Products
            .AsNoTracking()
            .Include(product => product.Images)
            .FirstOrDefaultAsync(product => product.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Product>> GetAllAsync(string search, string sortBy, string sortOrder, CancellationToken cancellationToken = default)

    {
        var products = dbContext.Products.AsNoTracking().Include(product => product.Images);
        var query = products.Where(p => p.Name.Contains(search) || p.Description.Contains(search));
        query = (sortBy, sortOrder) switch
        {
            ("name", "asc") => query.OrderBy(p => p.Name),
            ("name", "desc") => query.OrderByDescending(p => p.Name),
            ("price", "asc") => query.OrderBy(p => p.Price),
            ("price", "desc") => query.OrderByDescending(p => p.Price),
            ("status", "asc") => query.OrderBy(p => p.Status),
            ("status", "desc") => query.OrderByDescending(p => p.Status),
            ("createdAt", "asc") => query.OrderBy(p => p.CreatedAt),
            ("createdAt", "desc") => query.OrderByDescending(p => p.CreatedAt),
            _ => throw new ArgumentException(
                $"Unsupported sort field '{sortBy}' or sort order '{sortOrder}'.")
        };

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> GetAllProductsAsync()
    {
        return await dbContext.Products.AsNoTracking().ToListAsync();
    }

    public async Task AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        await dbContext.Products.AddAsync(product, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task AddImageAsync(ProductImage productImage, CancellationToken cancellationToken = default)
    {
       var productId =  dbContext.Products.AsNoTracking().Where(product => product.Id == productImage.ProductId).Select( p => p.Id).FirstOrDefault();
       if(productId == Guid.Empty)
       {
        throw new ArgumentException($"Product with ID '{productImage.ProductId}' does not exist.");
       }
       await dbContext.ProductImages.AddAsync(productImage, cancellationToken);
       await dbContext.SaveChangesAsync(cancellationToken);

       var connection = dbContext.Database.GetDbConnection();
       logger.LogInformation(
           "Saved product image {ProductImageId} for product {ProductId} to database {DatabaseName} on {DataSource}",
           productImage.id,
           productImage.ProductId,
           connection.Database,
           connection.DataSource);
    }

    public async Task<bool> DeleteProductFileAsync(string blobName, CancellationToken cancellationToken = default)
    {
        var productImage = await dbContext.ProductImages.FirstOrDefaultAsync(pi => pi.BlobName == blobName, cancellationToken);
        if (productImage is null)
        {
            return false;
        }   

        dbContext.ProductImages.Remove(productImage);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> UpdateFileDataAsync(string fileId, UpdateImageCommand command, CancellationToken cancellationToken = default)
    {
        int id =  int.Parse(fileId);
        var productImage = await dbContext.ProductImages.FirstOrDefaultAsync(file => file.id == id);
        if (productImage is null)
        {
            return false;
        }
        productImage.UpdateImageContent(
            command.BlobName,
            command.OriginalFileName,
            command.ContentType ?? productImage.ContentType,
            command.FileSize,
            command.IsPrimary ?? productImage.isPrimary
        );       
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> GetProductsCountAsync() => 
        await dbContext.Products.CountAsync();

    public async Task AddExportRequestAsync(
        ExportRequestEntry exportRequest,
        CancellationToken cancellationToken = default)
    {
        await dbContext.ExportRequests.AddAsync(exportRequest, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<ExportRequestEntry?> GetExportRequestAsync(
        Guid exportId,
        CancellationToken cancellationToken = default) =>
        dbContext.ExportRequests.FirstOrDefaultAsync(
            request => request.ExportId == exportId,
            cancellationToken);

    public async Task UpdateExportRequestAsync(
        ExportRequestEntry exportRequest,
        CancellationToken cancellationToken = default)
    {
        dbContext.ExportRequests.Update(exportRequest);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}