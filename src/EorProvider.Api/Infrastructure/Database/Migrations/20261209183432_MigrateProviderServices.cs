using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EorProvider.Api.Infrastructure.Database.Migrations
{
    /// <inheritdoc />
    public partial class MigrateProviderServices : Migration
    {
        /// <summary>Old <c>ProviderServices</c> flag bit → seeded service slug.</summary>
        private const string FlagMap = """
            SELECT 1 AS Bit, 'eor' AS Slug
            UNION ALL SELECT 2, 'contractor-of-record'
            UNION ALL SELECT 4, 'contractor-management'
            UNION ALL SELECT 8, 'global-payroll'
            UNION ALL SELECT 16, 'peo'
            UNION ALL SELECT 32, 'visa-immigration'
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Copies the flags column (Providers.Services) into ProviderServices rows before the column is dropped.
            migrationBuilder.Sql($"""
                INSERT OR IGNORE INTO "ProviderServices" ("ProviderId", "ServiceId")
                SELECT p."Id", s."Id"
                FROM "Providers" AS p
                JOIN ({FlagMap}) AS m ON (p."Services" & m.Bit) <> 0
                JOIN "Services" AS s ON s."Slug" = m.Slug;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rebuilds the flags from the rows (services without a flag are lost); AddServices.Down drops the rows.
            migrationBuilder.Sql($"""
                UPDATE "Providers" SET "Services" = COALESCE((
                    SELECT SUM(m.Bit)
                    FROM "ProviderServices" AS ps
                    JOIN "Services" AS s ON s."Id" = ps."ServiceId"
                    JOIN ({FlagMap}) AS m ON m.Slug = s."Slug"
                    WHERE ps."ProviderId" = "Providers"."Id"), 0);
                """);
        }
    }
}
