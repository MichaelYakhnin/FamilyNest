using FamilyNest.Application.Realtime;

namespace FamilyNest.Api.Realtime;

public interface ILocationClient
{
    Task LocationUpdated(LocationUpdatedEvent location);
    Task SharingPaused(FamilyMemberEvent member);
    Task MemberJoined(FamilyMemberEvent member);
    Task SOSActivated(FamilyMemberEvent member);
}
