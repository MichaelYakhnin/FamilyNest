using Microsoft.AspNetCore.Identity;

namespace FamilyNest.Domain.Entities;

public sealed class User : IdentityUser<Guid>
{
    /// <summary>When the user paused location sharing; null while sharing.</summary>
    public DateTimeOffset? LocationSharingPausedAt { get; set; }

    public ICollection<FamilyMember> FamilyMemberships { get; set; } = [];
    public ICollection<LocationSnapshot> LocationSnapshots { get; set; } = [];
}
