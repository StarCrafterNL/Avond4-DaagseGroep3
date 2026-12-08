using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Betalingen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InschrijvingId = table.Column<int>(type: "int", nullable: false),
                    Bedrag = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TransactieDatum = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Betalingen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Deelnemers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Naam = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AfstandKm = table.Column<int>(type: "int", nullable: false),
                    InschrijfDatum = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Deelnemers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Evenementen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Naam = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Organisatie = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Locatie = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StartDatum = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EindDatum = table.Column<DateTime>(type: "datetime2", nullable: false),
                    InschrijvingOpen = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InschrijvingSluit = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsGepubliceerd = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Evenementen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Gebruikers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Naam = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Contactpersoon = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Email = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    WachtwoordHash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Rol = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AangemaaktOp = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Gebruikers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Inschrijvingen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GebruikerId = table.Column<int>(type: "int", nullable: false),
                    RouteId = table.Column<int>(type: "int", nullable: false),
                    InschrijfDatum = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Inschrijvingen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Rollen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Naam = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rollen", x => x.Id);
                });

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
                name: "Routes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Titel = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AfstandKm = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    StartTijd = table.Column<TimeOnly>(type: "time", nullable: false),
                    StartLocatie = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Beschrijving = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RouteBestandPad = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RouteBestandNaam = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    LaatstGewijzigd = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Routes", x => x.Id);
                });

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
                name: "ContactVragen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EvenementId = table.Column<int>(type: "int", nullable: false),
                    Naam = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Bericht = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Antwoord = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Datum = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContactVragen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContactVragen_Evenementen_EvenementId",
                        column: x => x.EvenementId,
                        principalTable: "Evenementen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EvenementAfstanden",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EvenementId = table.Column<int>(type: "int", nullable: false),
                    AfstandKm = table.Column<int>(type: "int", nullable: false),
                    Prijs = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Starttijd = table.Column<TimeSpan>(type: "time", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvenementAfstanden", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EvenementAfstanden_Evenementen_EvenementId",
                        column: x => x.EvenementId,
                        principalTable: "Evenementen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EvenementDagen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DagNummer = table.Column<int>(type: "int", nullable: false),
                    Datum = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EvenementId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvenementDagen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EvenementDagen_Evenementen_EvenementId",
                        column: x => x.EvenementId,
                        principalTable: "Evenementen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VerkeersregelaarCertificaten",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GebruikerId = table.Column<int>(type: "int", nullable: false),
                    OrigineleBestandsnaam = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OpgeslagenBestandspad = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AfkeurReden = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    GeuploadOp = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerkeersregelaarCertificaten", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VerkeersregelaarCertificaten_Gebruikers_GebruikerId",
                        column: x => x.GebruikerId,
                        principalTable: "Gebruikers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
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

            migrationBuilder.CreateTable(
                name: "EvenementDagRoute",
                columns: table => new
                {
                    EvenementDagenId = table.Column<int>(type: "int", nullable: false),
                    RoutesId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvenementDagRoute", x => new { x.EvenementDagenId, x.RoutesId });
                    table.ForeignKey(
                        name: "FK_EvenementDagRoute_EvenementDagen_EvenementDagenId",
                        column: x => x.EvenementDagenId,
                        principalTable: "EvenementDagen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EvenementDagRoute_Routes_RoutesId",
                        column: x => x.RoutesId,
                        principalTable: "Routes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContactVragen_EvenementId",
                table: "ContactVragen",
                column: "EvenementId");

            migrationBuilder.CreateIndex(
                name: "IX_EvenementAfstanden_EvenementId",
                table: "EvenementAfstanden",
                column: "EvenementId");

            migrationBuilder.CreateIndex(
                name: "IX_EvenementDagen_EvenementId",
                table: "EvenementDagen",
                column: "EvenementId");

            migrationBuilder.CreateIndex(
                name: "IX_EvenementDagRoute_RoutesId",
                table: "EvenementDagRoute",
                column: "RoutesId");

            migrationBuilder.CreateIndex(
                name: "IX_VerkeersregelaarCertificaten_GebruikerId",
                table: "VerkeersregelaarCertificaten",
                column: "GebruikerId");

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
                name: "Betalingen");

            migrationBuilder.DropTable(
                name: "ContactVragen");

            migrationBuilder.DropTable(
                name: "Deelnemers");

            migrationBuilder.DropTable(
                name: "EvenementAfstanden");

            migrationBuilder.DropTable(
                name: "EvenementDagRoute");

            migrationBuilder.DropTable(
                name: "Inschrijvingen");

            migrationBuilder.DropTable(
                name: "Rollen");

            migrationBuilder.DropTable(
                name: "VerkeersregelaarCertificaten");

            migrationBuilder.DropTable(
                name: "VerkeersregelaarInplanningen");

            migrationBuilder.DropTable(
                name: "VrijwilligerBeschikbaarheden");

            migrationBuilder.DropTable(
                name: "EvenementDagen");

            migrationBuilder.DropTable(
                name: "Routes");

            migrationBuilder.DropTable(
                name: "Routeposten");

            migrationBuilder.DropTable(
                name: "Gebruikers");

            migrationBuilder.DropTable(
                name: "Tijdvakken");

            migrationBuilder.DropTable(
                name: "Evenementen");
        }
    }
}
