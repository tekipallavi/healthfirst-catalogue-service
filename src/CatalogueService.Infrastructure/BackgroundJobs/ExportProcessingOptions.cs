namespace CatalogueService.Infrastructure.BackgroundJobs;

public sealed class ExportProcessingOptions
{
    public const string SectionName = "ExportProcessing";

    public int PollingIntervalSeconds { get; set; } = 5;
    public int MaxConcurrentExports { get; set; } = 4;
    public int StaleExportTimeoutMinutes { get; set; } = 120;
    public int MaximumHeartbeatIntervalSeconds =>
        Math.Max(1, StaleExportTimeoutMinutes * 60 / 3);
}
