using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KryptoSteuer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BankFetches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BankFetches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankFetches", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BankFetches_Key_AtUtc",
                table: "BankFetches",
                columns: new[] { "Key", "AtUtc" });

            // Abrufe der letzten Stunden zählen mit, sonst begänne der Tag mit dem Update noch einmal von vorn.
            migrationBuilder.Sql(
                """
                INSERT INTO "BankFetches" ("Id", "Key", "AtUtc")
                SELECT gen_random_uuid(), 'account:' || r."AccountId", r."LastAtUtc"
                FROM "SyncRuns" r CROSS JOIN LATERAL generate_series(1, LEAST(r."Count", 4))
                WHERE r."Provider" = 'bank' AND r."LastAtUtc" > now() - interval '25 hours'
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BankFetches");
        }
    }
}
