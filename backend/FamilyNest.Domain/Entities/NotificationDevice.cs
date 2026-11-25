namespace FamilyNest.Domain.Entities;

public sealed class NotificationDevice
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public DevicePlatform Platform { get; set; }
    public required string Token { get; set; }
    public required string TokenHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
