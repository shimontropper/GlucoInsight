namespace GlucoInsight.FhirLoader;

/// <summary>What a Synthea output file contains. The order of the values is the load order.</summary>
internal enum BundleKind
{
    /// <summary><c>hospitalInformation*.json</c>: Organization and Location resources.</summary>
    Organizations = 0,

    /// <summary><c>practitionerInformation*.json</c>: Practitioner and PractitionerRole resources.</summary>
    Practitioners = 1,

    /// <summary>One patient's full record (Patient, Encounter, Condition, Observation, ...).</summary>
    Patient = 2,
}

/// <summary>A FHIR transaction bundle file on disk.</summary>
internal sealed record BundleFile(string Path, BundleKind Kind)
{
    /// <summary>
    /// A label that is safe to log. Synthea puts the (synthetic) patient name in the file name,
    /// and we never log names, so patient bundles are identified by the start of their UUID only.
    /// </summary>
    public string SafeLabel => Kind switch
    {
        BundleKind.Patient => BundleFiles.PatientLabel(Path),
        _ => System.IO.Path.GetFileName(Path),
    };
}

/// <summary>Finds Synthea output files and puts them in a safe load order.</summary>
internal static class BundleFiles
{
    /// <summary>Lists all <c>*.json</c> files in <paramref name="folder"/> in load order.</summary>
    public static IReadOnlyList<BundleFile> Discover(string folder) =>
        Order(Directory.EnumerateFiles(folder, "*.json", SearchOption.TopDirectoryOnly));

    /// <summary>
    /// Orders files so shared resources load first: organizations, then practitioners, then patients.
    /// Patient bundles refer to organizations and practitioners with conditional references
    /// (e.g. <c>Organization?identifier=...</c>), which fail if the target does not exist yet.
    /// Within a group, files are sorted by name so runs are repeatable.
    /// </summary>
    public static IReadOnlyList<BundleFile> Order(IEnumerable<string> paths) =>
        [.. paths
            .Select(p => new BundleFile(p, Classify(p)))
            .OrderBy(f => f.Kind)
            .ThenBy(f => System.IO.Path.GetFileName(f.Path), StringComparer.Ordinal)];

    /// <summary>Decides what a file contains from its Synthea file name.</summary>
    public static BundleKind Classify(string path)
    {
        var name = System.IO.Path.GetFileName(path);
        if (name.StartsWith("hospitalInformation", StringComparison.OrdinalIgnoreCase))
        {
            return BundleKind.Organizations;
        }

        if (name.StartsWith("practitionerInformation", StringComparison.OrdinalIgnoreCase))
        {
            return BundleKind.Practitioners;
        }

        return BundleKind.Patient;
    }

    /// <summary>
    /// Turns <c>Given_Family_&lt;uuid&gt;.json</c> into <c>patient 1a2b3c4d</c> (no name).
    /// </summary>
    public static string PatientLabel(string path)
    {
        var stem = System.IO.Path.GetFileNameWithoutExtension(path);
        var lastPart = stem[(stem.LastIndexOf('_') + 1)..];
        return Guid.TryParse(lastPart, out _)
            ? $"patient {lastPart[..8]}"
            : "patient (unrecognised file name)";
    }
}
