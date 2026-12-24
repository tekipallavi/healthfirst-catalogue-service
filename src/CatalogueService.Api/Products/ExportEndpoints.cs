using CatalogueService.Application.Products;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CatalogueService.Api.Products;
public static class ExportEndpoints
{
    public static RouteGroupBuilder MapExport(this RouteGroupBuilder app)
    {
        var exportGroup = app.MapGroup("/export");

        exportGroup.MapGet("/", async Task<FileStreamHttpResult> (
            IProductService productService,
            CancellationToken cancellationToken) =>
        {
            var stream = await productService.ExportProducts(cancellationToken);
            return TypedResults.File(
                stream,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "products.xlsx");
        })
        .WithName("ExportProducts")
        .WithSummary("Export products to Excel")
        .WithDescription("Exports all products to an Excel file.")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status500InternalServerError);

        exportGroup.MapPost("/export-offline", async Task<Ok<ExportRequestResponse>> (
            ExportRequest request,
            IProductService productService,
            CancellationToken cancellationToken) =>
        {
            var exportId = await productService.ExportProductsOffline(
                new CreateExportRequestCommand(request.ExportType, request.SearchTerm),
                cancellationToken);
            
            return TypedResults.Ok(new ExportRequestResponse(exportId));
        })
        .WithName("ExportProductsOffline")
        .WithSummary("Queue a product export request")
        .WithDescription("Saves an offline product export request and returns its UUID.")
        .Produces<ExportRequestResponse>(StatusCodes.Status200OK)
        .ProducesValidationProblem();

        exportGroup.MapPost("/{exportId:guid}/save-export-file", async Task<Results<Accepted<ExportRequestStatusResponse>, NotFound>> (
            Guid exportId,
            IProductService productService,
            CancellationToken cancellationToken) =>
        {
            var exportStatus = await productService.RequestExportProcessingAsync(exportId, cancellationToken);
            return exportStatus is null
                ? TypedResults.NotFound()
                : TypedResults.Accepted(
                    $"/api/export/{exportId}",
                    ToResponse(exportStatus));
        })
        .WithName("SaveExportFile")
        .WithSummary("Queue export file creation")
        .WithDescription("Marks an existing export request for background processing and returns immediately.")
        .Produces<ExportRequestStatusResponse>(StatusCodes.Status202Accepted)
        .Produces(StatusCodes.Status404NotFound);

        exportGroup.MapGet("/{exportId:guid}", async Task<Results<Ok<ExportRequestStatusResponse>, NotFound>> (
            Guid exportId,
            IProductService productService,
            CancellationToken cancellationToken) =>
        {
            var exportStatus = await productService.GetExportStatusAsync(exportId, cancellationToken);
            return exportStatus is null
                ? TypedResults.NotFound()
                : TypedResults.Ok(ToResponse(exportStatus));
        })
        .WithName("GetExportStatus")
        .WithSummary("Get export status")
        .WithDescription("Returns the latest status of an export request.")
        .Produces<ExportRequestStatusResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static ExportRequestStatusResponse ToResponse(ExportRequestStatusDto status) =>
        new(status.ExportId, status.Status, status.BlobName);
}