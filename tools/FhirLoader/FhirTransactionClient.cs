using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GlucoInsight.FhirLoader;

/// <summary>Thrown when the FHIR server rejects a request after all retries.</summary>
internal sealed class FhirRequestException(int statusCode, string detail)
    : Exception($"FHIR server returned HTTP {statusCode}: {detail}")
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>Minimal FHIR REST client: post transaction bundles and count resources.</summary>
/// <remarks>
/// The <see cref="HttpClient"/> comes from <c>IHttpClientFactory</c> with a resilience pipeline
/// (retry + timeout) configured in <c>Program.cs</c>. Its base address ends with <c>/</c>.
/// </remarks>
internal sealed class FhirTransactionClient(HttpClient http)
{
    private const string FhirJson = "application/fhir+json";

    /// <summary>POSTs a transaction bundle to the server base URL. All entries succeed or none do.</summary>
    public async Task PostTransactionAsync(string bundleJson, CancellationToken cancellationToken)
    {
        using var content = new StringContent(bundleJson, Encoding.UTF8, FhirJson);
        using var response = await http.PostAsync(new Uri(string.Empty, UriKind.Relative), content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new FhirRequestException((int)response.StatusCode, Summarize(body));
        }
    }

    /// <summary>Returns the number of resources matching a search, e.g. <c>Observation?code=...</c>.</summary>
    public async Task<int> CountAsync(string search, CancellationToken cancellationToken)
    {
        var separator = search.Contains('?', StringComparison.Ordinal) ? '&' : '?';
        var uri = new Uri($"{search}{separator}_summary=count", UriKind.Relative);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Accept.ParseAdd(FhirJson);
        using var response = await http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new FhirRequestException((int)response.StatusCode, Summarize(body));
        }

        return JsonNode.Parse(body)?["total"]?.GetValue<int>()
            ?? throw new FhirRequestException((int)response.StatusCode, "search result has no 'total'");
    }

    /// <summary>
    /// Pulls the <c>diagnostics</c> text out of a FHIR OperationOutcome and shortens it,
    /// so logs show why a bundle failed without dumping the whole response.
    /// </summary>
    internal static string Summarize(string responseBody)
    {
        const int maxLength = 300;
        string text;
        try
        {
            var issues = JsonNode.Parse(responseBody)?["issue"] as JsonArray;
            text = issues is null
                ? responseBody
                : string.Join(" | ", issues.Select(i => i?["diagnostics"]?.GetValue<string>()).OfType<string>());
        }
        catch (JsonException)
        {
            text = responseBody;
        }

        text = text.ReplaceLineEndings(" ").Trim();
        return text.Length <= maxLength ? text : string.Concat(text.AsSpan(0, maxLength), "...");
    }
}
