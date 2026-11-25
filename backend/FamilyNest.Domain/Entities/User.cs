using Microsoft.AspNetCore.Identity;

namespace FamilyNest.Domain.Entities;

public sealed class User : IdentityUser<Guid>
{
    public ICollection<FamilyMember> FamilyMemberships { get; set; } = [];
    public ICollection<LocationSnapshot> LocationSnapshots { get; set; } = [];
}
