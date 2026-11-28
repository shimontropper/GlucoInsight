using GlucoInsight.FhirLoader;

namespace FhirLoader.Tests;

public class FhirTransactionClientTests
{
    [Fact]
    public void Summarize_extracts_operation_outcome_diagnostics()
    {
        const string body = """
            {"resourceType":"OperationOutcome","issue":[
              {"severity":"error","diagnostics":"Invalid reference"},
              {"severity":"error","diagnostics":"Second problem"}]}
            """;

        Assert.Equal("Invalid reference | Second problem", FhirTransactionClient.Summarize(body));
    }

    [Fact]
    public void Summarize_shortens_long_non_json_bodies()
    {
        var summary = FhirTransactionClient.Summarize(new string('x', 1000));

        Assert.Equal(303, summary.Length);
        Assert.EndsWith("...", summary, StringComparison.Ordinal);
    }
}
