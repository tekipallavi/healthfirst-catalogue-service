using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CatalogueService.Domain;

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

/// <summary>Current processing state and download metadata for an export request.</summary>
public sealed record ExportRequestStatusResponse(
    [property: JsonPropertyName("exportID")] Guid ExportID,
    ExportStatus Status,
    string? BlobName);