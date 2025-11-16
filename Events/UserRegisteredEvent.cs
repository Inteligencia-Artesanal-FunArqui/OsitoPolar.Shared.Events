namespace OsitoPolar.Shared.Events.Events;

/// <summary>
/// Published by: IAM Service
/// Consumers: Profiles Service, Notifications Service
/// Purpose: Notify when a new user registers in the system
/// </summary>
public record UserRegisteredEvent
{
    public int UserId { get; init; }
    public string Username { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty; // "Owner", "Provider", "Technician", "Client"
    public DateTime RegisteredAt { get; init; } = DateTime.UtcNow;
}
