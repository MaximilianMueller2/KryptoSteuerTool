using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KryptoSteuer.Infrastructure.Persistence.Migrations
{
    /// <summary>Angaben zu Anfangsbeständen; Kurse mit 18 Nachkommastellen, weil manche Coins Bruchteile eines Cents kosten.</summary>
    public partial class OpeningBalances : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "EurPrice",
                table: "Prices",
                type: "numeric(38,18)",
                precision: 38,
                scale: 18,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(28,8)",
                oldPrecision: 28,
                oldScale: 8);

            migrationBuilder.CreateTable(
                name: "OpeningBalanceDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    HeldAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AcquiredOn = table.Column<DateOnly>(type: "date", nullable: true),
                    CostEur = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    Note = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpeningBalanceDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpeningBalanceDecisions_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OpeningBalanceDecisions_Assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "Assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OpeningBalanceDecisions_AccountId_AssetId",
                table: "OpeningBalanceDecisions",
                columns: new[] { "AccountId", "AssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OpeningBalanceDecisions_AssetId",
                table: "OpeningBalanceDecisions",
                column: "AssetId");

            // Auch diese Angaben gehören zu den Eingabedaten der Berechnung (siehe Migration TaxDataStamp).
            migrationBuilder.Sql("""
                CREATE TRIGGER touch_tax_data_stamp AFTER INSERT OR UPDATE OR DELETE OR TRUNCATE ON "OpeningBalanceDecisions"
                FOR EACH STATEMENT EXECUTE FUNCTION touch_tax_data_stamp();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OpeningBalanceDecisions");

            migrationBuilder.AlterColumn<decimal>(
                name: "EurPrice",
                table: "Prices",
                type: "numeric(28,8)",
                precision: 28,
                scale: 8,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(38,18)",
                oldPrecision: 38,
                oldScale: 18);
        }
    }
}
