namespace OsitoPolar.Shared.Events.Events;

/// <summary>
/// Published by: Equipment Service
/// Consumers: Analytics Service (time-series owner)
/// Purpose: Readings accepted for an equipment. Consumers dedupe by (EquipmentId, Metric, Timestamp).
/// </summary>
public record EquipmentReadingsRecorded
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public int EquipmentId { get; init; }
    public DateTime RecordedAt { get; init; } = DateTime.UtcNow;
    public List<EquipmentReadingItem> Readings { get; init; } = new();
}

/// <summary>One telemetry sample. Metric: temperature | energy | door_open | defrost. Timestamp is UTC.</summary>
public record EquipmentReadingItem
{
    public string Metric { get; init; } = string.Empty;
    public double Value { get; init; }
    public string Unit { get; init; } = string.Empty;
    public DateTime Timestamp { get; init; }
    public string? Quality { get; init; }
}
