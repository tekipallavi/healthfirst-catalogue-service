namespace CatalogueService.Application.Products;

public sealed record CreateExportRequestCommand(string ExportType, string? SearchTerm);
