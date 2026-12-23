using Azure.Messaging.ServiceBus;
using CatalogueService.Application.Products;

namespace CatalogueService.Infrastructure.Messaging;

public sealed class AzureServiceBusExportQueuePublisher(ServiceBusSender sender) : IExportQueuePublisher
{
    public Task PublishExportRequestedAsync(
        ExportRequestedMessage message,
        CancellationToken cancellationToken = default)
    {
        var serviceBusMessage = new ServiceBusMessage(BinaryData.FromObjectAsJson(message))
        {
            MessageId = message.ExportId.ToString("N"),
            Subject = "ExportRequested",
            ContentType = "application/json"
        };

        return sender.SendMessageAsync(serviceBusMessage, cancellationToken);
    }
}
