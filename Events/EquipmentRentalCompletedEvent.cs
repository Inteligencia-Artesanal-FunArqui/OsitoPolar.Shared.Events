namespace OsitoPolar.Shared.Events.Events;

/// <summary>
/// Published by: Equipment Service
/// Consumers: Notifications Service, Analytics Service, Profiles Service
/// Purpose: Notify when an equipment rental is completed (payment processed and equipment assigned)
/// </summary>
public record EquipmentRentalCompletedEvent
{
    public int EquipmentId { get; init; }
    public string EquipmentName { get; init; } = string.Empty;
    public string EquipmentType { get; init; } = string.Empty;
    public int OwnerId { get; init; } // The renter (owner who is renting the equipment)
    public int ProviderId { get; init; } // The equipment provider
    public int RentalDurationMonths { get; init; }
    public decimal MonthlyFee { get; init; }
    public decimal TotalAmount { get; init; }
    public decimal PlatformFee { get; init; }
    public decimal ProviderAmount { get; init; }
    public DateTimeOffset RentalStartDate { get; init; }
    public DateTimeOffset RentalEndDate { get; init; }
    public string StripeSessionId { get; init; } = string.Empty;
    public DateTime OccurredAt { get; init; } = DateTime.UtcNow;
}
