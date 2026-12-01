using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Avond4_DaagseGroep3.Migrations
{
    /// <inheritdoc />
    public partial class RouteLaatstGewijzigdEnBestandsnaam : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LaatstGewijzigd",
                table: "Routes",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "RouteBestandNaam",
                table: "Routes",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            // bestaande routes krijgen "nu" als laatst gewijzigd, in plaats van 1 januari 0001
            migrationBuilder.Sql("UPDATE Routes SET LaatstGewijzigd = GETUTCDATE()");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LaatstGewijzigd",
                table: "Routes");

            migrationBuilder.DropColumn(
                name: "RouteBestandNaam",
                table: "Routes");
        }
    }
}
