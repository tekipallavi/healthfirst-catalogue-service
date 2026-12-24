using Azure.Messaging.ServiceBus;
using Azure.Storage.Blobs;
using CatalogueService.Application.Products;
using CatalogueService.Infrastructure.BackgroundJobs;
using CatalogueService.Infrastructure.Messaging;
using CatalogueService.Infrastructure.Persistence;
using CatalogueService.Infrastructure.Repositories;
using CatalogueService.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogueService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        string blobStorageConnectionString,
        string productContainerName,
        string serviceBusConnectionString,
        string serviceBusQueueName)
    {
        services.AddDbContext<CatalogueDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IBlobStorage, AzureBlobStorage>();
        services.AddSingleton(new BlobContainerClient(blobStorageConnectionString, productContainerName));
        services.AddSingleton(_ => new ServiceBusClient(serviceBusConnectionString));
        services.AddSingleton(provider =>
            provider.GetRequiredService<ServiceBusClient>().CreateSender(serviceBusQueueName));
        services.AddSingleton<IExportQueuePublisher, AzureServiceBusExportQueuePublisher>();
        services.AddHostedService<ExportProcessingWorker>();

        return services;
    }
}