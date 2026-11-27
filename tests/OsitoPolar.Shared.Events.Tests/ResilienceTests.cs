using System.Net;
using Microsoft.Extensions.DependencyInjection;
using OsitoPolar.Shared.Resilience;
using Xunit;

namespace OsitoPolar.Shared.Events.Tests;

public class ResilienceTests
{
    private sealed class FlakyHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(new HttpResponseMessage(status) { RequestMessage = request });
        }
    }

    private static (HttpClient client, FlakyHandler handler) Build(HttpStatusCode status)
    {
        var handler = new FlakyHandler(status);
        var services = new ServiceCollection();
        services.AddHttpClient("t", c => c.BaseAddress = new Uri("http://svc"))
            .ConfigurePrimaryHttpMessageHandler(() => handler)
            .AddOsitoResilience(zeroDelay: true);
        var sp = services.BuildServiceProvider();
        return (sp.GetRequiredService<IHttpClientFactory>().CreateClient("t"), handler);
    }

    [Fact]
    public async Task Get_is_retried_on_5xx()
    {
        var (client, handler) = Build(HttpStatusCode.ServiceUnavailable);
        var res = await client.GetAsync("/x");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        Assert.Equal(4, handler.Calls); // 1 + 3 retries
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    public async Task Unsafe_methods_without_idempotency_key_are_not_retried(string method)
    {
        var (client, handler) = Build(HttpStatusCode.ServiceUnavailable);
        await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), "/x"));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Post_with_idempotency_key_is_retried()
    {
        var (client, handler) = Build(HttpStatusCode.BadGateway);
        var req = new HttpRequestMessage(HttpMethod.Post, "/x");
        req.Headers.Add("Idempotency-Key", "abc");
        await client.SendAsync(req);
        Assert.Equal(4, handler.Calls);
    }

    [Fact]
    public async Task Client_errors_are_not_retried()
    {
        var (client, handler) = Build(HttpStatusCode.NotFound);
        await client.GetAsync("/x");
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Success_is_not_retried()
    {
        var (client, handler) = Build(HttpStatusCode.OK);
        await client.GetAsync("/x");
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public void Pipeline_options_follow_the_contract()
    {
        var o = new Microsoft.Extensions.Http.Resilience.HttpStandardResilienceOptions();
        ResilienceExtensions.Configure(o, zeroDelay: false);
        Assert.Equal(TimeSpan.FromSeconds(5), o.AttemptTimeout.Timeout);
        Assert.Equal(TimeSpan.FromSeconds(15), o.TotalRequestTimeout.Timeout);
        Assert.Equal(3, o.Retry.MaxRetryAttempts);
        Assert.True(o.Retry.UseJitter);
        Assert.True(o.CircuitBreaker.SamplingDuration >= o.AttemptTimeout.Timeout * 2);
    }
}

public class ResilienceExceptionTests
{
    private sealed class ThrowingHandler : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            throw new HttpRequestException("boom");
        }
    }

    private static (HttpClient, ThrowingHandler) Build()
    {
        var h = new ThrowingHandler();
        var s = new ServiceCollection();
        s.AddHttpClient("t", c => c.BaseAddress = new Uri("http://svc")).ConfigurePrimaryHttpMessageHandler(() => h).AddOsitoResilience(true);
        return (s.BuildServiceProvider().GetRequiredService<IHttpClientFactory>().CreateClient("t"), h);
    }

    [Fact]
    public async Task Get_is_retried_on_connection_errors()
    {
        var (c, h) = Build();
        await Assert.ThrowsAsync<HttpRequestException>(() => c.GetAsync("/x"));
        Assert.Equal(4, h.Calls);
    }

    [Fact]
    public async Task Post_connection_errors_are_not_retried_without_key()
    {
        var (c, h) = Build();
        await Assert.ThrowsAsync<HttpRequestException>(() => c.PostAsync("/x", null));
        Assert.Equal(1, h.Calls);
    }
}
