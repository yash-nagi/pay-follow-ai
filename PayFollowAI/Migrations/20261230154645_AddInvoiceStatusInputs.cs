using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayFollowAI.Migrations
{
    /// <inheritdoc />
    public partial class AddInvoiceStatusInputs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BrokenPromises",
                table: "Invoices",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsDisputed",
                table: "Invoices",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BrokenPromises",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "IsDisputed",
                table: "Invoices");
        }
    }
}
