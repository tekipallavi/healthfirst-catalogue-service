namespace CatalogueService.Application.Products;

public interface IBlobStorage
{
    Task<string> UploadFileAsync(Stream fileStream, string blobName, string contentType, CancellationToken cancellationToken = default);

    Task<FileDto> DownloadFileAsync(string fileName, CancellationToken cancellationToken = default);

    Task<bool> DeleteFileAsync(string blobName, CancellationToken cancellationToken = default);
    Task CheckConnectionAsync(CancellationToken cancellationToken = default);
}