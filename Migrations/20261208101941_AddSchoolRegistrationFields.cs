using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class AddSchoolRegistrationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AantalBegeleiders",
                table: "Deelnemers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "AantalKeerMeegelopen",
                table: "Deelnemers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Basisschool",
                table: "Deelnemers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Groep",
                table: "Deelnemers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Herkenningsinformatie",
                table: "Deelnemers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Telefoonnummer",
                table: "Deelnemers",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AantalBegeleiders",
                table: "Deelnemers");

            migrationBuilder.DropColumn(
                name: "AantalKeerMeegelopen",
                table: "Deelnemers");

            migrationBuilder.DropColumn(
                name: "Basisschool",
                table: "Deelnemers");

            migrationBuilder.DropColumn(
                name: "Groep",
                table: "Deelnemers");

            migrationBuilder.DropColumn(
                name: "Herkenningsinformatie",
                table: "Deelnemers");

            migrationBuilder.DropColumn(
                name: "Telefoonnummer",
                table: "Deelnemers");
        }
    }
}
