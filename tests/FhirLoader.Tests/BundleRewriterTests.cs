using System.Text.Json.Nodes;
using GlucoInsight.FhirLoader;

namespace FhirLoader.Tests;

public class BundleRewriterTests
{
    private const string Uuid = "8f2c1d0e-aaaa-bbbb-cccc-0123456789ab";

    [Fact]
    public void Post_with_urn_uuid_becomes_put_with_client_id()
    {
        var bundle = Bundle(Entry("Patient", $"urn:uuid:{Uuid}", method: "POST", url: "Patient"));

        var count = BundleRewriter.MakeIdempotent(bundle);

        var entry = bundle["entry"]![0]!;
        Assert.Equal(1, count);
        Assert.Equal("PUT", (string?)entry["request"]!["method"]);
        Assert.Equal($"Patient/{Uuid}", (string?)entry["request"]!["url"]);
        Assert.Equal(Uuid, (string?)entry["resource"]!["id"]);
    }

    [Fact]
    public void Conditional_create_is_left_unchanged()
    {
        var entry = Entry("Organization", $"urn:uuid:{Uuid}", method: "POST", url: "Organization");
        entry["request"]!["ifNoneExist"] = "identifier=https://github.com/synthetichealth/synthea|abc";
        var bundle = Bundle(entry);

        Assert.Equal(0, BundleRewriter.MakeIdempotent(bundle));
        Assert.Equal("POST", (string?)bundle["entry"]![0]!["request"]!["method"]);
    }

    [Fact]
    public void Entries_without_urn_uuid_or_with_other_methods_are_left_unchanged()
    {
        var bundle = Bundle(
            Entry("Patient", "http://example.org/Patient/1", method: "POST", url: "Patient"),
            Entry("Patient", $"urn:uuid:{Uuid}", method: "PUT", url: "Patient/x"));

        Assert.Equal(0, BundleRewriter.MakeIdempotent(bundle));
    }

    [Fact]
    public void Invalid_fhir_id_is_left_unchanged()
    {
        var tooLong = new string('a', 65);
        var bundle = Bundle(Entry("Patient", $"urn:uuid:{tooLong}", method: "POST", url: "Patient"));

        Assert.Equal(0, BundleRewriter.MakeIdempotent(bundle));
    }

    [Fact]
    public void Bundle_without_entries_is_ignored() =>
        Assert.Equal(0, BundleRewriter.MakeIdempotent(new JsonObject { ["resourceType"] = "Bundle" }));

    private static JsonObject Bundle(params JsonObject[] entries) => new()
    {
        ["resourceType"] = "Bundle",
        ["type"] = "transaction",
        ["entry"] = new JsonArray(entries),
    };

    private static JsonObject Entry(string resourceType, string fullUrl, string method, string url) => new()
    {
        ["fullUrl"] = fullUrl,
        ["resource"] = new JsonObject { ["resourceType"] = resourceType },
        ["request"] = new JsonObject { ["method"] = method, ["url"] = url },
    };
}
