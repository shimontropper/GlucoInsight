namespace GlucoInsight.Ingestion;

/// <summary>
/// Placeholder for the FHIR → analytics ingestion worker (implemented in PBI-05).
/// </summary>
public sealed partial class Worker(ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(logger);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Ingestion worker started; FHIR sync is not implemented yet (PBI-05).")]
    private static partial void LogStarted(ILogger logger);
}
