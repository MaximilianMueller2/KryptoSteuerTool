using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KryptoSteuer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OpeningPerInflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OpeningBalanceDecisions_AccountId_AssetId",
                table: "OpeningBalanceDecisions");

            migrationBuilder.AddColumn<bool>(
                name: "Unexplained",
                table: "OpeningBalanceDecisions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_OpeningBalanceDecisions_AccountId_AssetId_HeldAtUtc",
                table: "OpeningBalanceDecisions",
                columns: new[] { "AccountId", "AssetId", "HeldAtUtc" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OpeningBalanceDecisions_AccountId_AssetId_HeldAtUtc",
                table: "OpeningBalanceDecisions");

            migrationBuilder.DropColumn(
                name: "Unexplained",
                table: "OpeningBalanceDecisions");

            migrationBuilder.CreateIndex(
                name: "IX_OpeningBalanceDecisions_AccountId_AssetId",
                table: "OpeningBalanceDecisions",
                columns: new[] { "AccountId", "AssetId" },
                unique: true);
        }
    }
}
