using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Polly.Timeout;

namespace GlucoInsight.FhirLoader;

/// <summary>Result of a load run.</summary>
internal sealed record LoadSummary(int Succeeded, int Failed, TimeSpan Elapsed);

/// <summary>Posts Synthea bundles to the FHIR server in the right order.</summary>
internal sealed partial class BundleLoader(FhirTransactionClient client, ILogger<BundleLoader> logger)
{
    private const int ProgressEvery = 25;

    /// <summary>
    /// Loads organization and practitioner bundles one by one, then patient bundles in parallel.
    /// Stops before the patients if a shared bundle fails, because every patient refers to them.
    /// </summary>
    public async Task<LoadSummary> LoadAsync(
        IReadOnlyList<BundleFile> files, int parallelism, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var succeeded = 0;
        var failed = 0;

        var shared = files.Where(f => f.Kind != BundleKind.Patient).ToList();
        var patients = files.Where(f => f.Kind == BundleKind.Patient).ToList();
        LogStart(shared.Count, patients.Count, parallelism);

        foreach (var file in shared)
        {
            if (await LoadOneAsync(file, cancellationToken))
            {
                succeeded++;
            }
            else
            {
                LogSharedFailed(file.SafeLabel);
                return new LoadSummary(succeeded, failed + 1, stopwatch.Elapsed);
            }
        }

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = parallelism,
            CancellationToken = cancellationToken,
        };
        var done = 0;
        await Parallel.ForEachAsync(patients, options, async (file, ct) =>
        {
            if (await LoadOneAsync(file, ct))
            {
                Interlocked.Increment(ref succeeded);
            }
            else
            {
                Interlocked.Increment(ref failed);
            }

            var count = Interlocked.Increment(ref done);
            if (count % ProgressEvery == 0 || count == patients.Count)
            {
                LogProgress(count, patients.Count, stopwatch.Elapsed.TotalSeconds);
            }
        });

        return new LoadSummary(succeeded, failed, stopwatch.Elapsed);
    }

    private async Task<bool> LoadOneAsync(BundleFile file, CancellationToken cancellationToken)
    {
        try
        {
            var json = await File.ReadAllTextAsync(file.Path, cancellationToken);
            if (file.Kind == BundleKind.Patient && JsonNode.Parse(json) is JsonObject bundle)
            {
                BundleRewriter.MakeIdempotent(bundle);
                json = bundle.ToJsonString();
            }

            await client.PostTransactionAsync(json, cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is FhirRequestException or HttpRequestException
            or TimeoutRejectedException or JsonException or IOException)
        {
            LogBundleFailed(file.SafeLabel, ex.Message);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Loading {SharedCount} shared bundles, then {PatientCount} patient bundles ({Parallelism} in parallel)")]
    private partial void LogStart(int sharedCount, int patientCount, int parallelism);

    [LoggerMessage(Level = LogLevel.Information, Message = "Patients loaded: {Done}/{Total} ({Seconds:F0} s)")]
    private partial void LogProgress(int done, int total, double seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Bundle {Label} failed: {Reason}")]
    private partial void LogBundleFailed(string label, string reason);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Shared bundle {Label} failed; stopping before patients because they refer to it")]
    private partial void LogSharedFailed(string label);
}
