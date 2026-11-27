using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace OsitoPolar.Shared.Caching;

/// <summary>Cache for cross-service lookups (ownership / ACL). Hits live 5 min, misses (null) 30 s.</summary>
public sealed class LookupCache(IMemoryCache cache, TimeSpan? positiveTtl = null, TimeSpan? negativeTtl = null)
{
    private readonly TimeSpan _positive = positiveTtl ?? TimeSpan.FromMinutes(5);
    private readonly TimeSpan _negative = negativeTtl ?? TimeSpan.FromSeconds(30);
    private sealed record Entry(object? Value);

    public async Task<T?> GetOrAddAsync<T>(string key, Func<Task<T?>> factory) where T : class
    {
        if (cache.TryGetValue(key, out Entry? hit) && hit is not null) return (T?)hit.Value;
        var value = await factory(); // exceptions propagate and are never cached
        cache.Set(key, new Entry(value), value is null ? _negative : _positive);
        return value;
    }

    public void Invalidate(string key) => cache.Remove(key);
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
