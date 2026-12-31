using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayFollowAI.Migrations
{
    /// <inheritdoc />
    public partial class AddScheduledAtToFollowUp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ScheduledAt",
                table: "FollowUps",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ScheduledAt",
                table: "FollowUps");
        }
    }
}
