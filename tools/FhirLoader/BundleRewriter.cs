using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace GlucoInsight.FhirLoader;

/// <summary>Changes Synthea transaction bundles so that loading them twice does not create duplicates.</summary>
internal static partial class BundleRewriter
{
    private const string UuidPrefix = "urn:uuid:";

    /// <summary>
    /// Synthea creates patient resources with <c>POST Patient</c> and a temporary
    /// <c>fullUrl</c> of <c>urn:uuid:&lt;uuid&gt;</c>. POST always creates a new resource, so a retry
    /// after a timeout (or a second run) would create duplicate patients.
    /// <para>
    /// This rewrites each such entry to <c>PUT Patient/&lt;uuid&gt;</c> with <c>id = &lt;uuid&gt;</c>.
    /// PUT is idempotent: the first call creates the resource, later calls update it.
    /// The server still replaces <c>urn:uuid:</c> references inside the bundle with the real ids.
    /// Entries with <c>ifNoneExist</c> (conditional create) are already idempotent and are left alone.
    /// </para>
    /// </summary>
    /// <returns>The number of entries rewritten.</returns>
    public static int MakeIdempotent(JsonObject bundle)
    {
        if (bundle["entry"] is not JsonArray entries)
        {
            return 0;
        }

        var rewritten = 0;
        foreach (var entry in entries.OfType<JsonObject>())
        {
            if (entry["request"] is not JsonObject request || entry["resource"] is not JsonObject resource)
            {
                continue;
            }

            if (!string.Equals(AsString(request["method"]), "POST", StringComparison.OrdinalIgnoreCase)
                || request["ifNoneExist"] is not null)
            {
                continue;
            }

            var fullUrl = AsString(entry["fullUrl"]);
            var resourceType = AsString(resource["resourceType"]);
            if (fullUrl is null
                || !fullUrl.StartsWith(UuidPrefix, StringComparison.Ordinal)
                || string.IsNullOrEmpty(resourceType))
            {
                continue;
            }

            var id = fullUrl[UuidPrefix.Length..];
            if (!FhirId().IsMatch(id))
            {
                continue;
            }

            resource["id"] = id;
            request["method"] = "PUT";
            request["url"] = $"{resourceType}/{id}";
            rewritten++;
        }

        return rewritten;
    }

    private static string? AsString(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>FHIR id rule: 1 to 64 characters from A-Z, a-z, 0-9, dash and dot.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9\-\.]{1,64}$")]
    private static partial Regex FhirId();
}
