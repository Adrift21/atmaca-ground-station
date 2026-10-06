using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Atmaca.GroundStation.Migrations
{
    /// <inheritdoc />
    public partial class AddSyntheticData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSynthetic",
                table: "AppTestSessions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSynthetic",
                table: "AppFlights",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSynthetic",
                table: "AppFlightLogs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Existing data: the demo logs of the seeder ("demo/…" blobs) and every .csv upload, which the normalized
            // CSV importer read (FlightLogDecoderSelector); their flights follow the log. Demo sessions are the ones
            // the seeder created, i.e. without a creator (sessions planned in the UI always have one).
            migrationBuilder.Sql("""
                UPDATE "AppFlightLogs" SET "IsSynthetic" = TRUE
                WHERE "BlobName" LIKE 'demo/%' OR lower("FileName") LIKE '%.csv';
                UPDATE "AppFlights" AS f SET "IsSynthetic" = TRUE
                FROM "AppFlightLogs" AS l WHERE f."FlightLogId" = l."Id" AND l."IsSynthetic";
                UPDATE "AppTestSessions" SET "IsSynthetic" = TRUE WHERE "CreatorId" IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsSynthetic",
                table: "AppTestSessions");

            migrationBuilder.DropColumn(
                name: "IsSynthetic",
                table: "AppFlights");

            migrationBuilder.DropColumn(
                name: "IsSynthetic",
                table: "AppFlightLogs");
        }
    }
}
