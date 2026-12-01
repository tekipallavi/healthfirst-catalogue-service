namespace CatalogueService.Domain;

public class ProductImage
{
    public int id { get; set; }
    public Guid ProductId { get; private set; }

    public string BlobName { get; private set; } = string.Empty;

    public string? originalFileName { get; private set; }

    public string ContentType { get; private set; } = string.Empty;

    public long FileSize { get; private set; } = 0;

    public bool isPrimary { get; private set; } = false;

    public DateTime createdAt { get; private set; } = DateTime.UtcNow;
}
