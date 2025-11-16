namespace OsitoPolar.Shared.Events.Events;

/// <summary>
/// Published by: Profiles Service
/// Consumers: Subscriptions Service, Notifications Service
/// Purpose: Notify when a new equipment owner profile is created
/// </summary>
public record OwnerCreatedEvent
{
    public int OwnerId { get; init; }
    public int UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public int PlanId { get; init; } // Initial subscription plan
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}
