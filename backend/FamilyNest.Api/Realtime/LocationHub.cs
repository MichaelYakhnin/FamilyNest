using FamilyNest.Api.Endpoints;
using FamilyNest.Application.Realtime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FamilyNest.Api.Realtime;

[Authorize]
public sealed class LocationHub(IFamilyMembershipReader memberships) : Hub
{
    public async Task JoinFamily(Guid familyId)
    {
        var userId = CurrentUser.GetId(Context.User!);
        if (userId is null || !await memberships.IsMemberAsync(
                userId.Value, familyId, Context.ConnectionAborted))
        {
            throw new HubException("Not authorized for this family.");
        }

        await Groups.AddToGroupAsync(
            Context.ConnectionId, FamilyGroup(familyId), Context.ConnectionAborted);
    }

    public Task LeaveFamily(Guid familyId) =>
        Groups.RemoveFromGroupAsync(
            Context.ConnectionId, FamilyGroup(familyId), Context.ConnectionAborted);

    internal static string FamilyGroup(Guid familyId) => $"family-{familyId:D}";
}
