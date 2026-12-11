using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klinara.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddAppointmentRecurrence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RecurrenceId",
                table: "Appointments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecurrenceRule",
                table: "Appointments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppointmentRecurrences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DoctorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PatientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecurrenceRule = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    StartAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Room = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExceptionDates = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppointmentRecurrences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppointmentRecurrences_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppointmentRecurrences_AspNetUsers_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppointmentRecurrences_Clinics_ClinicId",
                        column: x => x.ClinicId,
                        principalTable: "Clinics",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AppointmentRecurrences_Patients_PatientId",
                        column: x => x.PatientId,
                        principalTable: "Patients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_RecurrenceId",
                table: "Appointments",
                column: "RecurrenceId");

            migrationBuilder.CreateIndex(
                name: "IX_AppointmentRecurrences_ClinicId",
                table: "AppointmentRecurrences",
                column: "ClinicId");

            migrationBuilder.CreateIndex(
                name: "IX_AppointmentRecurrences_ClinicId_IsActive",
                table: "AppointmentRecurrences",
                columns: new[] { "ClinicId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_AppointmentRecurrences_CreatedByUserId",
                table: "AppointmentRecurrences",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AppointmentRecurrences_DoctorId",
                table: "AppointmentRecurrences",
                column: "DoctorId");

            migrationBuilder.CreateIndex(
                name: "IX_AppointmentRecurrences_IsActive",
                table: "AppointmentRecurrences",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_AppointmentRecurrences_PatientId",
                table: "AppointmentRecurrences",
                column: "PatientId");

            migrationBuilder.AddForeignKey(
                name: "FK_Appointments_AppointmentRecurrences_RecurrenceId",
                table: "Appointments",
                column: "RecurrenceId",
                principalTable: "AppointmentRecurrences",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Appointments_Appointments_RecurrenceId",
                table: "Appointments",
                column: "RecurrenceId",
                principalTable: "Appointments",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Appointments_AppointmentRecurrences_RecurrenceId",
                table: "Appointments");

            migrationBuilder.DropForeignKey(
                name: "FK_Appointments_Appointments_RecurrenceId",
                table: "Appointments");

            migrationBuilder.DropTable(
                name: "AppointmentRecurrences");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_RecurrenceId",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "RecurrenceId",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "RecurrenceRule",
                table: "Appointments");
        }
    }
}
