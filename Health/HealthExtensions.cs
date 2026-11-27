using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace OsitoPolar.Shared.Health;

/// <summary>/health/live (process up) and /health/ready (DB + RabbitMQ via MassTransit's "ready"-tagged checks).</summary>
public static class HealthExtensions
{
    public const string Live = "live";
    public const string Ready = "ready";

    public static IHealthChecksBuilder AddOsitoHealth(this IServiceCollection services) =>
        services.AddHealthChecks().AddCheck("self", () => HealthCheckResult.Healthy(), tags: new[] { Live });

    public static IHealthChecksBuilder AddDbContextReadyCheck<TContext>(this IHealthChecksBuilder builder) where TContext : DbContext =>
        builder.AddCheck<DbContextHealthCheck<TContext>>("database", tags: new[] { Ready });

    public static IEndpointRouteBuilder MapOsitoHealth(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = r => r.Tags.Contains(Live) }).AllowAnonymous();
        endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = r => r.Tags.Contains(Ready) }).AllowAnonymous();
        return endpoints;
    }
}

public sealed class DbContextHealthCheck<TContext>(IServiceScopeFactory scopes) : IHealthCheck where TContext : DbContext
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TContext>();
            return await db.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("db unreachable");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("db error", ex);
        }
    }
}
