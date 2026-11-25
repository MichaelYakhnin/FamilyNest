using FamilyNest.Infrastructure.Data;
using FamilyNest.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using NetTopologySuite.Geometries;

namespace FamilyNest.Tests.Infrastructure;

public sealed class DesignTimeDbContextFactoryTests
{
    [Fact]
    public void CreateDbContext_RegistersPostgisGeometryMapping()
    {
        using var context = new DesignTimeDbContextFactory().CreateDbContext([]);

        var mapping = context.GetService<IRelationalTypeMappingSource>()
            .FindMapping(typeof(Point));

        Assert.Equal("geometry", mapping?.StoreType);
    }

    [Fact]
    public void Model_MapsManyToManyFamilyMembershipAndGeographyPoints()
    {
        using var context = new DesignTimeDbContextFactory().CreateDbContext([]);

        var membershipKey = context.Model.FindEntityType(typeof(FamilyMember))!
            .FindPrimaryKey()!;
        var locationColumnType = context.Model.FindEntityType(typeof(LocationSnapshot))!
            .FindProperty(nameof(LocationSnapshot.Location))!
            .GetColumnType();
        var placeColumnType = context.Model.FindEntityType(typeof(Place))!
            .FindProperty(nameof(Place.Location))!
            .GetColumnType();
        var invitationToken = context.Model.FindEntityType(typeof(FamilyInvitation))!
            .FindProperty(nameof(FamilyInvitation.Token))!;
        var invitationTokenIndex = context.Model.FindEntityType(typeof(FamilyInvitation))!
            .GetIndexes()
            .Single(index => index.Properties.Contains(invitationToken));

        Assert.Equal(
            [nameof(FamilyMember.FamilyId), nameof(FamilyMember.UserId)],
            membershipKey.Properties.Select(property => property.Name));
        Assert.Equal("geography (point, 4326)", locationColumnType);
        Assert.Equal("geography (point, 4326)", placeColumnType);
        Assert.Equal(64, invitationToken.GetMaxLength());
        Assert.True(invitationTokenIndex.IsUnique);
    }
}
