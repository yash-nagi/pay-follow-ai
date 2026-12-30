using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayFollowAI.Migrations
{
    /// <inheritdoc />
    public partial class AddDaysSinceContact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DaysSinceContact",
                table: "Invoices",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DaysSinceContact",
                table: "Invoices");
        }
    }
}
