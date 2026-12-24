using System.Runtime.ExceptionServices;
using CatalogueService.Domain;
using OfficeOpenXml;

namespace CatalogueService.Application.Products;


public sealed class ProductService(
    IProductRepository productRepository,
    IBlobStorage blobStorage,
    IExportQueuePublisher exportQueuePublisher) : IProductService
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
        var productImageDeleted = await productRepository.DeleteProductFileAsync(blobName, cancellationToken);
        var blobDeleted = false;
        if (productImageDeleted)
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


    public async Task<Stream> ExportProducts(CancellationToken cancellationToken = default)
    {
        var products = await productRepository.GetAllProductsAsync(cancellationToken);

        using var package = new ExcelPackage();
        var sheet = package.Workbook.Worksheets.Add("ExportedProducts");
        var headers = typeof(Product).GetProperties().Where(c => c.Name != "Images").Select(c => c.Name).ToArray();
        var index = 1;
        foreach (var h in headers)
        {
            sheet.Cells[1, index].Value = h;
            index++;
        }
        var row = 2;
        foreach (var product in products)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sheet.Cells[row, 1].Value = product.Id;
            sheet.Cells[row, 2].Value = product.Name;
            sheet.Cells[row, 3].Value = product.Description;
            sheet.Cells[row, 4].Value = product.Price;
            sheet.Cells[row, 5].Value = product.Quantity;
            sheet.Cells[row, 6].Value = product.Status.ToString();
            sheet.Cells[row, 7].Value = product.CreatedAt;

            row++;
        }
        var exportStream = new MemoryStream();
        await package.SaveAsAsync(exportStream, cancellationToken);
        exportStream.Position = 0;

        return exportStream;
    }

    public async Task<Guid> ExportProductsOffline(
        CreateExportRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        var exportRequest = new ExportRequestEntry(command.ExportType, command.SearchTerm);
        await productRepository.AddExportRequestAsync(exportRequest, cancellationToken);
        try
        {
            await exportQueuePublisher.PublishExportRequestedAsync(
                new ExportRequestedMessage(
                    exportRequest.ExportId,
                    exportRequest.ExportType,
                    exportRequest.SearchTerm),
                cancellationToken);
        }
        catch (Exception publishException)
        {
            try
            {
                exportRequest.MarkError();
                await productRepository.UpdateExportRequestAsync(exportRequest, CancellationToken.None);
            }
            catch (Exception statusException)
            {
                throw new AggregateException(
                    $"Publishing export request '{exportRequest.ExportId}' failed and its error status could not be saved.",
                    publishException,
                    statusException);
            }

            throw;
        }

        return exportRequest.ExportId;
    }

    public async Task<ExportRequestStatusDto?> RequestExportProcessingAsync(
        Guid exportId,
        CancellationToken cancellationToken = default)
    {
        var status = await productRepository.RequestExportProcessingAsync(exportId, cancellationToken);
        if (status is null)
        {
            return null;
        }

        return await GetExportStatusAsync(exportId, cancellationToken);
    }

    public async Task<ExportRequestStatusDto?> GetExportStatusAsync(
        Guid exportId,
        CancellationToken cancellationToken = default)
    {
        var exportRequest = await productRepository.GetExportRequestAsync(exportId, cancellationToken);
        return exportRequest is null ? null : ToExportRequestStatusDto(exportRequest);
    }

    public async Task ProcessExportAsync(
        Guid exportId,
        Guid claimToken,
        CancellationToken cancellationToken = default)
    {
        var exportRequest = await productRepository.GetExportRequestAsync(exportId, cancellationToken)
            ?? throw new InvalidOperationException($"Export request '{exportId}' no longer exists.");

        if (exportRequest.ExportStatus != ExportStatus.ExportInitiated ||
            exportRequest.ExportClaimToken != claimToken)
        {
            throw new InvalidOperationException(
                $"Export request '{exportId}' is in status '{exportRequest.ExportStatus}' and cannot be processed.");
        }

        string? blobName = null;
        try
        {
            await using var exportStream = await ExportProducts(cancellationToken);
            blobName = await blobStorage.UploadFileAsync(
                exportStream,
                $"export_{exportId:N}_{claimToken:N}.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                cancellationToken);

            exportRequest.MarkExported(blobName);
            await productRepository.UpdateExportRequestAsync(exportRequest, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (blobName is not null)
            {
                try
                {
                    await blobStorage.DeleteFileAsync(blobName, CancellationToken.None);
                }
                catch (Exception cleanupException)
                {
                    throw new AggregateException(
                        $"Export was cancelled and uploaded blob '{blobName}' could not be removed.",
                        cleanupException);
                }
            }

            throw;
        }
        catch (Exception exportException)
        {
            Exception failure = exportException;
            if (blobName is not null)
            {
                try
                {
                    await blobStorage.DeleteFileAsync(blobName, CancellationToken.None);
                }
                catch (Exception cleanupException)
                {
                    failure = new AggregateException(
                        $"Export failed and uploaded blob '{blobName}' could not be removed.",
                        exportException,
                        cleanupException);
                }
            }

            try
            {
                exportRequest.MarkError();
                await productRepository.UpdateExportRequestAsync(exportRequest, CancellationToken.None);
            }
            catch (Exception statusException)
            {
                throw new AggregateException(
                    $"Export '{exportId}' failed and its error status could not be saved.",
                    failure,
                    statusException);
            }

            if (!ReferenceEquals(failure, exportException))
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }

            throw;
        }
    }

    private static ExportRequestStatusDto ToExportRequestStatusDto(ExportRequestEntry exportRequest) =>
        new(
            exportRequest.ExportId,
            exportRequest.ExportStatus,
            exportRequest.ExportStatus == ExportStatus.Exported ? exportRequest.BlobName : null);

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
