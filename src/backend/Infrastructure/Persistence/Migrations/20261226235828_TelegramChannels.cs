using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KryptoSteuer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TelegramChannels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SocialAccounts_Handle",
                table: "SocialAccounts");

            migrationBuilder.AlterColumn<string>(
                name: "Id",
                table: "SocialPosts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32);

            migrationBuilder.AlterColumn<string>(
                name: "LastPostId",
                table: "SocialAccounts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Handle",
                table: "SocialAccounts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(15)",
                oldMaxLength: 15);

            migrationBuilder.AddColumn<string>(
                name: "Platform",
                table: "SocialAccounts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "X");

            migrationBuilder.CreateIndex(
                name: "IX_SocialAccounts_Platform_Handle",
                table: "SocialAccounts",
                columns: new[] { "Platform", "Handle" },
                unique: true);

            // Vorschläge zum Start; wer sie entfernt, bekommt sie nicht wieder. AshCryptoTG nennt sich selbst den einzigen offiziellen Kanal, weitere gleichnamige gibt es viele.
            migrationBuilder.Sql("""
                INSERT INTO "SocialAccounts" ("Id", "Platform", "Handle", "AddedAtUtc") VALUES
                    ('6b0f3f0e-5f0c-4a53-9d5e-2f1c7a1e0001', 'Telegram', 'WatcherGuru', '2026-12-26T00:00:00Z'),
                    ('6b0f3f0e-5f0c-4a53-9d5e-2f1c7a1e0002', 'Telegram', 'AshCryptoTG', '2026-12-26T00:00:01Z');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "SocialAccounts" WHERE "Platform" = 'Telegram';""");

            migrationBuilder.DropIndex(
                name: "IX_SocialAccounts_Platform_Handle",
                table: "SocialAccounts");

            migrationBuilder.DropColumn(
                name: "Platform",
                table: "SocialAccounts");

            migrationBuilder.AlterColumn<string>(
                name: "Id",
                table: "SocialPosts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "LastPostId",
                table: "SocialAccounts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Handle",
                table: "SocialAccounts",
                type: "character varying(15)",
                maxLength: 15,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32);

            migrationBuilder.CreateIndex(
                name: "IX_SocialAccounts_Handle",
                table: "SocialAccounts",
                column: "Handle",
                unique: true);
        }
    }
}
