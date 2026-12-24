using System.Text.Json.Serialization;
using CatalogueService.Api.Products;
using CatalogueService.Application.Products;
using CatalogueService.Infrastructure;
using CatalogueService.Infrastructure.BackgroundJobs;
using CatalogueService.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddOptions<ExportProcessingOptions>()
    .Bind(builder.Configuration.GetSection(ExportProcessingOptions.SectionName))
    .Validate(
        options => options.PollingIntervalSeconds > 0 &&
                   options.PollingIntervalSeconds <= 3600 &&
                   options.MaxConcurrentExports is > 0 and <= 64 &&
                   options.StaleExportTimeoutMinutes is >= 3 and <= 10080,
        "ExportProcessing settings are outside their supported ranges.")
    .ValidateOnStart();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

if (builder.Environment.IsDevelopment())
{
    var frontendOrigin = builder.Configuration["Cors:FrontendOrigin"]
        ?? throw new InvalidOperationException(
            "CORS frontend origin is missing. Configure Cors:FrontendOrigin for development.");

    builder.Services.AddCors(options =>
        options.AddPolicy("ReactFrontend", policy =>
            policy.WithOrigins(frontendOrigin)
                .AllowAnyHeader()
                .AllowAnyMethod()));
}

builder.Services.AddScoped<IProductService, ProductService>();
var connectionString = builder.Configuration.GetConnectionString("Catalogue")
    ?? throw new InvalidOperationException(
        "Connection string 'Catalogue' is missing. Configure it before starting the API.");
var blobStorageConnectionString = builder.Configuration.GetConnectionString("BlobStorage")
    ?? throw new InvalidOperationException(
        "Connection string 'BlobStorage' is missing. Configure it before starting the API.");
var productContainerName = builder.Configuration.GetConnectionString("ProductContainerName")
    ?? throw new InvalidOperationException(
        "Product container name is missing. Configure it before starting the API.");
var serviceBusConnectionString = builder.Configuration.GetConnectionString("ServiceBus")
    ?? throw new InvalidOperationException(
        "Connection string 'ServiceBus' is missing. Configure it before starting the API.");
var serviceBusQueueName = builder.Configuration["ExportQueueName"]
    ?? throw new InvalidOperationException(
        "Service Bus queue name is missing. Configure ServiceBus:QueueName before starting the API.");
builder.Services.AddInfrastructure(
    connectionString,
    blobStorageConnectionString,
    productContainerName,
    serviceBusConnectionString,
    serviceBusQueueName);
builder.Services.AddHealthChecks().AddDbContextCheck<CatalogueDbContext>();

var app = builder.Build();

app.Use(async (context, next) =>
{
    var logger = context.RequestServices
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("CatalogueService.Api.Requests");
    var traceId = context.TraceIdentifier;

    logger.LogInformation(
        "HTTP {Method} {Path} started. TraceId: {TraceId}",
        context.Request.Method,
        context.Request.Path,
        traceId);

    try
    {
        await next(context);
    }
    finally
    {
        logger.LogInformation(
            "HTTP {Method} {Path} returned {StatusCode}. TraceId: {TraceId}",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            traceId);
    }
});

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseCors("ReactFrontend");
    app.MapOpenApi();
}

if (!app.Environment.IsDevelopment())
{

    app.UseHttpsRedirection();
}

//register routes
var api = app.MapGroup("/api");
api.MapProducts();
api.MapExport();
if (app.Environment.IsDevelopment())
{
    api.SeedProductDetails();
}

//register health check
app.MapHealthChecks("/health/dbcheck");
app.MapGet("/health/blob", async (IBlobStorage blobStorage, CancellationToken cancellationToken) =>
{
    try
    {
        await blobStorage.CheckConnectionAsync(cancellationToken);
        return Results.Ok(new { status = "Healthy", service = "Azure Blob Storage" });
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch
    {
        return Results.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "Azure Blob Storage is unavailable");
    }
});

app.Logger.LogInformation(
    "Catalogue API starting in {EnvironmentName}; use GET /health/blob to check Azure Blob Storage",
    app.Environment.EnvironmentName);

app.Run();
