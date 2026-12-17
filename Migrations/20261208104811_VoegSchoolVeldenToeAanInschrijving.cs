using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class VoegSchoolVeldenToeAanInschrijving : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GebruikerId",
                table: "Inschrijvingen",
                type: "int",
                nullable: true);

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

            migrationBuilder.AddColumn<int>(
                name: "RouteId",
                table: "Inschrijvingen",
                type: "int",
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
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Inschrijvingen_Routes_RouteId",
                table: "Inschrijvingen",
                column: "RouteId",
                principalTable: "Routes",
                principalColumn: "Id");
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
                name: "GebruikerId",
                table: "Inschrijvingen");

            migrationBuilder.DropColumn(
                name: "Groep",
                table: "Inschrijvingen");

            migrationBuilder.DropColumn(
                name: "LeerlingNaam",
                table: "Inschrijvingen");

            migrationBuilder.DropColumn(
                name: "RouteId",
                table: "Inschrijvingen");
        }
    }
}
