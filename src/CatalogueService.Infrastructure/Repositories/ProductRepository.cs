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

    public async Task<IReadOnlyList<Product>> GetAllProductsAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Products
            .AsNoTracking()
            .ToListAsync(cancellationToken);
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

    public async Task<ExportStatus?> RequestExportProcessingAsync(
        Guid exportId,
        CancellationToken cancellationToken = default)
    {
        var updatedCount = await dbContext.ExportRequests
            .Where(request =>
                request.ExportId == exportId &&
                (request.ExportStatus == ExportStatus.Requested ||
                 request.ExportStatus == ExportStatus.Queued ||
                 request.ExportStatus == ExportStatus.Exported ||
                 request.ExportStatus == ExportStatus.Error))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(request => request.ExportStatus, ExportStatus.Processing)
                    .SetProperty(request => request.BlobName, string.Empty)
                    .SetProperty(request => request.ExportInitiatedAt, (DateTimeOffset?)null)
                    .SetProperty(request => request.ExportClaimToken, (Guid?)null),
                cancellationToken);

        if (updatedCount > 0)
        {
            return ExportStatus.Processing;
        }

        return await dbContext.ExportRequests
            .AsNoTracking()
            .Where(request => request.ExportId == exportId)
            .Select(request => (ExportStatus?)request.ExportStatus)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ExportClaim>> ClaimProcessingExportsAsync(
        int batchSize,
        DateTimeOffset initiatedAt,
        CancellationToken cancellationToken = default)
    {
        if (batchSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(batchSize), "Batch size must be greater than zero.");
        }

        var candidates = await dbContext.ExportRequests
            .AsNoTracking()
            .Where(request => request.ExportStatus == ExportStatus.Processing)
            .OrderBy(request => request.RequestedTime)
            .ThenBy(request => request.ExportId)
            .Select(request => request.ExportId)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        var claimedExports = new List<ExportClaim>(candidates.Count);
        foreach (var exportId in candidates)
        {
            var claimToken = Guid.NewGuid();
            var claimed = await dbContext.ExportRequests
                .Where(request =>
                    request.ExportId == exportId &&
                    request.ExportStatus == ExportStatus.Processing)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(request => request.ExportStatus, ExportStatus.ExportInitiated)
                        .SetProperty(request => request.ExportInitiatedAt, initiatedAt)
                        .SetProperty(request => request.ExportClaimToken, (Guid?)claimToken),
                    cancellationToken);

            if (claimed == 1)
            {
                claimedExports.Add(new ExportClaim(exportId, claimToken));
            }
        }

        return claimedExports;
    }

    public async Task<bool> RenewExportClaimAsync(
        Guid exportId,
        Guid claimToken,
        DateTimeOffset renewedAt,
        CancellationToken cancellationToken = default)
    {
        var renewed = await dbContext.ExportRequests
            .Where(request =>
                request.ExportId == exportId &&
                request.ExportStatus == ExportStatus.ExportInitiated &&
                request.ExportClaimToken == claimToken)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(request => request.ExportInitiatedAt, renewedAt),
                cancellationToken);

        return renewed == 1;
    }

    public Task<int> RequeueStaleExportsAsync(
        DateTimeOffset initiatedBefore,
        CancellationToken cancellationToken = default) =>
        dbContext.ExportRequests
            .Where(request =>
                request.ExportStatus == ExportStatus.ExportInitiated &&
                request.ExportInitiatedAt < initiatedBefore)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(request => request.ExportStatus, ExportStatus.Processing)
                    .SetProperty(request => request.ExportInitiatedAt, (DateTimeOffset?)null)
                    .SetProperty(request => request.ExportClaimToken, (Guid?)null),
                cancellationToken);

    public Task ReleaseExportClaimAsync(
        Guid exportId,
        Guid claimToken,
        CancellationToken cancellationToken = default) =>
        dbContext.ExportRequests
            .Where(request =>
                request.ExportId == exportId &&
                request.ExportStatus == ExportStatus.ExportInitiated &&
                request.ExportClaimToken == claimToken)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(request => request.ExportStatus, ExportStatus.Processing)
                    .SetProperty(request => request.ExportInitiatedAt, (DateTimeOffset?)null)
                    .SetProperty(request => request.ExportClaimToken, (Guid?)null),
                cancellationToken);
}