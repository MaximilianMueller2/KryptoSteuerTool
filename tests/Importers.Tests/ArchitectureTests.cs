using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.Importers;

namespace KryptoSteuer.Importers.Tests;

public class ArchitectureTests
{
    [Fact]
    public void Importers_kennen_weder_Infrastructure_noch_Api_noch_TaxEngine()
    {
        var projektVerweise = ImportersAssembly.Value
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(n => n is not null && n.StartsWith("KryptoSteuer.", StringComparison.Ordinal))
            .ToList();

        projektVerweise.Should().NotContain(
            new[] { "KryptoSteuer.Infrastructure", "KryptoSteuer.Api", "KryptoSteuer.TaxEngine" });
    }

    /// <summary>
    /// Allgemeine Ansichten zu Märkten und Geldanlage dürfen nichts über den Nutzer wissen. Sonst würde aus einer Einordnung für alle leicht eine Empfehlung für einen, und die braucht eine Erlaubnis.
    /// Geprüft werden Felder, Eigenschaften, Aufrufe und Rückgaben aller Typen dort.
    /// </summary>
    [Theory]
    [InlineData("KryptoSteuer.Application.Knowledge")]
    [InlineData("KryptoSteuer.Application.Market")]
    [InlineData("KryptoSteuer.Application.Assets")]
    [InlineData("KryptoSteuer.Application.Bitcoin")]
    [InlineData("KryptoSteuer.Application.Charting")]
    [InlineData("KryptoSteuer.Application.Coins")]
    [InlineData("KryptoSteuer.Application.Equities")]
    [InlineData("KryptoSteuer.Application.Risk")]
    [InlineData("KryptoSteuer.Application.News")]
    public void Marktansichten_kennen_keine_Daten_des_Nutzers(string area)
    {
        const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
        static IEnumerable<Type> Inside(Type t) => t.IsGenericType ? t.GetGenericArguments().SelectMany(Inside).Append(t) : t.HasElementType ? Inside(t.GetElementType()!) : [t];
        string[] personal = ["KryptoSteuer.Application.Finance", "KryptoSteuer.Application.Wealth", "KryptoSteuer.Application.Banking", "KryptoSteuer.Application.Tax"];
        // In „Ledger“ liegen auch Einstellungen des Marktbereichs; gemeint sind nur Konten, Buchungen und Besitz.
        Type[] own = [typeof(Account), typeof(Transaction), typeof(TransactionLeg), typeof(BankMovement), typeof(Possession), typeof(TaxProfile)];
        var types = typeof(KryptoSteuer.Application.Knowledge.LongRun).Assembly.GetTypes().Where(t => t.Namespace == area).ToList();
        types.Should().NotBeEmpty();
        var used = types.SelectMany(t => t.GetFields(all).Select(f => (t, f.FieldType)).Concat(t.GetProperties(all).Select(p => (t, p.PropertyType)))
            .Concat(t.GetMethods(all).SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType)).Concat(t.GetConstructors(all).SelectMany(c => c.GetParameters().Select(p => p.ParameterType))).Select(x => (t, x))));
        used.SelectMany(x => Inside(x.Item2).Where(i => own.Contains(i) || personal.Any(n => i.Namespace?.StartsWith(n, StringComparison.Ordinal) == true)).Select(i => $"{x.t.Name} -> {i.Name}")).Distinct().Should().BeEmpty();
    }
}
