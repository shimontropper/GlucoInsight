using System.Net;
using System.Net.Http.Json;
using GlucoInsight.Api.Features.Info;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GlucoInsight.Api.Tests;

public class ApiInfoEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Get_api_info_returns_name_and_disclaimer()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/info", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var info = await response.Content.ReadFromJsonAsync<ApiInfo>();
        Assert.NotNull(info);
        Assert.Equal("GlucoInsight", info.Name);
        Assert.Contains("Not a clinical tool", info.Disclaimer, StringComparison.Ordinal);
    }
}
