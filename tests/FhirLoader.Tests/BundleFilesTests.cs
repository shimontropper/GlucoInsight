using GlucoInsight.FhirLoader;

namespace FhirLoader.Tests;

public class BundleFilesTests
{
    private const string PatientUuid = "1a2b3c4d-1111-2222-3333-444455556666";

    [Theory]
    [InlineData("hospitalInformation1767225600000.json", "Organizations")]
    [InlineData("practitionerInformation1767225600000.json", "Practitioners")]
    [InlineData("Aaron697_Brekke496_" + PatientUuid + ".json", "Patient")]
    public void Classify_recognises_synthea_file_names(string fileName, string expected) =>
        Assert.Equal(Enum.Parse<BundleKind>(expected), BundleFiles.Classify(Path.Combine("out", fileName)));

    [Fact]
    public void Order_puts_organizations_then_practitioners_then_patients()
    {
        var ordered = BundleFiles.Order(
        [
            "Zoe1_Smith2_" + PatientUuid + ".json",
            "practitionerInformation1.json",
            "Adam1_Jones2_" + PatientUuid + ".json",
            "hospitalInformation1.json",
        ]);

        Assert.Equal(
            [BundleKind.Organizations, BundleKind.Practitioners, BundleKind.Patient, BundleKind.Patient],
            ordered.Select(f => f.Kind));
        Assert.StartsWith("Adam1", Path.GetFileName(ordered[2].Path), StringComparison.Ordinal);
    }

    [Fact]
    public void SafeLabel_never_contains_the_patient_name()
    {
        var file = new BundleFile("Aaron697_Brekke496_" + PatientUuid + ".json", BundleKind.Patient);

        Assert.Equal("patient 1a2b3c4d", file.SafeLabel);
        Assert.DoesNotContain("Aaron", file.SafeLabel, StringComparison.Ordinal);
    }

    [Fact]
    public void SafeLabel_without_uuid_falls_back_to_a_generic_label() =>
        Assert.Equal("patient (unrecognised file name)", BundleFiles.PatientLabel("Some_Name.json"));
}
