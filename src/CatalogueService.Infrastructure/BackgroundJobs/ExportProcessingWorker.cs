using CatalogueService.Application.Products;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CatalogueService.Infrastructure.BackgroundJobs;

public sealed class ExportProcessingWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<ExportProcessingOptions> options,
    ILogger<ExportProcessingWorker> logger) : BackgroundService
{
    private readonly ExportProcessingOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var claimedCount = 0;
            try
            {
                claimedCount = await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "An error occurred while polling for export requests.");
            }

            if (claimedCount > 0)
            {
                continue;
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(_options.PollingIntervalSeconds),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ExportClaim> exportClaims;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IProductRepository>();
            var staleBefore = DateTimeOffset.UtcNow.AddMinutes(-_options.StaleExportTimeoutMinutes);
            var requeuedCount = await repository.RequeueStaleExportsAsync(staleBefore, cancellationToken);
            if (requeuedCount > 0)
            {
                logger.LogWarning(
                    "Requeued {ExportCount} export requests left active before {StaleBefore}.",
                    requeuedCount,
                    staleBefore);
            }

            exportClaims = await repository.ClaimProcessingExportsAsync(
                _options.MaxConcurrentExports,
                DateTimeOffset.UtcNow,
                cancellationToken);
        }

        await Task.WhenAll(exportClaims.Select(claim => ProcessExportAsync(claim, cancellationToken)));
        return exportClaims.Count;
    }

    private async Task ProcessExportAsync(ExportClaim claim, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var productService = scope.ServiceProvider.GetRequiredService<IProductService>();
        using var exportCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var exportTask = productService.ProcessExportAsync(
            claim.ExportId,
            claim.ClaimToken,
            exportCancellation.Token);

        try
        {
            var heartbeatInterval = TimeSpan.FromSeconds(_options.MaximumHeartbeatIntervalSeconds);
            while (!exportTask.IsCompleted)
            {
                var heartbeatDelay = Task.Delay(heartbeatInterval, cancellationToken);
                if (await Task.WhenAny(exportTask, heartbeatDelay) == exportTask)
                {
                    break;
                }

                await heartbeatDelay;
                if (exportTask.IsCompleted)
                {
                    break;
                }

                if (!await RenewClaimAsync(claim, cancellationToken))
                {
                    logger.LogWarning(
                        "Export request {ExportId} lost its worker claim; stopping this attempt.",
                        claim.ExportId);
                    exportCancellation.Cancel();
                    await ObserveStoppedExportAsync(exportTask, claim.ExportId);
                    return;
                }
            }

            await exportTask;
            logger.LogInformation("Export request {ExportId} completed.", claim.ExportId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            exportCancellation.Cancel();
            await ObserveStoppedExportAsync(exportTask, claim.ExportId);
            await ReleaseClaimAsync(claim);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Export request {ExportId} failed.", claim.ExportId);
            exportCancellation.Cancel();
            await ObserveStoppedExportAsync(exportTask, claim.ExportId);
            await ReleaseClaimAsync(claim);
        }
    }

    private async Task<bool> RenewClaimAsync(
        ExportClaim claim,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IProductRepository>();
        return await repository.RenewExportClaimAsync(
            claim.ExportId,
            claim.ClaimToken,
            DateTimeOffset.UtcNow,
            cancellationToken);
    }

    private async Task ReleaseClaimAsync(ExportClaim claim)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IProductRepository>();
            await repository.ReleaseExportClaimAsync(
                claim.ExportId,
                claim.ClaimToken,
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Could not release export request {ExportId} during worker shutdown. It will be recovered after the stale-export timeout.",
                claim.ExportId);
        }
    }

    private async Task ObserveStoppedExportAsync(Task exportTask, Guid exportId)
    {
        if (exportTask.IsCompleted)
        {
            return;
        }

        try
        {
            await exportTask;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Export request {ExportId} failed while its worker claim was being stopped.",
                exportId);
        }
    }
}
