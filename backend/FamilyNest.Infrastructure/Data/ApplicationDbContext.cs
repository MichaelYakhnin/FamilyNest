using FamilyNest.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FamilyNest.Infrastructure.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<User, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Family> Families => Set<Family>();
    public DbSet<FamilyInvitation> FamilyInvitations => Set<FamilyInvitation>();
    public DbSet<FamilyMember> FamilyMembers => Set<FamilyMember>();
    public DbSet<LocationSnapshot> LocationSnapshots => Set<LocationSnapshot>();
    public DbSet<Place> Places => Set<Place>();
    public DbSet<GeofenceEvent> GeofenceEvents => Set<GeofenceEvent>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<NotificationDevice> NotificationDevices => Set<NotificationDevice>();
    public DbSet<PendingPushNotification> PendingPushNotifications => Set<PendingPushNotification>();
    public DbSet<UserBatteryAlertState> UserBatteryAlertStates => Set<UserBatteryAlertState>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(token => token.Id);
            entity.Property(token => token.TokenHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(token => token.TokenHash).IsUnique();
            entity.HasOne(token => token.User)
                .WithMany()
                .HasForeignKey(token => token.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Family>(entity =>
        {
            entity.HasKey(family => family.Id);
            entity.Property(family => family.Name).HasMaxLength(100).IsRequired();
            entity.HasMany(family => family.Members)
                .WithOne(member => member.Family)
                .HasForeignKey(member => member.FamilyId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(family => family.Places)
                .WithOne(place => place.Family)
                .HasForeignKey(place => place.FamilyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<FamilyMember>(entity =>
        {
            entity.HasKey(member => new { member.FamilyId, member.UserId });
            entity.HasIndex(member => member.UserId);
            entity.HasOne(member => member.User)
                .WithMany(user => user.FamilyMemberships)
                .HasForeignKey(member => member.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<FamilyInvitation>(entity =>
        {
            entity.HasKey(invitation => invitation.Id);
            entity.Property(invitation => invitation.Token).HasMaxLength(64).IsRequired();
            entity.HasIndex(invitation => invitation.Token).IsUnique();
            entity.HasIndex(invitation => new
            {
                invitation.FamilyId,
                invitation.ExpiresAt
            });
            entity.HasOne(invitation => invitation.Family)
                .WithMany(family => family.Invitations)
                .HasForeignKey(invitation => invitation.FamilyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<LocationSnapshot>(entity =>
        {
            entity.HasKey(snapshot => snapshot.Id);
            entity.Property(snapshot => snapshot.Location)
                .HasColumnType("geography (point, 4326)");
            entity.HasIndex(snapshot => snapshot.Location).HasMethod("GIST");
            entity.HasIndex(snapshot => new { snapshot.UserId, snapshot.RecordedAt });
            entity.HasOne(snapshot => snapshot.User)
                .WithMany(user => user.LocationSnapshots)
                .HasForeignKey(snapshot => snapshot.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Place>(entity =>
        {
            entity.HasKey(place => place.Id);
            entity.Property(place => place.Name).HasMaxLength(100).IsRequired();
            entity.Property(place => place.Location)
                .HasColumnType("geography (point, 4326)");
            entity.HasIndex(place => place.Location).HasMethod("GIST");
            entity.HasIndex(place => place.FamilyId);
        });

        builder.Entity<GeofenceEvent>(entity =>
        {
            entity.HasKey(geofenceEvent => geofenceEvent.Id);
            entity.HasIndex(geofenceEvent => new
            {
                geofenceEvent.UserId,
                geofenceEvent.OccurredAt
            });
            entity.HasIndex(geofenceEvent => new
            {
                geofenceEvent.PlaceId,
                geofenceEvent.OccurredAt
            });
            entity.HasOne(geofenceEvent => geofenceEvent.User)
                .WithMany()
                .HasForeignKey(geofenceEvent => geofenceEvent.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(geofenceEvent => geofenceEvent.Place)
                .WithMany(place => place.GeofenceEvents)
                .HasForeignKey(geofenceEvent => geofenceEvent.PlaceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<NotificationDevice>(entity =>
        {
            entity.HasKey(device => device.Id);
            entity.Property(device => device.Token).HasMaxLength(4096).IsRequired();
            entity.Property(device => device.TokenHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(device => new { device.Platform, device.TokenHash }).IsUnique();
            entity.HasIndex(device => device.UserId);
            entity.HasOne(device => device.User)
                .WithMany()
                .HasForeignKey(device => device.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PendingPushNotification>(entity =>
        {
            entity.HasKey(notification => notification.Id);
            entity.Property(notification => notification.Title).HasMaxLength(200).IsRequired();
            entity.Property(notification => notification.Body).HasMaxLength(1000).IsRequired();
            entity.Property(notification => notification.DataJson).IsRequired();
            entity.HasIndex(notification => new
            {
                notification.NextAttemptAt,
                notification.CreatedAt
            });
            entity.HasOne(notification => notification.Device)
                .WithMany()
                .HasForeignKey(notification => notification.DeviceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UserBatteryAlertState>(entity =>
        {
            entity.HasKey(state => state.UserId);
            entity.HasOne(state => state.User)
                .WithMany()
                .HasForeignKey(state => state.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
