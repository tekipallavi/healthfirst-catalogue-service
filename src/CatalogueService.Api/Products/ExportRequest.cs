using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace CatalogueService.Api.Products;

/// <summary>Information supplied to start an offline product export.</summary>
public sealed record ExportRequest
{
    [Required]
    public required string ExportType { get; init; }

    public string? SearchTerm { get; init; }
}

/// <summary>Identifier returned after an offline export request is saved.</summary>
public sealed record ExportRequestResponse(
    [property: JsonPropertyName("exportID")] Guid ExportID);