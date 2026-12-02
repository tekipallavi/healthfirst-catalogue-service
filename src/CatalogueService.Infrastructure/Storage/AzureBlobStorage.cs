using CatalogueService.Application.Products;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;

namespace CatalogueService.Infrastructure.Storage;

public class AzureBlobStorage(
    BlobContainerClient containerClient,
    ILogger<AzureBlobStorage> logger) : IBlobStorage
{
    public async Task<string> UploadFileAsync(Stream fileStream, string blobName, string contentType, CancellationToken cancellationToken = default)
    {
        var blob = containerClient.GetBlobClient(blobName);
        var options = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
        };

        logger.LogInformation(
            "Uploading blob {BlobName} to container {ContainerName}",
            blobName,
            containerClient.Name);

        try
        {
            await blob.UploadAsync(fileStream, options, cancellationToken);
            logger.LogInformation(
                "Uploaded blob {BlobName} to container {ContainerName} on {BlobHost}",
                blob.Name,
                containerClient.Name,
                containerClient.Uri.Host);
            return blob.Name;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Upload of blob {BlobName} to container {ContainerName} was canceled",
                blobName,
                containerClient.Name);
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Upload of blob {BlobName} to container {ContainerName} failed",
                blobName,
                containerClient.Name);
            throw;
        }
    }

    public async Task CheckConnectionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await containerClient.GetPropertiesAsync(cancellationToken: cancellationToken);
            logger.LogInformation(
                "Azure Blob container {ContainerName} is reachable",
                containerClient.Name);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Azure Blob connectivity check for {ContainerName} was canceled",
                containerClient.Name);
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Azure Blob container {ContainerName} is not reachable",
                containerClient.Name);
            throw;
        }
    }
}