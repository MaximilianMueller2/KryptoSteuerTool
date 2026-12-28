using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KryptoSteuer.Infrastructure.Persistence.Migrations
{
    /// <summary>Analysen und Einstellungen der KI gehören zu einem Wert. Was es schon gibt, stammt von Bitcoin.</summary>
    public partial class AiTargets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_AiSettings",
                table: "AiSettings");

            migrationBuilder.DropColumn(
                name: "Id",
                table: "AiSettings");

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "AiSettings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "crypto");

            migrationBuilder.AddColumn<string>(
                name: "Asset",
                table: "AiSettings",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "BTC");

            migrationBuilder.AddColumn<string>(
                name: "Asset",
                table: "AiAnalyses",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "BTC");

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "AiAnalyses",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "crypto");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AiSettings",
                table: "AiSettings",
                columns: new[] { "Kind", "Asset" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Die frühere Version hielte jede Zeile für Bitcoin.
            migrationBuilder.Sql("""DELETE FROM "AiAnalyses" WHERE "Kind" <> 'crypto'; DELETE FROM "AiSettings" WHERE "Kind" <> 'crypto';""");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AiSettings",
                table: "AiSettings");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "AiSettings");

            migrationBuilder.DropColumn(
                name: "Asset",
                table: "AiSettings");

            migrationBuilder.DropColumn(
                name: "Asset",
                table: "AiAnalyses");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "AiAnalyses");

            migrationBuilder.AddColumn<int>(
                name: "Id",
                table: "AiSettings",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddPrimaryKey(
                name: "PK_AiSettings",
                table: "AiSettings",
                column: "Id");
        }
    }
}
