namespace GlucoInsight.Domain;

/// <summary>
/// LOINC codes for the lab observations GlucoInsight analyzes.
/// </summary>
public static class LoincCodes
{
    /// <summary>The LOINC code system URI used in FHIR codings.</summary>
    public const string System = "http://loinc.org";

    /// <summary>Hemoglobin A1c / Hemoglobin.total in Blood (%).</summary>
    public const string HbA1c = "4548-4";

    /// <summary>Glucose [Mass/volume] in Serum or Plasma.</summary>
    public const string Glucose = "2339-0";
}
