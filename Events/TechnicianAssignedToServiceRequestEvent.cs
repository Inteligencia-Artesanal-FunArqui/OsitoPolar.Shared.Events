namespace OsitoPolar.Shared.Events.Events;

/// <summary>
/// Published by: ServiceRequests Service
/// Consumers: WorkOrders Service, Notifications Service
/// Purpose: Notify when a technician is assigned to handle a service request
/// </summary>
public record TechnicianAssignedToServiceRequestEvent
{
    public int ServiceRequestId { get; init; }
    public int TechnicianId { get; init; }
    public int EquipmentId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string IssueDetails { get; init; } = string.Empty;
    public string ServiceType { get; init; } = string.Empty;
    public string Priority { get; init; } = string.Empty;
    public DateTime? ScheduledDate { get; init; }
    public string? TimeSlot { get; init; }
    public string? ServiceAddress { get; init; }
    public DateTime AssignedAt { get; init; } = DateTime.UtcNow;
}
