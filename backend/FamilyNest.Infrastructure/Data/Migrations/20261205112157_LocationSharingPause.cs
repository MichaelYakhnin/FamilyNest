using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyNest.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class LocationSharingPause : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LocationSharingPausedAt",
                table: "AspNetUsers",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LocationSharingPausedAt",
                table: "AspNetUsers");
        }
    }
}
