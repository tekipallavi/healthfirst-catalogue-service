using CatalogueService.Domain;
using Microsoft.EntityFrameworkCore;

namespace CatalogueService.Infrastructure.Persistence;


public sealed class CatalogueDbContext(DbContextOptions<CatalogueDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    public DbSet<ExportRequestEntry> ExportRequests => Set<ExportRequestEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<Product>();
        product.HasKey(x => x.Id);
        product.Property(x => x.Name).HasMaxLength(200).IsRequired();
        product.Property(x => x.Description).HasMaxLength(1000).IsRequired();
        product.Property(x => x.Price).HasPrecision(18, 2);
        product.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        product.Property(x => x.Quantity).IsRequired();
        product.Property(x => x.CreatedAt).IsRequired();
        product.HasIndex(x => x.Name);


        var productImage = modelBuilder.Entity<ProductImage>();
        productImage.HasKey(x => x.id);
        productImage.Property(x => x.ProductId).IsRequired();
        productImage.Property(x => x.BlobName).HasMaxLength(200).IsRequired();
        productImage.Property(x => x.originalFileName).HasMaxLength(200);
        productImage.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        productImage.Property(x => x.FileSize).IsRequired();
        productImage.Property(x => x.isPrimary).IsRequired();
        productImage.Property(x => x.createdAt).IsRequired();
        productImage.HasOne(x => x.Product).WithMany(x => x.Images).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);

        var exportRequest = modelBuilder.Entity<ExportRequestEntry>();
        exportRequest.ToTable("ExportRequestTable");
        exportRequest.HasKey(x => x.ExportId);
        exportRequest.Property(x => x.ExportType).IsRequired();
        exportRequest.Property(x => x.RequestedTime).IsRequired();
        exportRequest.Property(x => x.SearchTerm);
        exportRequest.Property(x => x.ExportStatus)
            .HasConversion(
                status => status.ToString().ToLowerInvariant(),
                status => Enum.Parse<ExportStatus>(status, ignoreCase: true))
            .HasMaxLength(20)
            .IsRequired();
        exportRequest.Property(x => x.ExportClaimToken).IsConcurrencyToken();
        exportRequest.HasIndex(x => new { x.ExportStatus, x.RequestedTime });
    }
}