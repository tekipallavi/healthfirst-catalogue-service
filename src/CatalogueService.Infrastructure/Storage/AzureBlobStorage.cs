using CatalogueService.Application.Products;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;
using System.ComponentModel;
using System.Reflection.Metadata;
using Azure.Storage.Sas;
using Azure.Storage.Blobs.Specialized;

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
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            Conditions = new BlobRequestConditions { IfNoneMatch = new Azure.ETag("*") }
        };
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

    public async Task<FileDto> DownloadFileAsync(string blobName, CancellationToken cancellationToken = default)
    {
       var blobClient = containerClient.GetBlobClient(blobName);
       var response = await blobClient.DownloadStreamingAsync();
       return new FileDto(response.Value.Content, response.Value.Details.ContentType);    
    }

    public async Task<bool> DeleteFileAsync(string blobName, CancellationToken cancellationToken = default)
    {
        var blobClient = containerClient.GetBlobClient(blobName);
        var response = await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);
        if (response)
        {
            logger.LogInformation(
                "Deleted blob {BlobName} from container {ContainerName} on {BlobHost}",
                blobName,
                containerClient.Name,
                containerClient.Uri.Host);
        }
        else
        {
            logger.LogWarning(
                "Blob {BlobName} not found in container {ContainerName} on {BlobHost}",
                blobName,
                containerClient.Name,
                containerClient.Uri.Host);
        }
        return response;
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