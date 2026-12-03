using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class VoegLeerlingGegevensToeAanInschrijving : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Groep",
                table: "Inschrijvingen",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LeerlingNaam",
                table: "Inschrijvingen",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Inschrijvingen_GebruikerId",
                table: "Inschrijvingen",
                column: "GebruikerId");

            migrationBuilder.CreateIndex(
                name: "IX_Inschrijvingen_RouteId",
                table: "Inschrijvingen",
                column: "RouteId");

            migrationBuilder.AddForeignKey(
                name: "FK_Inschrijvingen_Gebruikers_GebruikerId",
                table: "Inschrijvingen",
                column: "GebruikerId",
                principalTable: "Gebruikers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Inschrijvingen_Routes_RouteId",
                table: "Inschrijvingen",
                column: "RouteId",
                principalTable: "Routes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Inschrijvingen_Gebruikers_GebruikerId",
                table: "Inschrijvingen");

            migrationBuilder.DropForeignKey(
                name: "FK_Inschrijvingen_Routes_RouteId",
                table: "Inschrijvingen");

            migrationBuilder.DropIndex(
                name: "IX_Inschrijvingen_GebruikerId",
                table: "Inschrijvingen");

            migrationBuilder.DropIndex(
                name: "IX_Inschrijvingen_RouteId",
                table: "Inschrijvingen");

            migrationBuilder.DropColumn(
                name: "Groep",
                table: "Inschrijvingen");

            migrationBuilder.DropColumn(
                name: "LeerlingNaam",
                table: "Inschrijvingen");
        }
    }
}
