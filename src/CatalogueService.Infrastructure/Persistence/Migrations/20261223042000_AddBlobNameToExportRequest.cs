using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogueService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBlobNameToExportRequest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BlobName",
                table: "ExportRequestTable",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BlobName",
                table: "ExportRequestTable");
        }
    }
}
