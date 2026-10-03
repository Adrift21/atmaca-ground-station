using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Atmaca.GroundStation.Migrations
{
    /// <inheritdoc />
    public partial class AddFlightLogUploadInfo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BatteryId",
                table: "AppFlightLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DroneId",
                table: "AppFlightLogs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Existing logs: the drone of their flights (otherwise the first drone) before the foreign key exists.
            migrationBuilder.Sql("""
                UPDATE "AppFlightLogs" AS l
                SET "DroneId" = COALESCE(
                    (SELECT f."DroneId" FROM "AppFlights" AS f WHERE f."FlightLogId" = l."Id" LIMIT 1),
                    (SELECT d."Id" FROM "AppDrones" AS d ORDER BY d."CreationTime" LIMIT 1))
                WHERE l."DroneId" = '00000000-0000-0000-0000-000000000000';
                """);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "AppFlightLogs",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PilotId",
                table: "AppFlightLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SafetyParameterSetId",
                table: "AppFlightLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TestSessionId",
                table: "AppFlightLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppFlightLogs_BatteryId",
                table: "AppFlightLogs",
                column: "BatteryId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlightLogs_DroneId",
                table: "AppFlightLogs",
                column: "DroneId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlightLogs_PilotId",
                table: "AppFlightLogs",
                column: "PilotId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlightLogs_SafetyParameterSetId",
                table: "AppFlightLogs",
                column: "SafetyParameterSetId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlightLogs_TestSessionId",
                table: "AppFlightLogs",
                column: "TestSessionId");

            migrationBuilder.AddForeignKey(
                name: "FK_AppFlightLogs_AppBatteries_BatteryId",
                table: "AppFlightLogs",
                column: "BatteryId",
                principalTable: "AppBatteries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppFlightLogs_AppDrones_DroneId",
                table: "AppFlightLogs",
                column: "DroneId",
                principalTable: "AppDrones",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppFlightLogs_AppPilots_PilotId",
                table: "AppFlightLogs",
                column: "PilotId",
                principalTable: "AppPilots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppFlightLogs_AppSafetyParameterSets_SafetyParameterSetId",
                table: "AppFlightLogs",
                column: "SafetyParameterSetId",
                principalTable: "AppSafetyParameterSets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppFlightLogs_AppTestSessions_TestSessionId",
                table: "AppFlightLogs",
                column: "TestSessionId",
                principalTable: "AppTestSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AppFlightLogs_AppBatteries_BatteryId",
                table: "AppFlightLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_AppFlightLogs_AppDrones_DroneId",
                table: "AppFlightLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_AppFlightLogs_AppPilots_PilotId",
                table: "AppFlightLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_AppFlightLogs_AppSafetyParameterSets_SafetyParameterSetId",
                table: "AppFlightLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_AppFlightLogs_AppTestSessions_TestSessionId",
                table: "AppFlightLogs");

            migrationBuilder.DropIndex(
                name: "IX_AppFlightLogs_BatteryId",
                table: "AppFlightLogs");

            migrationBuilder.DropIndex(
                name: "IX_AppFlightLogs_DroneId",
                table: "AppFlightLogs");

            migrationBuilder.DropIndex(
                name: "IX_AppFlightLogs_PilotId",
                table: "AppFlightLogs");

            migrationBuilder.DropIndex(
                name: "IX_AppFlightLogs_SafetyParameterSetId",
                table: "AppFlightLogs");

            migrationBuilder.DropIndex(
                name: "IX_AppFlightLogs_TestSessionId",
                table: "AppFlightLogs");

            migrationBuilder.DropColumn(
                name: "BatteryId",
                table: "AppFlightLogs");

            migrationBuilder.DropColumn(
                name: "DroneId",
                table: "AppFlightLogs");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "AppFlightLogs");

            migrationBuilder.DropColumn(
                name: "PilotId",
                table: "AppFlightLogs");

            migrationBuilder.DropColumn(
                name: "SafetyParameterSetId",
                table: "AppFlightLogs");

            migrationBuilder.DropColumn(
                name: "TestSessionId",
                table: "AppFlightLogs");
        }
    }
}
