using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EorProvider.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderDescription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Providers",
                type: "TEXT",
                maxLength: 2000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Description",
                table: "Providers");
        }
    }
}
