using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klinara.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddOtpResendLogAndStrikeBlocking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OtpResendLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ClinicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OtpResendLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OtpResendLogs_Clinics_ClinicId",
                        column: x => x.ClinicId,
                        principalTable: "Clinics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OtpResendLogs_ClinicId_Email_RequestedAt",
                table: "OtpResendLogs",
                columns: new[] { "ClinicId", "Email", "RequestedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OtpResendLogs");
        }
    }
}
