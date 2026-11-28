// FhirLoader: loads Synthea FHIR R4 transaction bundles into a FHIR server and reports counts.
// SYNTHETIC DATA ONLY.
//
// Usage:
//   dotnet run --project tools/FhirLoader -- --input data/synthea/cohort/fhir
//   dotnet run --project tools/FhirLoader -- --input <folder> --fhir-url http://localhost:8090/fhir --parallel 4
//   dotnet run --project tools/FhirLoader -- --counts-only
using GlucoInsight.FhirLoader;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

var switchMappings = new Dictionary<string, string>
{
    ["--input"] = "Loader:Input",
    ["--fhir-url"] = "Loader:FhirUrl",
    ["--parallel"] = "Loader:Parallelism",
    ["--counts-only"] = "Loader:CountsOnly",
};

// "--counts-only" is a flag; the configuration system needs a value after it.
var normalizedArgs = args.SelectMany(a => a == "--counts-only" ? new[] { a, "true" } : [a]).ToArray();

var builder = Host.CreateApplicationBuilder();
builder.Configuration.AddCommandLine(normalizedArgs, switchMappings);
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(o =>
{
    o.SingleLine = true;
    o.TimestampFormat = "HH:mm:ss ";
});
builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
builder.Logging.AddFilter("Polly", LogLevel.Warning); // keep retries and timeouts, hide per-attempt info

builder.Services.AddOptions<LoaderOptions>()
    .Bind(builder.Configuration.GetSection("Loader"))
    .Validate(o => Uri.TryCreate(o.FhirUrl, UriKind.Absolute, out _), "--fhir-url must be an absolute URL")
    .Validate(o => o.Parallelism is >= 1 and <= 16, "--parallel must be between 1 and 16")
    .Validate(o => o.CountsOnly || Directory.Exists(o.Input), "--input must be an existing folder with Synthea FHIR files");

builder.Services
    .AddHttpClient<FhirTransactionClient>((sp, http) =>
    {
        var options = sp.GetRequiredService<IOptions<LoaderOptions>>().Value;
        http.BaseAddress = new Uri(options.FhirUrl.TrimEnd('/') + "/");
        http.Timeout = Timeout.InfiniteTimeSpan; // the resilience pipeline owns timeouts
    })
    .AddResilienceHandler("fhir", pipeline =>
    {
        // Outer: retry transient failures with exponential backoff + jitter (2 s, 4 s, 8 s, ...).
        pipeline.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 5,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            Delay = TimeSpan.FromSeconds(2),
            ShouldHandle = args => ValueTask.FromResult(
                TransientFailures.ShouldRetry(args.Outcome.Result?.StatusCode, args.Outcome.Exception)),
        });

        // Inner: limit each attempt. The largest Synthea bundles (~17 MB, thousands of resources)
        // took more than 3 minutes on HAPI in the pilot, so allow 10.
        pipeline.AddTimeout(TimeSpan.FromMinutes(10));
    });

builder.Services.AddTransient<BundleLoader>();
builder.Services.AddTransient<CohortReport>();

using var host = builder.Build();
var logger = host.Services.GetRequiredService<ILogger<Program>>();

LoaderOptions loaderOptions;
try
{
    loaderOptions = host.Services.GetRequiredService<IOptions<LoaderOptions>>().Value;
}
catch (OptionsValidationException ex)
{
    Console.Error.WriteLine($"Invalid arguments: {string.Join("; ", ex.Failures)}");
    Console.Error.WriteLine("Usage: FhirLoader --input <folder> [--fhir-url http://localhost:8090/fhir] [--parallel 4] [--counts-only]");
    return 2;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var exitCode = 0;
if (!loaderOptions.CountsOnly)
{
    var files = BundleFiles.Discover(loaderOptions.Input);
    if (files.Count == 0)
    {
        Console.Error.WriteLine($"No *.json files found in {loaderOptions.Input}");
        return 2;
    }

    var loader = host.Services.GetRequiredService<BundleLoader>();
    var summary = await loader.LoadAsync(files, loaderOptions.Parallelism, cts.Token);
    Console.WriteLine();
    Console.WriteLine($"Bundles loaded: {summary.Succeeded}, failed: {summary.Failed}, time: {summary.Elapsed:hh\\:mm\\:ss}");
    exitCode = summary.Failed == 0 ? 0 : 1;
}

try
{
    var report = host.Services.GetRequiredService<CohortReport>();
    var counts = await report.RunAsync(cts.Token);
    Console.WriteLine();
    Console.WriteLine($"FHIR server counts ({loaderOptions.FhirUrl}):");
    foreach (var (label, count) in counts)
    {
        Console.WriteLine($"  {label,-32} {count,10:N0}");
    }
}
catch (Exception ex) when (ex is FhirRequestException or HttpRequestException)
{
    logger.LogError("Could not read counts from the FHIR server: {Reason}", ex.Message);
    exitCode = 1;
}

return exitCode;

/// <summary>Command-line options (bound from the <c>Loader</c> configuration section).</summary>
internal sealed class LoaderOptions
{
    /// <summary>Folder with Synthea FHIR output (<c>data/synthea/&lt;name&gt;/fhir</c>).</summary>
    public string Input { get; set; } = string.Empty;

    /// <summary>FHIR server base URL.</summary>
    public string FhirUrl { get; set; } = "http://localhost:8090/fhir";

    /// <summary>How many patient bundles to post at the same time.</summary>
    public int Parallelism { get; set; } = 4;

    /// <summary>Only print the counts; do not load anything.</summary>
    public bool CountsOnly { get; set; }
}
