namespace FamilyNest.Domain.Entities;

public sealed class UserBatteryAlertState
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public bool IsLow { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
