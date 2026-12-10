using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class AddPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Deelnemers",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_Inschrijvingen_DeelnemerId",
                table: "Inschrijvingen",
                column: "DeelnemerId");

            migrationBuilder.CreateIndex(
                name: "IX_Inschrijvingen_EvenementAfstandId",
                table: "Inschrijvingen",
                column: "EvenementAfstandId");

            migrationBuilder.CreateIndex(
                name: "IX_Evenementen_IsGepubliceerd",
                table: "Evenementen",
                column: "IsGepubliceerd");

            migrationBuilder.CreateIndex(
                name: "IX_Deelnemers_Email",
                table: "Deelnemers",
                column: "Email");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Inschrijvingen_DeelnemerId",
                table: "Inschrijvingen");

            migrationBuilder.DropIndex(
                name: "IX_Inschrijvingen_EvenementAfstandId",
                table: "Inschrijvingen");

            migrationBuilder.DropIndex(
                name: "IX_Evenementen_IsGepubliceerd",
                table: "Evenementen");

            migrationBuilder.DropIndex(
                name: "IX_Deelnemers_Email",
                table: "Deelnemers");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Deelnemers",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");
        }
    }
}
