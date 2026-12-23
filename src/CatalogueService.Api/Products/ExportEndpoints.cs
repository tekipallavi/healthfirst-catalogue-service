using CatalogueService.Application.Products;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CatalogueService.Api.Products;
public static class ExportEndpoints
{
    public static RouteGroupBuilder MapExport(this RouteGroupBuilder app)
    {
        var exportGroup = app.MapGroup("/export");

        exportGroup.MapGet("/", async Task<FileStreamHttpResult> (IProductService productService) =>
        {
            var stream = await productService.ExportProducts();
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

        exportGroup.MapPost("/{exportId:guid}/save-export-file", async Task<Results<Ok, NotFound>> (
            Guid exportId,
            IProductService productService,
            CancellationToken cancellationToken) =>
        {
            var saved = await productService.SaveExportFileAsync(exportId, cancellationToken);
            return saved ? TypedResults.Ok() : TypedResults.NotFound();
        })
        .WithName("SaveExportFile")
        .WithSummary("Export and Save the exported file")
        .WithDescription("Saves the exported file to the Blob Storage.")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
    
}