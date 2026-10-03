using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Atmaca.GroundStation.Migrations
{
    /// <inheritdoc />
    public partial class AddGroundStationDomainModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppBatteries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Label = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CellCount = table.Column<int>(type: "integer", nullable: false),
                    NominalCapacity = table.Column<int>(type: "integer", nullable: false),
                    CycleCount = table.Column<int>(type: "integer", nullable: false),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppBatteries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppDrones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Frame = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    TakeoffWeight = table.Column<int>(type: "integer", nullable: false),
                    FirmwareVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppDrones", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppFlightLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FileName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Checksum = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    FileSize = table.Column<long>(type: "bigint", nullable: false),
                    BlobName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    StatusMessage = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    FirmwareVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    FramesLostPercent = table.Column<double>(type: "double precision", nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppFlightLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppPilotProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    AllowedModes = table.Column<int>(type: "integer", nullable: false),
                    LockedSwitches = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    FenceAlwaysOn = table.Column<bool>(type: "boolean", nullable: false),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPilotProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppSafetyParameterSets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    PreviousVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    FenceRule_RadiusR = table.Column<double>(type: "double precision", nullable: false),
                    FenceRule_AltitudeH = table.Column<double>(type: "double precision", nullable: false),
                    FenceRule_ReleaseMarginM = table.Column<double>(type: "double precision", nullable: false),
                    FenceRule_ConfirmTime = table.Column<double>(type: "double precision", nullable: false),
                    BatteryRthRule_NominalCapacityC = table.Column<double>(type: "double precision", nullable: false),
                    BatteryRthRule_LandingReserveR = table.Column<double>(type: "double precision", nullable: false),
                    BatteryRthRule_LandingAllowanceL = table.Column<double>(type: "double precision", nullable: false),
                    BatteryRthRule_ReturnCostK = table.Column<double>(type: "double precision", nullable: false),
                    BatteryRthRule_ConfirmTime = table.Column<double>(type: "double precision", nullable: false),
                    BatteryRthRule_WarningTime = table.Column<double>(type: "double precision", nullable: false),
                    BatteryRthRule_CriticalCellVoltage = table.Column<double>(type: "double precision", nullable: false),
                    ReturnSettings_RthAltitude = table.Column<double>(type: "double precision", nullable: false),
                    ReturnSettings_FenceReturnAltitude = table.Column<double>(type: "double precision", nullable: false),
                    ReturnSettings_TrackbackDistance = table.Column<double>(type: "double precision", nullable: false),
                    ReturnSettings_SlowdownAltitude = table.Column<double>(type: "double precision", nullable: false),
                    ReturnSettings_LandingSpeedHigh = table.Column<double>(type: "double precision", nullable: false),
                    ReturnSettings_LandingSpeedLow = table.Column<double>(type: "double precision", nullable: false),
                    ReturnSettings_FailsafeMinDistance = table.Column<double>(type: "double precision", nullable: false),
                    ReturnSettings_GlobalMaxAltitude = table.Column<double>(type: "double precision", nullable: false),
                    ReturnSettings_EasyMaxSpeed = table.Column<double>(type: "double precision", nullable: false),
                    ReturnSettings_EasyMaxClimbRate = table.Column<double>(type: "double precision", nullable: false),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSafetyParameterSets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppSafetyParameterSets_AppSafetyParameterSets_PreviousVersi~",
                        column: x => x.PreviousVersionId,
                        principalTable: "AppSafetyParameterSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppTestSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Date = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Field = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Objectives = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    WindSpeed = table.Column<double>(type: "double precision", nullable: true),
                    Temperature = table.Column<double>(type: "double precision", nullable: true),
                    Observer = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppTestSessions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppConfigurationScripts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SafetyParameterSetId = table.Column<Guid>(type: "uuid", nullable: false),
                    DroneId = table.Column<Guid>(type: "uuid", nullable: false),
                    FirmwareVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FirstLogicSlot = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    GeneratedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    GeneratedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppConfigurationScripts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppConfigurationScripts_AppDrones_DroneId",
                        column: x => x.DroneId,
                        principalTable: "AppDrones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppConfigurationScripts_AppSafetyParameterSets_SafetyParame~",
                        column: x => x.SafetyParameterSetId,
                        principalTable: "AppSafetyParameterSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppPilots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    PilotProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                    SafetyParameterSetId = table.Column<Guid>(type: "uuid", nullable: true),
                    ShgmRegistered = table.Column<bool>(type: "boolean", nullable: false),
                    RegistrationDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    DataConsent = table.Column<bool>(type: "boolean", nullable: false),
                    DataConsentDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    IsErased = table.Column<bool>(type: "boolean", nullable: false),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPilots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppPilots_AppPilotProfiles_PilotProfileId",
                        column: x => x.PilotProfileId,
                        principalTable: "AppPilotProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppPilots_AppSafetyParameterSets_SafetyParameterSetId",
                        column: x => x.SafetyParameterSetId,
                        principalTable: "AppSafetyParameterSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppFlights",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FlightLogId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    IndexInLog = table.Column<int>(type: "integer", nullable: false),
                    StartTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Duration = table.Column<TimeSpan>(type: "interval", nullable: false),
                    MaxDistance = table.Column<double>(type: "double precision", nullable: false),
                    MaxAltitude = table.Column<double>(type: "double precision", nullable: false),
                    ConsumedMah = table.Column<double>(type: "double precision", nullable: false),
                    OverallResult = table.Column<int>(type: "integer", nullable: false),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Tags = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    DroneId = table.Column<Guid>(type: "uuid", nullable: false),
                    PilotId = table.Column<Guid>(type: "uuid", nullable: true),
                    BatteryId = table.Column<Guid>(type: "uuid", nullable: true),
                    TestSessionId = table.Column<Guid>(type: "uuid", nullable: true),
                    SafetyParameterSetId = table.Column<Guid>(type: "uuid", nullable: true),
                    HomePoint_Latitude = table.Column<double>(type: "double precision", nullable: false),
                    HomePoint_Longitude = table.Column<double>(type: "double precision", nullable: false),
                    HomePoint_Altitude = table.Column<double>(type: "double precision", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppFlights", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppFlights_AppBatteries_BatteryId",
                        column: x => x.BatteryId,
                        principalTable: "AppBatteries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppFlights_AppDrones_DroneId",
                        column: x => x.DroneId,
                        principalTable: "AppDrones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppFlights_AppFlightLogs_FlightLogId",
                        column: x => x.FlightLogId,
                        principalTable: "AppFlightLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AppFlights_AppPilots_PilotId",
                        column: x => x.PilotId,
                        principalTable: "AppPilots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppFlights_AppSafetyParameterSets_SafetyParameterSetId",
                        column: x => x.SafetyParameterSetId,
                        principalTable: "AppSafetyParameterSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppFlights_AppTestSessions_TestSessionId",
                        column: x => x.TestSessionId,
                        principalTable: "AppTestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppFlightEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FlightId = table.Column<Guid>(type: "uuid", nullable: false),
                    Time = table.Column<double>(type: "double precision", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    Latitude = table.Column<double>(type: "double precision", nullable: true),
                    Longitude = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppFlightEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppFlightEvents_AppFlights_FlightId",
                        column: x => x.FlightId,
                        principalTable: "AppFlights",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppPerformanceMetrics",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FlightId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Value = table.Column<double>(type: "double precision", nullable: false),
                    Unit = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Threshold = table.Column<double>(type: "double precision", nullable: true),
                    Passed = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPerformanceMetrics", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppPerformanceMetrics_AppFlights_FlightId",
                        column: x => x.FlightId,
                        principalTable: "AppFlights",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppTelemetrySamples",
                columns: table => new
                {
                    FlightId = table.Column<Guid>(type: "uuid", nullable: false),
                    Index = table.Column<int>(type: "integer", nullable: false),
                    Time = table.Column<double>(type: "double precision", nullable: false),
                    Armed = table.Column<bool>(type: "boolean", nullable: false),
                    Latitude = table.Column<double>(type: "double precision", nullable: false),
                    Longitude = table.Column<double>(type: "double precision", nullable: false),
                    Altitude = table.Column<double>(type: "double precision", nullable: false),
                    GroundSpeed = table.Column<double>(type: "double precision", nullable: false),
                    Voltage = table.Column<double>(type: "double precision", nullable: false),
                    Current = table.Column<double>(type: "double precision", nullable: false),
                    MahDrawn = table.Column<double>(type: "double precision", nullable: false),
                    FlightMode = table.Column<int>(type: "integer", nullable: false),
                    RthReason = table.Column<int>(type: "integer", nullable: false),
                    Failsafe = table.Column<bool>(type: "boolean", nullable: false),
                    RcLinkOk = table.Column<bool>(type: "boolean", nullable: false),
                    SticksCentered = table.Column<bool>(type: "boolean", nullable: false),
                    GpsSats = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppTelemetrySamples", x => new { x.FlightId, x.Index });
                    table.ForeignKey(
                        name: "FK_AppTelemetrySamples_AppFlights_FlightId",
                        column: x => x.FlightId,
                        principalTable: "AppFlights",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppConfigurationScripts_DroneId",
                table: "AppConfigurationScripts",
                column: "DroneId");

            migrationBuilder.CreateIndex(
                name: "IX_AppConfigurationScripts_SafetyParameterSetId",
                table: "AppConfigurationScripts",
                column: "SafetyParameterSetId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlightEvents_FlightId",
                table: "AppFlightEvents",
                column: "FlightId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlightLogs_Checksum",
                table: "AppFlightLogs",
                column: "Checksum",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppFlights_BatteryId",
                table: "AppFlights",
                column: "BatteryId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlights_DroneId",
                table: "AppFlights",
                column: "DroneId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlights_FlightLogId_IndexInLog",
                table: "AppFlights",
                columns: new[] { "FlightLogId", "IndexInLog" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppFlights_Number",
                table: "AppFlights",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppFlights_PilotId",
                table: "AppFlights",
                column: "PilotId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlights_SafetyParameterSetId",
                table: "AppFlights",
                column: "SafetyParameterSetId");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlights_StartTime",
                table: "AppFlights",
                column: "StartTime");

            migrationBuilder.CreateIndex(
                name: "IX_AppFlights_TestSessionId",
                table: "AppFlights",
                column: "TestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_AppPerformanceMetrics_FlightId_Name",
                table: "AppPerformanceMetrics",
                columns: new[] { "FlightId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_AppPilotProfiles_Name",
                table: "AppPilotProfiles",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppPilots_PilotProfileId",
                table: "AppPilots",
                column: "PilotProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_AppPilots_SafetyParameterSetId",
                table: "AppPilots",
                column: "SafetyParameterSetId");

            migrationBuilder.CreateIndex(
                name: "IX_AppSafetyParameterSets_Name_Version",
                table: "AppSafetyParameterSets",
                columns: new[] { "Name", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppSafetyParameterSets_PreviousVersionId",
                table: "AppSafetyParameterSets",
                column: "PreviousVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_AppTestSessions_Date",
                table: "AppTestSessions",
                column: "Date");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppConfigurationScripts");

            migrationBuilder.DropTable(
                name: "AppFlightEvents");

            migrationBuilder.DropTable(
                name: "AppPerformanceMetrics");

            migrationBuilder.DropTable(
                name: "AppTelemetrySamples");

            migrationBuilder.DropTable(
                name: "AppFlights");

            migrationBuilder.DropTable(
                name: "AppBatteries");

            migrationBuilder.DropTable(
                name: "AppDrones");

            migrationBuilder.DropTable(
                name: "AppFlightLogs");

            migrationBuilder.DropTable(
                name: "AppPilots");

            migrationBuilder.DropTable(
                name: "AppTestSessions");

            migrationBuilder.DropTable(
                name: "AppPilotProfiles");

            migrationBuilder.DropTable(
                name: "AppSafetyParameterSets");
        }
    }
}
