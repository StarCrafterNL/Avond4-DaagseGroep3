using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class EvenementGebruikersEnPlanningPerEvenement : Migration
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

            migrationBuilder.CreateTable(
                name: "EvenementGebruikers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EvenementId = table.Column<int>(type: "int", nullable: false),
                    GebruikerId = table.Column<int>(type: "int", nullable: false),
                    Rol = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    GekoppeldOp = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvenementGebruikers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EvenementGebruikers_Evenementen_EvenementId",
                        column: x => x.EvenementId,
                        principalTable: "Evenementen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EvenementGebruikers_Gebruikers_GebruikerId",
                        column: x => x.GebruikerId,
                        principalTable: "Gebruikers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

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

            migrationBuilder.CreateIndex(
                name: "IX_EvenementGebruikers_EvenementId",
                table: "EvenementGebruikers",
                column: "EvenementId");

            migrationBuilder.CreateIndex(
                name: "IX_EvenementGebruikers_GebruikerId",
                table: "EvenementGebruikers",
                column: "GebruikerId");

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

            migrationBuilder.DropTable(
                name: "EvenementGebruikers");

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
