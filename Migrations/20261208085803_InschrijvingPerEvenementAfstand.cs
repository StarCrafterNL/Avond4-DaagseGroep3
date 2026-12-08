using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class InschrijvingPerEvenementAfstand : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "RouteId",
                table: "Inschrijvingen",
                newName: "EvenementAfstandId");

            migrationBuilder.RenameColumn(
                name: "GebruikerId",
                table: "Inschrijvingen",
                newName: "DeelnemerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "EvenementAfstandId",
                table: "Inschrijvingen",
                newName: "RouteId");

            migrationBuilder.RenameColumn(
                name: "DeelnemerId",
                table: "Inschrijvingen",
                newName: "GebruikerId");
        }
    }
}
