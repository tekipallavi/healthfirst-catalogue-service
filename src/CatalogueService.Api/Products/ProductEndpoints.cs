using CatalogueService.Application.Products;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CatalogueService.Api.Products;

public static class ProductEndpoints
{
    private static readonly string[] SortFields = ["name", "price", "status", "createdAt"];
    private static readonly string[] SortOrders = ["asc", "desc"];
    public static RouteGroupBuilder MapProducts(this RouteGroupBuilder api)
    {
        var products = api.MapGroup("/products").WithTags("Products");

        products.MapGet("", async Task<Results<Ok<IReadOnlyList<ProductResponse>>, ValidationProblem>> (
            string? search,
            string? sortBy,
            string? sortOrder,
            IProductService productService,
            CancellationToken cancellationToken) =>
        {
            search = string.IsNullOrWhiteSpace(search) ? "" : search.Trim();
            sortBy = string.IsNullOrWhiteSpace(sortBy) ? "createdAt" : SortFields.FirstOrDefault(field => string.Equals(sortBy.Trim(), field, StringComparison.OrdinalIgnoreCase));
            sortOrder = string.IsNullOrWhiteSpace(sortOrder) ? "asc" : SortOrders.FirstOrDefault(order => string.Equals(sortOrder.Trim(), order, StringComparison.OrdinalIgnoreCase));

            if (sortBy is null || sortOrder is null)
            {
                var errors = new Dictionary<string, string[]>();
                if (sortBy is null)
                {
                    errors["sortBy"] = ["SortBy should have only Name, Price, CreatedAt"];
                }
                if (sortOrder is null)
                {
                    errors["sortOrder"] = ["SortBy should have only asc or desc"];
                }
                return TypedResults.ValidationProblem(errors);
            }
            var result = await productService.GetAllAsync(search, sortBy, sortOrder, cancellationToken);
            return TypedResults.Ok<IReadOnlyList<ProductResponse>>(result.Select(ToResponse).ToArray());
        })
        .WithName("GetProducts")
        .WithSummary("Get all products")
        .WithDescription("Returns all products, ordered by name.")
        .Produces<IReadOnlyList<ProductResponse>>(StatusCodes.Status200OK)
        .ProducesValidationProblem();

        products.MapGet("/{id:guid}", async Task<Results<Ok<ProductResponse>, NotFound>> (
            Guid id,
            IProductService productService,
            CancellationToken cancellationToken) =>
        {
            var product = await productService.GetByIdAsync(id, cancellationToken);
            return product is null
                ? TypedResults.NotFound()
                : TypedResults.Ok(ToResponse(product));
        })
        .WithName("GetProductById")
        .WithSummary("Get a product by ID")
        .WithDescription("Returns one product and its associated images, or 404 if no product has the supplied ID.")
        .Produces<ProductResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        products.MapPost("", async Task<Created<ProductResponse>> (
            CreateProductRequest request,
            IProductService productService,
            ILoggerFactory loggerFactory,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateProductCommand(
                request.Name,
                request.Description,
                request.Price,
                request.Status,
                request.Quantity);
            var product = await productService.CreateAsync(command, cancellationToken);
            var response = ToResponse(product);

            var logger = loggerFactory.CreateLogger("CatalogueService.Api.Products");
            logger.LogInformation("Created product {ProductId}", response.Id);
            return TypedResults.Created($"/api/products/{response.Id}", response);
        })
        .WithName("CreateProduct")
        .WithSummary("Create a product")
        .WithDescription("Creates a product and returns its details.")
        .Produces<ProductResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        products.MapGet("/products-count", async Task<int> (IProductService productService, CancellationToken cancellationToken) =>
        {
            var count = await productService.GetProductsCount(cancellationToken);
            return count;
        })
        .WithName("ProductsCount")
        .WithDescription("Get totla products count")
        .Produces(StatusCodes.Status200OK);

        products.MapGet("/{blobName}/file", async Task<Results<FileStreamHttpResult, NotFound>> (
            string blobName,
            IBlobStorage blobStorage,
            CancellationToken cancellationToken) =>
        {
            var result = await blobStorage.DownloadFileAsync(blobName, cancellationToken);
            return result is null
                ? TypedResults.NotFound()
                : TypedResults.File(result.FileStream, result.ApplicationType);
        });

        products.MapPost("{productId}/addimage", async Task<Results<Created<string>, BadRequest>> (Guid productId, IFormFile image,
        IProductService productService, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
        {
            var logger = loggerFactory.CreateLogger("CatalogueService.Api.Products");
            logger.LogInformation(
                "Image upload received for product {ProductId}, size {FileSize} bytes",
                productId,
                image?.Length ?? 0);

            if (image is null || image.Length == 0)
            {
                logger.LogWarning("Image upload for product {ProductId} was empty", productId);
                return TypedResults.BadRequest();
            }
            var blobName = $"{Guid.NewGuid()}{Path.GetExtension(image.FileName)}";
            var command = new CreateImageCommand(
                productId,
                blobName,
                image.FileName,
                image.ContentType,
                image.Length,
                false
                );
            using var imageStream = image.OpenReadStream();
            await productService.AddImageAsync(imageStream, command, cancellationToken);
            logger.LogInformation(
                "Image upload completed for product {ProductId} as blob {BlobName}",
                productId,
                blobName);
            return TypedResults.Created($"/api/products/{productId}/addimage", blobName);
        })
     .WithName("AddImageToProduct")
     .WithDescription("Add image to product")
     .DisableAntiforgery()
     .Produces<Guid>(StatusCodes.Status201Created)
     .Produces(StatusCodes.Status400BadRequest)
     .ProducesValidationProblem();

        products.MapDelete("/{blobName}/delete-file", async Task<Results<Ok, NotFound>> (string blobName, IProductService productService, CancellationToken cancellationToken) =>
        {
            var result = await productService.DeleteImageAsync(blobName, cancellationToken);
            return result is not null ? TypedResults.Ok() : TypedResults.NotFound();
        })
        .WithName("DeleteImageFromProduct")
        .WithDescription("Delete image from product")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        products.MapPut("/{fileId}/{oldBlobName}/update-file", async Task<Results<Ok, BadRequest, NotFound>> (string fileId, string oldBlobName, IFormFile file, IProductService productService, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
        {
            var logger = loggerFactory.CreateLogger("CatalogueService.Api.Products");

            if (file is null || file.Length == 0)
            {
                return TypedResults.BadRequest();
            }

            var blobName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
            var fileStream = file.OpenReadStream();
            
            var response = await productService.UpdateImageAsync(fileId, oldBlobName, fileStream, new UpdateImageCommand(
                blobName,
                file.FileName,
                file.ContentType,
                file.Length,
                null
            ), cancellationToken);

            if(!response)
            {
                return TypedResults.NotFound();
            }
            return TypedResults.Ok();
        })
        .WithName("UpdateImageFromProduct")
        .WithDescription("Update image from product")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound)
        .DisableAntiforgery();
        return api;
    }


    private static ProductResponse ToResponse(ProductDto product) =>
        new(
            product.Id,
            product.Name,
            product.Description,
            product.Price,
            product.Quantity,
            product.Status,
            product.CreatedAt,
            product.Images.Select(image => new ProductImageResponse(
                image.Id,
                image.BlobName,
                image.OriginalFileName,
                image.ContentType,
                image.FileSize,
                image.IsPrimary,
                image.CreatedAt)).ToArray());
}
