using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Atmaca.GroundStation.Migrations
{
    /// <inheritdoc />
    public partial class AddTestSessionDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "AppTestSessions",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChecklistPassed",
                table: "AppTestSessions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChecklistTotal",
                table: "AppTestSessions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EndTime",
                table: "AppTestSessions",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Recorder",
                table: "AppTestSessions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "WindGust",
                table: "AppTestSessions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "AnalysisDuration",
                table: "AppFlightLogs",
                type: "interval",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppTestObjectives",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TestSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    CriterionId = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    Description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Result = table.Column<int>(type: "integer", nullable: false),
                    EvidenceFlightId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppTestObjectives", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppTestObjectives_AppFlights_EvidenceFlightId",
                        column: x => x.EvidenceFlightId,
                        principalTable: "AppFlights",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AppTestObjectives_AppTestSessions_TestSessionId",
                        column: x => x.TestSessionId,
                        principalTable: "AppTestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppTestObjectives_EvidenceFlightId",
                table: "AppTestObjectives",
                column: "EvidenceFlightId");

            migrationBuilder.CreateIndex(
                name: "IX_AppTestObjectives_TestSessionId_Position",
                table: "AppTestObjectives",
                columns: new[] { "TestSessionId", "Position" });

            // The objectives were a comma-separated text ("SC-6, SC-7"): one row per item, success criteria
            // recognised by their ID. The old model had no result per objective, so every objective starts Open.
            migrationBuilder.Sql(@"
INSERT INTO ""AppTestObjectives"" (""Id"", ""TestSessionId"", ""Position"", ""CriterionId"", ""Description"", ""Result"", ""EvidenceFlightId"")
SELECT gen_random_uuid(), s.""Id"", (o.ord - 1)::integer,
       CASE WHEN btrim(o.item) ~ '^SC-[0-9]+$' THEN btrim(o.item) END,
       left(CASE btrim(o.item)
                WHEN 'SC-1' THEN 'Flight readiness'
                WHEN 'SC-2' THEN 'Position hold drift'
                WHEN 'SC-3' THEN 'RTH landing accuracy'
                WHEN 'SC-4' THEN 'Failsafe RTH'
                WHEN 'SC-5' THEN 'Battery RTH'
                WHEN 'SC-6' THEN 'Guest geofence'
                WHEN 'SC-7' THEN 'Guest profile lock'
                WHEN 'SC-8' THEN 'Endurance (Easy)'
                WHEN 'SC-9' THEN 'Log analysis'
                WHEN 'SC-10' THEN 'Configuration generation'
                WHEN 'SC-11' THEN 'Comparison and export'
                ELSE btrim(o.item)
            END, 256),
       0, NULL
FROM ""AppTestSessions"" s
CROSS JOIN LATERAL unnest(string_to_array(s.""Objectives"", ',')) WITH ORDINALITY AS o(item, ord)
WHERE s.""Objectives"" IS NOT NULL AND btrim(o.item) <> '';");

            migrationBuilder.DropColumn(
                name: "Objectives",
                table: "AppTestSessions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Objectives",
                table: "AppTestSessions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.Sql(@"
UPDATE ""AppTestSessions"" s
SET ""Objectives"" = left((SELECT string_agg(COALESCE(o.""CriterionId"", o.""Description""), ', ' ORDER BY o.""Position"")
                          FROM ""AppTestObjectives"" o WHERE o.""TestSessionId"" = s.""Id""), 1000);");

            migrationBuilder.DropTable(
                name: "AppTestObjectives");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "AppTestSessions");

            migrationBuilder.DropColumn(
                name: "ChecklistPassed",
                table: "AppTestSessions");

            migrationBuilder.DropColumn(
                name: "ChecklistTotal",
                table: "AppTestSessions");

            migrationBuilder.DropColumn(
                name: "EndTime",
                table: "AppTestSessions");

            migrationBuilder.DropColumn(
                name: "Recorder",
                table: "AppTestSessions");

            migrationBuilder.DropColumn(
                name: "WindGust",
                table: "AppTestSessions");

            migrationBuilder.DropColumn(
                name: "AnalysisDuration",
                table: "AppFlightLogs");

        }
    }
}
