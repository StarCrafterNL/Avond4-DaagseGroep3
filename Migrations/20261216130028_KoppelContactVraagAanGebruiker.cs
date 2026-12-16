using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class KoppelContactVraagAanGebruiker : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GebruikerId",
                table: "ContactVragen",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContactVragen_GebruikerId",
                table: "ContactVragen",
                column: "GebruikerId");

            migrationBuilder.AddForeignKey(
                name: "FK_ContactVragen_Gebruikers_GebruikerId",
                table: "ContactVragen",
                column: "GebruikerId",
                principalTable: "Gebruikers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ContactVragen_Gebruikers_GebruikerId",
                table: "ContactVragen");

            migrationBuilder.DropIndex(
                name: "IX_ContactVragen_GebruikerId",
                table: "ContactVragen");

            migrationBuilder.DropColumn(
                name: "GebruikerId",
                table: "ContactVragen");
        }
    }
}
