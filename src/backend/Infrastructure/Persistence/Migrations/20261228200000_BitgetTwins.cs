using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KryptoSteuer.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Bitget-Buchungen, die aus Export und API doppelt übernommen wurden, zählen nur noch einmal. Der Export nennt mehr Nachkommastellen, deshalb bleibt er gültig
    /// und die Buchung der API wird ignoriert. Rohdaten bleiben unverändert, jede Korrektur steht im Audit-Log.
    /// </summary>
    public partial class BitgetTwins : Migration
    {
        private const string Reason = "Doppelte Buchung: steht mit derselben Bitget-Nummer schon im Export";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                WITH twins AS (
                    SELECT api."Id", api."Status", api."Note"
                    FROM "Transactions" api
                    WHERE api."Source" = 'bitget-api' AND api."Status" <> 'Ignored'
                      AND (api."ExternalId" LIKE 'futures-bills:%' OR api."ExternalId" LIKE 'spot-bills:%')
                      AND EXISTS (
                        SELECT 1 FROM "Transactions" csv
                        WHERE csv."Source" = 'bitget-csv' AND csv."AccountId" = api."AccountId" AND csv."Status" <> 'Ignored'
                          AND csv."ExternalId" = replace(api."ExternalId", '-bills:', ':'))
                ), logged AS (
                    INSERT INTO "AuditLog" ("Id", "TimestampUtc", "EntityType", "EntityId", "BeforeJson", "AfterJson", "Reason")
                    SELECT gen_random_uuid(), now(), 'Transaction', "Id", jsonb_build_object('status', "Status", 'note', "Note"), jsonb_build_object('status', 'Ignored'), '{Reason}'
                    FROM twins
                )
                UPDATE "Transactions" t SET "Status" = 'Ignored', "Note" = concat_ws(' ', twins."Note", '{Reason}.')
                FROM twins WHERE t."Id" = twins."Id";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"""
                UPDATE "Transactions" t SET "Status" = a."BeforeJson"->>'status', "Note" = a."BeforeJson"->>'note'
                FROM "AuditLog" a WHERE a."EntityId" = t."Id" AND a."Reason" = '{Reason}';
                DELETE FROM "AuditLog" WHERE "Reason" = '{Reason}';
                """);
        }
    }
}
