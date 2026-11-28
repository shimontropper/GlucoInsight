namespace GlucoInsight.FhirLoader;

/// <summary>Counts key resources on the FHIR server after loading, to check the load worked.</summary>
internal sealed class CohortReport(FhirTransactionClient client)
{
    /// <summary>SNOMED CT 44054006: Diabetes mellitus type 2 (the condition the cohort is filtered on).</summary>
    public const string Type2Diabetes = "http://snomed.info/sct|44054006";

    /// <summary>LOINC 4548-4: Hemoglobin A1c / Hemoglobin.total in Blood (HbA1c, %).</summary>
    public const string HbA1c = "http://loinc.org|4548-4";

    /// <summary>The searches to count, with a plain-language label.</summary>
    public static IReadOnlyList<(string Label, string Search)> Checks { get; } =
    [
        ("Patients", "Patient"),
        ("Patients with type 2 diabetes", $"Patient?_has:Condition:patient:code={Type2Diabetes}"),
        ("Conditions", "Condition"),
        ("Encounters", "Encounter"),
        ("Observations", "Observation"),
        ("HbA1c observations", $"Observation?code={HbA1c}"),
        ("Organizations", "Organization"),
        ("Practitioners", "Practitioner"),
    ];

    /// <summary>Runs every check and returns label/count pairs.</summary>
    public async Task<IReadOnlyList<(string Label, int Count)>> RunAsync(CancellationToken cancellationToken)
    {
        var results = new List<(string, int)>(Checks.Count);
        foreach (var (label, search) in Checks)
        {
            results.Add((label, await client.CountAsync(search, cancellationToken)));
        }

        return results;
    }
}
