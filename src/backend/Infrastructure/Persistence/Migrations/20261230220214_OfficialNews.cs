using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KryptoSteuer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OfficialNews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Url",
                table: "SocialPosts",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Verified",
                table: "SocialAccounts",
                type: "boolean",
                nullable: true);

            // Ausdrücklicher Wunsch: nur Kanäle, hinter denen nachweislich der echte Betreiber steht. AshCryptoTG hatte die App selbst vorgeschlagen; seine Beiträge gehen mit.
            // Neu sind der von Telegram bestätigte Kanal von Bloomberg und zwei Notenbanken; wer sie entfernt, bekommt sie nicht wieder.
            migrationBuilder.Sql("""
                DELETE FROM "SocialAccounts" WHERE "Platform" = 'Telegram' AND lower("Handle") = 'ashcryptotg';
                INSERT INTO "SocialAccounts" ("Id", "Platform", "Handle", "Name", "AddedAtUtc")
                    SELECT '6b0f3f0e-5f0c-4a53-9d5e-2f1c7a1e0003', 'Telegram', 'bloomberg', 'Bloomberg', '2026-12-30T00:00:00Z'
                    WHERE NOT EXISTS (SELECT 1 FROM "SocialAccounts" WHERE "Platform" = 'Telegram' AND lower("Handle") = 'bloomberg');
                INSERT INTO "SocialAccounts" ("Id", "Platform", "Handle", "Name", "AddedAtUtc") VALUES
                    ('6b0f3f0e-5f0c-4a53-9d5e-2f1c7a1e0004', 'Feed', 'fed', 'US-Notenbank (Fed)', '2026-12-30T00:00:01Z'),
                    ('6b0f3f0e-5f0c-4a53-9d5e-2f1c7a1e0005', 'Feed', 'ecb', 'Europäische Zentralbank', '2026-12-30T00:00:02Z');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "SocialAccounts" WHERE "Platform" = 'Feed';""");

            migrationBuilder.DropColumn(
                name: "Url",
                table: "SocialPosts");

            migrationBuilder.DropColumn(
                name: "Verified",
                table: "SocialAccounts");
        }
    }
}
