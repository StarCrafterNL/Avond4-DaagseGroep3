using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class InschrijvingUniekPerEvenement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeelnemerEmail",
                table: "Inschrijvingen",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "EvenementId",
                table: "Inschrijvingen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // 1. Vul EvenementId en DeelnemerEmail voor bestaande rijen vóórdat de unique index wordt aangemaakt
            migrationBuilder.Sql(@"
                UPDATE i
                SET 
                    i.EvenementId = a.EvenementId,
                    i.DeelnemerEmail = LOWER(LTRIM(RTRIM(d.Email)))
                FROM Inschrijvingen i
                INNER JOIN EvenementAfstanden a ON i.EvenementAfstandId = a.Id
                INNER JOIN Deelnemers d ON i.DeelnemerId = d.Id;
            ");

            // 2. Verwijder eventuele oude dubbele inschrijvingen op hetzelfde (EvenementId, DeelnemerEmail)
            //    zodat CreateIndex niet faalt op bestaande data
            migrationBuilder.Sql(@"
                WITH Dubbelen AS (
                    SELECT Id,
                           ROW_NUMBER() OVER (PARTITION BY EvenementId, DeelnemerEmail ORDER BY Id ASC) AS rn
                    FROM Inschrijvingen
                )
                DELETE FROM Dubbelen WHERE rn > 1;
            ");

            migrationBuilder.CreateIndex(
                name: "IX_Inschrijvingen_EvenementId_DeelnemerEmail",
                table: "Inschrijvingen",
                columns: new[] { "EvenementId", "DeelnemerEmail" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Inschrijvingen_EvenementId_DeelnemerEmail",
                table: "Inschrijvingen");

            migrationBuilder.DropColumn(
                name: "DeelnemerEmail",
                table: "Inschrijvingen");

            migrationBuilder.DropColumn(
                name: "EvenementId",
                table: "Inschrijvingen");
        }
    }
}