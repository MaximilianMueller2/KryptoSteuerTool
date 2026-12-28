using System.Buffers.Binary;
using System.Text;
using KryptoSteuer.Api.Market;
using KryptoSteuer.Application.Bitcoin;

namespace KryptoSteuer.Api.IntegrationTests;

public sealed class RiskSourceTests
{
    /// <summary>Kleine Stata-Datei nach der öffentlichen Beschreibung des Formats, Version 118.</summary>
    internal static byte[] Stata(params (short Month, float Other, float Value)[] rows)
    {
        var file = new List<byte>();
        void Text(string s) => file.AddRange(Encoding.ASCII.GetBytes(s));
        void Name(string s) => file.AddRange(Encoding.ASCII.GetBytes(s.PadRight(129, '\0')));
        var map = new long[14];
        Text("<stata_dta><header><release>118</release><byteorder>LSF</byteorder><K>"); file.AddRange([4, 0]); Text("</K></header>");
        map[1] = file.Count;
        Text("<map>"); var at = file.Count; file.AddRange(new byte[14 * 8]); Text("</map>");
        map[2] = file.Count;
        Text("<variable_types>"); foreach (ushort t in (ushort[])[65529, 3, 65527, 65527]) file.AddRange(BitConverter.GetBytes(t)); Text("</variable_types>");
        map[3] = file.Count;
        Text("<varnames>"); foreach (var n in (string[])["month", "note", "GPRHA", "GPRHT"]) Name(n); Text("</varnames>");
        map[9] = file.Count;
        Text("<data>");
        foreach (var (m, other, value) in rows)
        {
            file.AddRange(BitConverter.GetBytes(m)); Text("abc"); file.AddRange(BitConverter.GetBytes(other)); file.AddRange(BitConverter.GetBytes(value));
        }
        Text("</data>");
        map[10] = file.Count;
        Text("<strls></strls></stata_dta>");
        byte[] all = [.. file];
        for (var i = 0; i < 14; i++) BinaryPrimitives.WriteInt64LittleEndian(all.AsSpan(at + i * 8), map[i]);
        return all;
    }

    [Fact]
    public void Aus_der_Stata_Datei_kommen_Monat_und_Wert_ohne_fehlende()
    {
        // Monate zählen ab Januar 1960; die größte Zahl steht für „fehlt“.
        var points = StataFile.Monthly(Stata((-1, 5, 80.25f), (0, 6, float.MaxValue), (802, 7, 136.6358f)), "month", "GPRHT");
        points.Should().Equal(new SeriesPoint(new(1959, 12, 1), 80.25m), new SeriesPoint(new(2026, 11, 1), 136.6358m));
    }

    [Fact]
    public void Ein_anderer_Aufbau_wird_gemeldet_statt_geraten()
    {
        FluentActions.Invoking(() => StataFile.Monthly(Stata((0, 1, 1)), "month", "GPR")).Should().Throw<FormatException>().WithMessage("*„GPR“*");
        FluentActions.Invoking(() => StataFile.Monthly("<html>Nicht gefunden</html>"u8, "month", "GPRHT")).Should().Throw<FormatException>();
        FluentActions.Invoking(() => ExcessBondPremium.Parse("<html>")).Should().Throw<FormatException>();
    }

    [Fact]
    public void Die_Notenbank_liefert_den_Aufschlag_je_Monat() =>
        ExcessBondPremium.Parse("date,gz_spread,ebp,est_prob\n1973-01-01,1.13,-0.0464567,0.18\n1973-02-01,1.07,,0.17\n1973-03-01,1.07,0.25,0.17\n")
            .Should().Equal(new SeriesPoint(new(1973, 1, 1), -0.0465m), new SeriesPoint(new(1973, 3, 1), 0.25m));

    [Fact]
    public void Die_EZB_liefert_den_Stressindex_je_Tag()
    {
        const string key = "CISS.D.US.Z0Z.4F.EC.SS_CIN.IDX", head = "KEY,FREQ,REF_AREA,CURRENCY,PROVIDER_FM,INSTRUMENT_FM,PROVIDER_FM_ID,DATA_TYPE_FM,TIME_PERIOD,OBS_VALUE\r\n";
        EcbStress.Parse($"{head}{key},D,US,Z0Z,4F,EC,SS_CIN,IDX,2026-12-24,0.0211\r\n{key},D,US,Z0Z,4F,EC,SS_CIN,IDX,2026-12-25,0.020712345678\r\n{key},D,US,Z0Z,4F,EC,SS_CIN,IDX,2026-12-26,NaN\r\n", key)
            .Should().Equal(new SeriesPoint(new(2026, 12, 24), 0.0211m), new SeriesPoint(new(2026, 12, 25), 0.020712m));
        FluentActions.Invoking(() => EcbStress.Parse("<html>Service Unavailable</html>", key)).Should().Throw<FormatException>();
    }

    [Fact]
    public void Das_Finanzministerium_liefert_die_Nachfrage_je_Auktion()
    {
        TreasuryAuctions.Parse("""{"data":[{"auction_date":"1979-10-31","bid_to_cover_ratio":"null"},{"auction_date":"2026-11-10","bid_to_cover_ratio":"2.430000"},{"auction_date":"2027-02-10","bid_to_cover_ratio":"null"}]}""")
            .Should().Equal(new SeriesPoint(new(2026, 11, 10), 2.43m));
        FluentActions.Invoking(() => TreasuryAuctions.Parse("""{"error":"x"}""")).Should().Throw<FormatException>();
    }
}
