using CatalogueService.Application.Products;
using CatalogueService.Infrastructure.Persistence;
using CatalogueService.Infrastructure.Repositories;
using CatalogueService.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Azure.Storage.Blobs;

namespace CatalogueService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, string blobStorageConnectionString, string productContainerName)
    {
        services.AddDbContext<CatalogueDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IBlobStorage, AzureBlobStorage>();
        services.AddSingleton(new BlobContainerClient(blobStorageConnectionString, productContainerName));

        return services;
    }
}