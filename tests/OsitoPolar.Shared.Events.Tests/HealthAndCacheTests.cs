using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OsitoPolar.Shared.Caching;
using OsitoPolar.Shared.Health;
using Xunit;

namespace OsitoPolar.Shared.Events.Tests;

public class HealthAndCacheTests
{
    private sealed class Ctx(DbContextOptions<Ctx> o) : DbContext(o);

    [Fact]
    public async Task Live_and_ready_endpoints_are_mapped_and_ready_runs_tagged_checks()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDbContext<Ctx>(o => o.UseInMemoryDatabase("h"));
        builder.Services.AddOsitoHealth().AddDbContextReadyCheck<Ctx>();
        builder.Services.AddHealthChecks().AddCheck("always-bad", () => HealthCheckResult.Unhealthy(), tags: new[] { "other" });
        await using var app = builder.Build();
        app.MapOsitoHealth();
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

        Assert.Equal(System.Net.HttpStatusCode.OK, (await http.GetAsync("/health/live")).StatusCode);
        // untagged/other checks must not poison readiness
        Assert.Equal(System.Net.HttpStatusCode.OK, (await http.GetAsync("/health/ready")).StatusCode);
        await app.StopAsync();
    }

    [Fact]
    public async Task Ready_is_unhealthy_when_a_ready_check_fails()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddOsitoHealth().AddCheck("bad", () => HealthCheckResult.Unhealthy(), tags: new[] { "ready" });
        await using var app = builder.Build();
        app.MapOsitoHealth();
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, (await http.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await http.GetAsync("/health/live")).StatusCode);
        await app.StopAsync();
    }

    [Fact]
    public async Task Lookup_is_cached_including_negative_results()
    {
        var lc = new LookupCache(new MemoryCache(new MemoryCacheOptions()), TimeSpan.FromMinutes(5), TimeSpan.FromMilliseconds(80));
        int hits = 0;
        Task<string?> Found() { hits++; return Task.FromResult<string?>("v"); }
        Task<string?> Missing() { hits++; return Task.FromResult<string?>(null); }

        Assert.Equal("v", await lc.GetOrAddAsync("a", Found));
        Assert.Equal("v", await lc.GetOrAddAsync("a", Found));
        Assert.Equal(1, hits);

        Assert.Null(await lc.GetOrAddAsync("b", Missing));
        Assert.Null(await lc.GetOrAddAsync("b", Missing));
        Assert.Equal(2, hits);
        await Task.Delay(150); // negative TTL elapsed -> looked up again
        Assert.Null(await lc.GetOrAddAsync("b", Missing));
        Assert.Equal(3, hits);
    }

    [Fact]
    public async Task Lookup_failures_are_not_cached()
    {
        var lc = new LookupCache(new MemoryCache(new MemoryCacheOptions()));
        int calls = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            lc.GetOrAddAsync<string?>("k", () => { calls++; throw new InvalidOperationException(); }));
        Assert.Equal("ok", await lc.GetOrAddAsync<string?>("k", () => { calls++; return Task.FromResult<string?>("ok"); }));
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Invalidate_forces_reload()
    {
        var lc = new LookupCache(new MemoryCache(new MemoryCacheOptions()));
        int n = 0;
        Task<string?> F() => Task.FromResult<string?>("v" + ++n);
        Assert.Equal("v1", await lc.GetOrAddAsync("k", F));
        lc.Invalidate("k");
        Assert.Equal("v2", await lc.GetOrAddAsync("k", F));
    }

    [Fact]
    public async Task False_and_zero_are_negative_results_with_short_ttl()
    {
        var lc = new LookupCache(new MemoryCache(new MemoryCacheOptions()), TimeSpan.FromMinutes(5), TimeSpan.FromMilliseconds(80));
        int hits = 0;
        Assert.False(await lc.GetOrAddAsync("f", () => { hits++; return Task.FromResult(false); }));
        Assert.False(await lc.GetOrAddAsync("f", () => { hits++; return Task.FromResult(false); }));
        Assert.True(await lc.GetOrAddAsync("t", () => { hits++; return Task.FromResult(true); }));
        Assert.True(await lc.GetOrAddAsync("t", () => { hits++; return Task.FromResult(true); }));
        Assert.Equal(2, hits);
        await Task.Delay(150);
        Assert.False(await lc.GetOrAddAsync("f", () => { hits++; return Task.FromResult(false); }));
        Assert.True(await lc.GetOrAddAsync("t", () => { hits++; return Task.FromResult(true); })); // positive still cached
        Assert.Equal(3, hits);
    }

    [Fact]
    public async Task Cached_without_a_cache_just_calls_through()
    {
        int n = 0;
        await LookupCache.Cached(null, "k", () => Task.FromResult(++n));
        await LookupCache.Cached(null, "k", () => Task.FromResult(++n));
        Assert.Equal(2, n);
    }
}
