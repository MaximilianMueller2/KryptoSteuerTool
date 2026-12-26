using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KryptoSteuer.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Stempel für den Zwischenspeicher der Steuerdaten (<c>TaxDataCache</c>): Die Datenbank erneuert ihn selbst bei jeder Änderung an den Eingabedaten,
    /// höchstens einmal je Transaktion. So bemerkt die App jede Änderung, auch wenn sie nicht von ihr selbst kommt.
    /// </summary>
    public partial class TaxDataStamp : Migration
    {
        private static readonly string[] Tables = ["Transactions", "TransactionLegs", "Assets", "Prices", "ReviewDecisions"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE "TaxDataStamp" ("Id" boolean PRIMARY KEY DEFAULT true CHECK ("Id"), "Stamp" uuid NOT NULL);
                INSERT INTO "TaxDataStamp" ("Stamp") VALUES (gen_random_uuid());

                CREATE FUNCTION touch_tax_data_stamp() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF current_setting('kryptosteuer.stamped', true) IS DISTINCT FROM pg_current_xact_id()::text THEN
                        UPDATE "TaxDataStamp" SET "Stamp" = gen_random_uuid();
                        PERFORM set_config('kryptosteuer.stamped', pg_current_xact_id()::text, true);
                    END IF;
                    RETURN NULL;
                END $$;
                """);
            foreach (var table in Tables)
                migrationBuilder.Sql($"""
                    CREATE TRIGGER touch_tax_data_stamp AFTER INSERT OR UPDATE OR DELETE OR TRUNCATE ON "{table}"
                    FOR EACH STATEMENT EXECUTE FUNCTION touch_tax_data_stamp();
                    """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var table in Tables) migrationBuilder.Sql($"""DROP TRIGGER IF EXISTS touch_tax_data_stamp ON "{table}";""");
            migrationBuilder.Sql("""DROP FUNCTION IF EXISTS touch_tax_data_stamp(); DROP TABLE IF EXISTS "TaxDataStamp";""");
        }
    }
}
