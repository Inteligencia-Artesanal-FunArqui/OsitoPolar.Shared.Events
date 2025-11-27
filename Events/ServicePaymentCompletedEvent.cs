namespace OsitoPolar.Shared.Events.Events;

/// <summary>
/// Published by: Subscriptions Service
/// Consumers: Notifications Service, Analytics Service
/// Purpose: Notify when a service payment is completed (owner pays provider)
/// </summary>
public record ServicePaymentCompletedEvent
{
    public int ServicePaymentId { get; init; }
    public int WorkOrderId { get; init; }
    public int OwnerId { get; init; }
    public int ProviderId { get; init; }
    public decimal TotalAmount { get; init; }
    public decimal PlatformFee { get; init; }
    public decimal ProviderAmount { get; init; }
    public string StripeSessionId { get; init; } = string.Empty;
    public DateTime OccurredAt { get; init; } = DateTime.UtcNow;
}
