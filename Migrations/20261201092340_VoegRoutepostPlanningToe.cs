using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class VoegRoutepostPlanningToe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Routeposten",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Naam = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LocatieOmschrijving = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsGevaarlijkKruispunt = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Routeposten", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VerkeersregelaarInplanningen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GebruikerId = table.Column<int>(type: "int", nullable: false),
                    RoutepostId = table.Column<int>(type: "int", nullable: false),
                    TijdvakId = table.Column<int>(type: "int", nullable: false),
                    IngeplandOp = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerkeersregelaarInplanningen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VerkeersregelaarInplanningen_Gebruikers_GebruikerId",
                        column: x => x.GebruikerId,
                        principalTable: "Gebruikers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VerkeersregelaarInplanningen_Routeposten_RoutepostId",
                        column: x => x.RoutepostId,
                        principalTable: "Routeposten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VerkeersregelaarInplanningen_Tijdvakken_TijdvakId",
                        column: x => x.TijdvakId,
                        principalTable: "Tijdvakken",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VerkeersregelaarInplanningen_GebruikerId",
                table: "VerkeersregelaarInplanningen",
                column: "GebruikerId");

            migrationBuilder.CreateIndex(
                name: "IX_VerkeersregelaarInplanningen_RoutepostId",
                table: "VerkeersregelaarInplanningen",
                column: "RoutepostId");

            migrationBuilder.CreateIndex(
                name: "IX_VerkeersregelaarInplanningen_TijdvakId",
                table: "VerkeersregelaarInplanningen",
                column: "TijdvakId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VerkeersregelaarInplanningen");

            migrationBuilder.DropTable(
                name: "Routeposten");
        }
    }
}
