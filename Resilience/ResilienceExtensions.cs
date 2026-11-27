using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace OsitoPolar.Shared.Resilience;

/// <summary>Standard resilience (timeouts, jittered retry, breaker) for inter-service HttpClients.</summary>
public static class ResilienceExtensions
{
    private const string UnsafeKey = "ositopolar.unsafe-request";

    public static IHttpClientBuilder AddOsitoResilience(this IHttpClientBuilder builder, bool zeroDelay = false)
    {
        builder.AddStandardResilienceHandler(o => Configure(o, zeroDelay));
        // Registered AFTER the resilience handler => sits inside it, so it can tag failures of unsafe requests.
        builder.AddHttpMessageHandler(() => new UnsafeRequestTagHandler());
        return builder;
    }

    public static void Configure(HttpStandardResilienceOptions o, bool zeroDelay = false)
    {
        o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
        o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
        o.Retry.MaxRetryAttempts = 3;
        o.Retry.UseJitter = true;
        o.Retry.BackoffType = DelayBackoffType.Exponential;
        o.Retry.Delay = zeroDelay ? TimeSpan.Zero : TimeSpan.FromMilliseconds(300);
        o.Retry.ShouldHandle = args => ValueTask.FromResult(ShouldRetry(args.Outcome));
        o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
        o.CircuitBreaker.MinimumThroughput = 10;
        o.CircuitBreaker.FailureRatio = 0.5;
        o.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(15);
    }

    /// <summary>Retry transient failures, but only for safe methods or requests carrying an Idempotency-Key.</summary>
    public static bool ShouldRetry(Outcome<HttpResponseMessage> outcome)
    {
        if (outcome.Exception is { } ex)
            return !ex.Data.Contains(UnsafeKey) && HttpClientResiliencePredicates.IsTransient(outcome);

        if (outcome.Result is not { } response || !HttpClientResiliencePredicates.IsTransient(outcome))
            return false;
        return response.RequestMessage is null || IsReplayable(response.RequestMessage);
    }

    public static bool IsReplayable(HttpRequestMessage request) =>
        request.Method == HttpMethod.Get || request.Method == HttpMethod.Head || request.Method == HttpMethod.Options
        || request.Headers.Contains("Idempotency-Key");

    private sealed class UnsafeRequestTagHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            try { return await base.SendAsync(request, ct); }
            catch (Exception ex) when (!IsReplayable(request))
            {
                ex.Data[UnsafeKey] = true;
                throw;
            }
        }
    }
}
