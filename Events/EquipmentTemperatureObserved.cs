namespace OsitoPolar.Shared.Events.Events;

/// <summary>
/// Published by: Analytics Service (after ingesting readings directly, e.g. the batch endpoint)
/// Consumers: Equipment Service (keeps CurrentTemperature in step with telemetry)
/// Purpose: the latest temperature of one equipment in one ingested batch. Additive and idempotent:
/// consumers apply it only when ObservedAt is newer than what they already hold.
/// </summary>
public record EquipmentTemperatureObserved
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public int EquipmentId { get; init; }
    public double Temperature { get; init; }
    /// <summary>Timestamp of the sample (UTC).</summary>
    public DateTime ObservedAt { get; init; }
}
