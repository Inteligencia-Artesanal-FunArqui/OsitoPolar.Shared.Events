using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace OsitoPolar.Shared.Caching;

/// <summary>
/// Cache for cross-service lookups (ownership / ACL). Hits live 5 min; "negative" results
/// (null / false / 0 = default value) live only 30 s so new entities show up quickly.
/// </summary>
public sealed class LookupCache(IMemoryCache cache, TimeSpan? positiveTtl = null, TimeSpan? negativeTtl = null)
{
    private readonly TimeSpan _positive = positiveTtl ?? TimeSpan.FromMinutes(5);
    private readonly TimeSpan _negative = negativeTtl ?? TimeSpan.FromSeconds(30);
    private sealed record Entry(object? Value);

    public async Task<T> GetOrAddAsync<T>(string key, Func<Task<T>> factory)
    {
        if (cache.TryGetValue(key, out Entry? hit) && hit is not null) return (T)hit.Value!;
        var value = await factory(); // exceptions propagate and are never cached
        var negative = EqualityComparer<T>.Default.Equals(value, default!);
        cache.Set(key, new Entry(value), negative ? _negative : _positive);
        return value;
    }

    public void Invalidate(string key) => cache.Remove(key);

    /// <summary>Null-safe entry point so facades still work when constructed without a cache (tests).</summary>
    public static Task<T> Cached<T>(LookupCache? lookups, string key, Func<Task<T>> factory) =>
        lookups is null ? factory() : lookups.GetOrAddAsync(key, factory);
}

public static class LookupCacheExtensions
{
    public static IServiceCollection AddLookupCache(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddSingleton<LookupCache>(sp => new LookupCache(sp.GetRequiredService<IMemoryCache>()));
        return services;
    }
}
