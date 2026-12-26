using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KryptoSteuer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveNearestMarketPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Selbst ermittelte „nächste Kurse“ konnten den Startpreis einer Börseneinführung enthalten (S/USDT: 0,07 statt rund 0,80 $).
            // Es sind abgeleitete Daten: Der Schritt „Prüfen“ ermittelt sie neu. Handkurse und EZB-Kurse bleiben.
            migrationBuilder.Sql("""DELETE FROM "Prices" WHERE "Source" LIKE 'Börsenkurs %nächster Kurs%'""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nichts rückgängig zu machen: Fehlende Kurse werden neu ermittelt.
        }
    }
}
