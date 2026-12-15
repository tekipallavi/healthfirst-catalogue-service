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
        return app;
    }
}