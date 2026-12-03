using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class VoegEvenementIdToeAanPlanningModellen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EvenementId",
                table: "VerkeersregelaarCertificaten",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EvenementId",
                table: "Tijdvakken",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EvenementId",
                table: "Routeposten",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_VerkeersregelaarCertificaten_EvenementId",
                table: "VerkeersregelaarCertificaten",
                column: "EvenementId");

            migrationBuilder.CreateIndex(
                name: "IX_Tijdvakken_EvenementId",
                table: "Tijdvakken",
                column: "EvenementId");

            migrationBuilder.CreateIndex(
                name: "IX_Routeposten_EvenementId",
                table: "Routeposten",
                column: "EvenementId");

            migrationBuilder.AddForeignKey(
                name: "FK_Routeposten_Evenementen_EvenementId",
                table: "Routeposten",
                column: "EvenementId",
                principalTable: "Evenementen",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Tijdvakken_Evenementen_EvenementId",
                table: "Tijdvakken",
                column: "EvenementId",
                principalTable: "Evenementen",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_VerkeersregelaarCertificaten_Evenementen_EvenementId",
                table: "VerkeersregelaarCertificaten",
                column: "EvenementId",
                principalTable: "Evenementen",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Routeposten_Evenementen_EvenementId",
                table: "Routeposten");

            migrationBuilder.DropForeignKey(
                name: "FK_Tijdvakken_Evenementen_EvenementId",
                table: "Tijdvakken");

            migrationBuilder.DropForeignKey(
                name: "FK_VerkeersregelaarCertificaten_Evenementen_EvenementId",
                table: "VerkeersregelaarCertificaten");

            migrationBuilder.DropIndex(
                name: "IX_VerkeersregelaarCertificaten_EvenementId",
                table: "VerkeersregelaarCertificaten");

            migrationBuilder.DropIndex(
                name: "IX_Tijdvakken_EvenementId",
                table: "Tijdvakken");

            migrationBuilder.DropIndex(
                name: "IX_Routeposten_EvenementId",
                table: "Routeposten");

            migrationBuilder.DropColumn(
                name: "EvenementId",
                table: "VerkeersregelaarCertificaten");

            migrationBuilder.DropColumn(
                name: "EvenementId",
                table: "Tijdvakken");

            migrationBuilder.DropColumn(
                name: "EvenementId",
                table: "Routeposten");
        }
    }
}
