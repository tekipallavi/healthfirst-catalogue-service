namespace CatalogueService.Domain;

public class ProductImage
{

    private ProductImage()
    {
    }

    public ProductImage(Guid productId, string blobName, string? originalName, string contentType, long fileSize, bool? isprimary)
    {
        ProductId = productId;
        BlobName = blobName;
        originalFileName = originalName;
        ContentType = contentType;
        FileSize = fileSize;
        isPrimary = isprimary ?? false;
        createdAt = DateTime.UtcNow;
    }

    public int id { get; set; }
    public Guid ProductId { get; private set; }

    public string BlobName { get; private set; } = string.Empty;

    public string? originalFileName { get; private set; }

    public string ContentType { get; private set; } = string.Empty;

    public long FileSize { get; private set; } = 0;

    public bool isPrimary { get; private set; } = false;

    public DateTime createdAt { get; private set; } = DateTime.UtcNow;

    public Product Product {get;set;} = null!;
}
