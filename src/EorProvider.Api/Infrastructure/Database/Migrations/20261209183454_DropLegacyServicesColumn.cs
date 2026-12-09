using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EorProvider.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class DropLegacyServicesColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Services",
                table: "Providers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Services",
                table: "Providers",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }
    }
}
