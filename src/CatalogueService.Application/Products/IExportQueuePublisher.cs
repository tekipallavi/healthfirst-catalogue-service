namespace CatalogueService.Application.Products;

public interface IExportQueuePublisher
{
    Task PublishExportRequestedAsync(
        ExportRequestedMessage message,
        CancellationToken cancellationToken = default);
}
