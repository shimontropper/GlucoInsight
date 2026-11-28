using GlucoInsight.Domain;

namespace GlucoInsight.Domain.Tests;

public class LoincCodesTests
{
    [Fact]
    public void HbA1c_code_matches_loinc()
    {
        Assert.Equal("4548-4", LoincCodes.HbA1c);
        Assert.Equal("http://loinc.org", LoincCodes.System);
    }
}
