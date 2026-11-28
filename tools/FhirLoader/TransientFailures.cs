using System.Net;
using Polly.Timeout;

namespace GlucoInsight.FhirLoader;

/// <summary>Decides which failures are worth retrying.</summary>
internal static class TransientFailures
{
    /// <summary>
    /// Retry when the server is busy or temporarily failing; do not retry when the request itself is wrong.
    /// <list type="bullet">
    /// <item>Network errors and timeouts: the server may be starting or overloaded.</item>
    /// <item>408 Request Timeout, 429 Too Many Requests, 5xx: temporary server problems.</item>
    /// <item>409 Conflict: HAPI returns this when parallel transactions touch the same row. Safe to retry
    /// because our bundles are idempotent (see <see cref="BundleRewriter"/>).</item>
    /// <item>Other 4xx (400, 404, 412, 422): the bundle is invalid; retrying gives the same answer.</item>
    /// </list>
    /// </summary>
    public static bool ShouldRetry(HttpStatusCode? statusCode, Exception? exception)
    {
        if (exception is not null)
        {
            return exception is HttpRequestException or TimeoutRejectedException;
        }

        return statusCode is { } code && ((int)code >= 500
            || code is HttpStatusCode.RequestTimeout or HttpStatusCode.Conflict or HttpStatusCode.TooManyRequests);
    }
}
