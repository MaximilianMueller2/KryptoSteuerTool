using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KryptoSteuer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PossessionDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Fineness",
                table: "Possessions",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LoanPayment",
                table: "Possessions",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LoanRate",
                table: "Possessions",
                type: "numeric(6,4)",
                precision: 6,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Metal",
                table: "Possessions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Unit",
                table: "Possessions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Weight",
                table: "Possessions",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Fineness",
                table: "Possessions");

            migrationBuilder.DropColumn(
                name: "LoanPayment",
                table: "Possessions");

            migrationBuilder.DropColumn(
                name: "LoanRate",
                table: "Possessions");

            migrationBuilder.DropColumn(
                name: "Metal",
                table: "Possessions");

            migrationBuilder.DropColumn(
                name: "Unit",
                table: "Possessions");

            migrationBuilder.DropColumn(
                name: "Weight",
                table: "Possessions");
        }
    }
}
