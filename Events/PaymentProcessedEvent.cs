namespace OsitoPolar.Shared.Events.Events;

/// <summary>
/// Published by: Subscriptions Service
/// Consumers: Profiles Service, Notifications Service, Analytics Service
/// Purpose: Notify when a subscription payment is successfully processed
/// </summary>
public record PaymentProcessedEvent
{
    public int PaymentId { get; init; }
    public int UserId { get; init; }
    public int SubscriptionId { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "USD";
    public string PaymentMethod { get; init; } = string.Empty; // "Card", "BankTransfer", etc.
    public string Status { get; init; } = string.Empty; // "Succeeded", "Failed", "Pending"
    public DateTime ProcessedAt { get; init; } = DateTime.UtcNow;
}
