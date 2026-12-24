using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogueService.Infrastructure.Persistence.Migrations
{
    public partial class AddExportProcessingClaim : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExportInitiatedAt",
                table: "ExportRequestTable",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ExportClaimToken",
                table: "ExportRequestTable",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExportRequestTable_ExportStatus_RequestedTime",
                table: "ExportRequestTable",
                columns: new[] { "ExportStatus", "RequestedTime" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ExportRequestTable_ExportStatus_RequestedTime",
                table: "ExportRequestTable");

            migrationBuilder.DropColumn(
                name: "ExportInitiatedAt",
                table: "ExportRequestTable");

            migrationBuilder.DropColumn(
                name: "ExportClaimToken",
                table: "ExportRequestTable");
        }
    }
}
