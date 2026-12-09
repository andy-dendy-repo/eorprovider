using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EorProvider.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class RenameEorServiceSlug : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 1,
                column: "Slug",
                value: "employer-of-record");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 1,
                column: "Slug",
                value: "eor");
        }
    }
}
