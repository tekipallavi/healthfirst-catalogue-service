using CatalogueService.Application.Products;
using CatalogueService.Domain;

namespace CatalogueService.UnitTests;

public sealed class ProductServiceTests
{
    [Fact]
    public async Task GetByIdAsync_ReturnsAssociatedImageMetadata()
    {
        var product = new Product("Product", "Description", 10m);
        product.Images.Add(new ProductImage(
            product.Id,
            "image.png",
            "original.png",
            "image/png",
            123,
            true));
        var service = new ProductService(
            new StubProductRepository(product: product),
            new StubBlobStorage(),
            new StubExportQueuePublisher());

        var result = await service.GetByIdAsync(product.Id);

        Assert.NotNull(result);
        var image = Assert.Single(result.Images);
        Assert.Equal("image.png", image.BlobName);
        Assert.Equal("original.png", image.OriginalFileName);
        Assert.Equal("image/png", image.ContentType);
        Assert.Equal(123, image.FileSize);
        Assert.True(image.IsPrimary);
    }

    [Fact]
    public async Task AddImageAsync_WhenSavingMetadataFails_DeletesBlobAndRethrowsFailure()
    {
        var persistenceException = new InvalidOperationException("Database save failed.");
        var blobStorage = new StubBlobStorage();
        var service = new ProductService(
            new StubProductRepository(persistenceException),
            blobStorage,
            new StubExportQueuePublisher());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.AddImageAsync(Stream.Null, CreateCommand()));

        Assert.Same(persistenceException, exception);
        Assert.Equal("image.png", blobStorage.DeletedBlobName);
    }

    [Fact]
    public async Task AddImageAsync_WhenBlobCleanupAlsoFails_ReportsBothFailures()
    {
        var persistenceException = new InvalidOperationException("Database save failed.");
        var cleanupException = new IOException("Blob deletion failed.");
        var blobStorage = new StubBlobStorage { DeleteException = cleanupException };
        var service = new ProductService(
            new StubProductRepository(persistenceException),
            blobStorage,
            new StubExportQueuePublisher());

        var exception = await Assert.ThrowsAsync<AggregateException>(
            () => service.AddImageAsync(Stream.Null, CreateCommand()));

        Assert.Contains(persistenceException, exception.InnerExceptions);
        Assert.Contains(cleanupException, exception.InnerExceptions);
    }

    [Fact]
    public async Task ExportProductsOfflineAsync_SavesRequestAndReturnsItsId()
    {
        var operationOrder = new List<string>();
        var repository = new StubProductRepository(operationOrder: operationOrder);
        var publisher = new StubExportQueuePublisher(operationOrder);
        var service = new ProductService(repository, new StubBlobStorage(), publisher);

        var exportId = await service.ExportProductsOffline(
            new CreateExportRequestCommand("products", "laptop"));

        Assert.NotEqual(Guid.Empty, exportId);
        Assert.Equal(new[] { "publish", "save" }, operationOrder);
        Assert.Equal(
            new ExportRequestedMessage(exportId, "products", "laptop"),
            publisher.PublishedMessage);
        Assert.Equal(exportId, repository.SavedExportRequest?.ExportId);
        Assert.Equal("products", repository.SavedExportRequest?.ExportType);
        Assert.Equal("laptop", repository.SavedExportRequest?.SearchTerm);
        Assert.Equal(ExportStatus.Requested, repository.SavedExportRequest?.ExportStatus);
        Assert.InRange(
            repository.SavedExportRequest!.RequestedTime,
            DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task ExportProductsOfflineAsync_WhenQueuePublishFails_DoesNotSaveRequest()
    {
        var publishException = new InvalidOperationException("Queue send failed.");
        var operationOrder = new List<string>();
        var repository = new StubProductRepository(operationOrder: operationOrder);
        var publisher = new StubExportQueuePublisher(operationOrder, publishException);
        var service = new ProductService(repository, new StubBlobStorage(), publisher);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ExportProductsOffline(new CreateExportRequestCommand("products", null)));

        Assert.Same(publishException, exception);
        Assert.Null(repository.SavedExportRequest);
        Assert.Equal(new[] { "publish" }, operationOrder);
    }

    [Fact]
    public async Task ExportProductsOfflineAsync_WhenSavingFails_PropagatesFailureAfterPublishing()
    {
        var saveException = new InvalidOperationException("Database save failed.");
        var operationOrder = new List<string>();
        var repository = new StubProductRepository(
            addExportRequestException: saveException,
            operationOrder: operationOrder);
        var publisher = new StubExportQueuePublisher(operationOrder);
        var service = new ProductService(repository, new StubBlobStorage(), publisher);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ExportProductsOffline(new CreateExportRequestCommand("products", null)));

        Assert.Same(saveException, exception);
        Assert.NotNull(publisher.PublishedMessage);
        Assert.Equal(new[] { "publish", "save" }, operationOrder);
    }

    [Fact]
    public async Task SaveExportFileAsync_UploadsExportAndUpdatesRequest()
    {
        var repository = new StubProductRepository();
        var request = new ExportRequestEntry("products", null);
        await repository.AddExportRequestAsync(request);
        var blobStorage = new StubBlobStorage();
        var service = new ProductService(repository, blobStorage, new StubExportQueuePublisher());

        var saved = await service.SaveExportFileAsync(request.ExportId);

        Assert.True(saved);
        Assert.Equal($"export_{request.ExportId:N}.xlsx", blobStorage.UploadedBlobName);
        Assert.Equal(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            blobStorage.UploadedContentType);
        Assert.Equal(blobStorage.UploadedBlobName, request.BlobName);
        Assert.Equal(ExportStatus.Exported, request.ExportStatus);
    }

    [Fact]
    public async Task SaveExportFileAsync_WhenRequestDoesNotExist_ReturnsFalse()
    {
        var blobStorage = new StubBlobStorage();
        var service = new ProductService(
            new StubProductRepository(),
            blobStorage,
            new StubExportQueuePublisher());

        var saved = await service.SaveExportFileAsync(Guid.NewGuid());

        Assert.False(saved);
        Assert.Null(blobStorage.UploadedBlobName);
    }

    private static CreateImageCommand CreateCommand() =>
        new(Guid.NewGuid(), "image.png", "original.png", "image/png", 1, false);

    private sealed class StubProductRepository(
        Exception? addImageException = null,
        Product? product = null,
        Exception? addExportRequestException = null,
        List<string>? operationOrder = null) : IProductRepository
    {
        public ExportRequestEntry? SavedExportRequest { get; private set; }

        public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(product);

        public Task<IReadOnlyList<Product>> GetAllAsync(
            string search,
            string sortBy,
            string sortOrder,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Product>>([]);

        public Task<IReadOnlyList<Product>> GetAllProductsAsync() =>
            Task.FromResult<IReadOnlyList<Product>>([]);

        public Task AddAsync(Product product, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddImageAsync(ProductImage productImage, CancellationToken cancellationToken = default) =>
            addImageException is null ? Task.CompletedTask : Task.FromException(addImageException);

        public Task<bool> DeleteProductFileAsync(string blobName, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> UpdateFileDataAsync(
            string fileId,
            UpdateImageCommand command,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<int> GetProductsCountAsync() => Task.FromResult(0);

        public Task AddExportRequestAsync(
            ExportRequestEntry exportRequest,
            CancellationToken cancellationToken = default)
        {
            operationOrder?.Add("save");
            if (addExportRequestException is not null)
            {
                return Task.FromException(addExportRequestException);
            }

            SavedExportRequest = exportRequest;
            return Task.CompletedTask;
        }

        public Task<ExportRequestEntry?> GetExportRequestAsync(
            Guid exportId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                SavedExportRequest?.ExportId == exportId ? SavedExportRequest : null);

        public Task UpdateExportRequestAsync(
            ExportRequestEntry exportRequest,
            CancellationToken cancellationToken = default)
        {
            SavedExportRequest = exportRequest;
            return Task.CompletedTask;
        }
    }

    private sealed class StubExportQueuePublisher(
        List<string>? operationOrder = null,
        Exception? publishException = null) : IExportQueuePublisher
    {
        public ExportRequestedMessage? PublishedMessage { get; private set; }

        public Task PublishExportRequestedAsync(
            ExportRequestedMessage message,
            CancellationToken cancellationToken = default)
        {
            operationOrder?.Add("publish");
            PublishedMessage = message;
            return publishException is null
                ? Task.CompletedTask
                : Task.FromException(publishException);
        }
    }

    private sealed class StubBlobStorage : IBlobStorage
    {
        public string? DeletedBlobName { get; private set; }
        public Exception? DeleteException { get; init; }
        public string? UploadedBlobName { get; private set; }
        public string? UploadedContentType { get; private set; }

        public Task<string> UploadFileAsync(
            Stream fileStream,
            string blobName,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            UploadedBlobName = blobName;
            UploadedContentType = contentType;
            return Task.FromResult(blobName);
        }

        public Task<FileDto> DownloadFileAsync(string fileName, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> DeleteFileAsync(string blobName, CancellationToken cancellationToken = default)
        {
            DeletedBlobName = blobName;
            return DeleteException is null
                ? Task.FromResult(true)
                : Task.FromException<bool>(DeleteException);
        }

        public Task CheckConnectionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
