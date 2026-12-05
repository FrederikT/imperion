using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conquer.Server.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSeatPattern : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Pattern",
                table: "Seats",
                type: "TEXT",
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Pattern",
                table: "Seats");
        }
    }
}
