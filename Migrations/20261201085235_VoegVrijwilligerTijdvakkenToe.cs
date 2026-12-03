using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class VoegVrijwilligerTijdvakkenToe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Tijdvakken",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Datum = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DagNaam = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Tijdslot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TaakOmschrijving = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tijdvakken", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VrijwilligerBeschikbaarheden",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GebruikerId = table.Column<int>(type: "int", nullable: false),
                    TijdvakId = table.Column<int>(type: "int", nullable: false),
                    IsBeschikbaar = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VrijwilligerBeschikbaarheden", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VrijwilligerBeschikbaarheden_Gebruikers_GebruikerId",
                        column: x => x.GebruikerId,
                        principalTable: "Gebruikers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VrijwilligerBeschikbaarheden_Tijdvakken_TijdvakId",
                        column: x => x.TijdvakId,
                        principalTable: "Tijdvakken",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VrijwilligerBeschikbaarheden_GebruikerId",
                table: "VrijwilligerBeschikbaarheden",
                column: "GebruikerId");

            migrationBuilder.CreateIndex(
                name: "IX_VrijwilligerBeschikbaarheden_TijdvakId",
                table: "VrijwilligerBeschikbaarheden",
                column: "TijdvakId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VrijwilligerBeschikbaarheden");

            migrationBuilder.DropTable(
                name: "Tijdvakken");
        }
    }
}
