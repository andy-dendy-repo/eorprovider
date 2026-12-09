using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EorProvider.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsVisible",
                table: "Providers",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsVisible",
                table: "Providers");
        }
    }
}
