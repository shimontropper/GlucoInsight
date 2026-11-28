using System.Net;
using GlucoInsight.FhirLoader;
using Polly.Timeout;

namespace FhirLoader.Tests;

public class TransientFailuresTests
{
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public void Temporary_server_problems_are_retried(HttpStatusCode status) =>
        Assert.True(TransientFailures.ShouldRetry(status, exception: null));

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.PreconditionFailed)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public void Success_and_invalid_requests_are_not_retried(HttpStatusCode status) =>
        Assert.False(TransientFailures.ShouldRetry(status, exception: null));

    [Fact]
    public void Network_errors_and_timeouts_are_retried()
    {
        Assert.True(TransientFailures.ShouldRetry(null, new HttpRequestException("connection refused")));
        Assert.True(TransientFailures.ShouldRetry(null, new TimeoutRejectedException()));
    }

    [Fact]
    public void Programming_errors_are_not_retried() =>
        Assert.False(TransientFailures.ShouldRetry(null, new InvalidOperationException()));
}
