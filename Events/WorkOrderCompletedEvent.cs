namespace OsitoPolar.Shared.Events.Events;

/// <summary>
/// Published by: WorkOrders Service
/// Consumers: ServiceRequests Service, Notifications Service, Analytics Service
/// Purpose: Notify when a work order is marked as completed
/// </summary>
public record WorkOrderCompletedEvent
{
    public int WorkOrderId { get; init; }
    public int ServiceRequestId { get; init; }
    public int TechnicianId { get; init; }
    public int EquipmentId { get; init; }
    public string FinalStatus { get; init; } = string.Empty; // "Completed", "CompletedWithIssues"
    public string? CompletionNotes { get; init; }
    public DateTime CompletedAt { get; init; } = DateTime.UtcNow;
}
