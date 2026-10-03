using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Atmaca.GroundStation.Migrations
{
    /// <inheritdoc />
    public partial class AddPilotNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Number",
                table: "AppPilots",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Existing pilots get numbers in order of creation (erased pilots last); an erased pilot's anonymous
            // name is aligned with its number before the unique index is created.
            migrationBuilder.Sql("""
                UPDATE "AppPilots" AS p
                SET "Number" = numbered.n
                FROM (SELECT "Id", ROW_NUMBER() OVER (ORDER BY "IsErased", "CreationTime", "Id") AS n
                      FROM "AppPilots") AS numbered
                WHERE p."Id" = numbered."Id";

                UPDATE "AppPilots" SET "Name" = 'Pilot #' || "Number" WHERE "IsErased";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AppPilots_Number",
                table: "AppPilots",
                column: "Number",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppPilots_Number",
                table: "AppPilots");

            migrationBuilder.DropColumn(
                name: "Number",
                table: "AppPilots");
        }
    }
}
