using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using KryptoSteuer.Application.Accounts;
using KryptoSteuer.Application.Ledger;
using KryptoSteuer.Application.Securities;
using KryptoSteuer.Application.Tax;
using KryptoSteuer.Application.TaxReturns.Wages;
using KryptoSteuer.Domain.Ledger;
using KryptoSteuer.TaxEngine.IncomeTax;
using KryptoSteuer.TaxEngine.Model;
using KryptoSteuer.TaxEngine.Time;

namespace KryptoSteuer.Application.TaxReturns;

/// <summary>Port: Steuerprofile und Steuererklärungen. Die übergebenen Inhalte sind bereits verschlüsselt.</summary>
public interface ITaxReturnStore
{
    Task<IReadOnlyList<TaxProfile>> ListProfilesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<TaxReturn>> ListReturnsAsync(CancellationToken cancellationToken);
    Task<TaxProfile?> GetProfileAsync(Guid id, CancellationToken cancellationToken);
    Task<TaxReturn?> GetReturnAsync(Guid id, CancellationToken cancellationToken);
    /// <summary>Speichert das Profil und ordnet ihm genau diese Konten zu (<c>null</c> = Zuordnung unverändert).</summary>
    Task SaveProfileAsync(TaxProfile profile, IReadOnlyCollection<Guid>? accountIds, CancellationToken cancellationToken);
    Task SaveReturnAsync(TaxReturn taxReturn, CancellationToken cancellationToken);
    /// <summary>Löscht Profil und Steuererklärungen; Konten und Buchungen bleiben.</summary>
    Task<bool> DeleteProfileAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> DeleteReturnAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>
/// Steuerprofile (Person oder Unternehmen) und Einkommensteuererklärungen. Krypto-Werte kommen aus der Steuer-Engine, Stammdaten aus dem Profil;
/// Ergebnis, Hinweise und Formularzeilen werden bei jedem Aufruf frisch gerechnet.
/// </summary>
public sealed class TaxReturnService(
    ITaxReturnStore store, IAccountRepository accounts, TaxRunService taxRuns, WageDocumentService wageDocuments, SecurityService securities, LedgerService ledger, IReturnSender sender, ProtectedJson json, TimeProvider clock)
{
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    private static readonly StringComparer German = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), ignoreCase: true);

    /// <param name="Submitted">Eigene Zahlen im Augenblick der Abgabe.</param>
    /// <param name="Transferred">Abgehakte Formulare mit der Prüfsumme ihrer Werte.</param>
    /// <param name="Receipt">Bestätigung, wenn die App selbst gesendet hat.</param>
    private sealed record StoredInputs(
        IReadOnlyList<ReturnArea> Areas, ReturnInputs Inputs, bool Separate = false, SubmittedFigures? Submitted = null, AssessmentNotice? Notice = null,
        IReadOnlyDictionary<string, string>? Transferred = null, SendReceipt? Receipt = null);

    /// <summary>Alles, was für eine Person und ein Jahr gerechnet wird.</summary>
    private sealed record Case(
        TaxReturn Return, TaxProfile Profile, ProfileData Data, IReadOnlySet<ReturnArea> Areas, bool Separate, ReturnInputs Own, ReturnInputs Inputs, WageView Wages,
        TaxRunResult Preview, CryptoFacts Facts, IncomeTaxInput Tax, IReadOnlyList<AreaInfo> Infos)
    {
        public string FirstName => Data.FirstName ?? Profile.DisplayName;
        public bool WageMissing => Areas.Contains(ReturnArea.Employment) && Inputs.GrossWage is null;
        public ElsterForms.Filer Filer => new(FirstName, Data, Areas, Inputs, Facts);
    }

    private DateOnly Today => BerlinTime.DateOf(clock.GetUtcNow());

    // ---- Profile ----

    public async Task<ProfileOverview> OverviewAsync(CancellationToken cancellationToken)
    {
        var profiles = await store.ListProfilesAsync(cancellationToken);
        var returns = await store.ListReturnsAsync(cancellationToken);
        // Bankkonten haben keine Buchungen für die Steuer und gehören deshalb zu keinem Profil.
        var all = (await accounts.ListAsync(cancellationToken)).Where(a => a.Type != AccountType.Bank).ToList();
        static ProfileAccount Ref(Account a) => new(a.Id, a.Name, a.Platform);
        var single = profiles.Count == 1;

        var cards = profiles.Select(p =>
        {
            var data = json.TryRead<ProfileData>(p.EncryptedData);
            return new ProfileCard(p.Id, p.Kind, p.DisplayName, data is not null, TaxIdentifiers.Mask(data?.TaxId), TaxIdentifiers.Mask(data?.TaxNumber),
                data?.TaxOffice, data?.LegalForm, data is null ? [] : Missing(p.Kind, data),
                all.Where(a => a.TaxProfileId == p.Id || (single && a.TaxProfileId is null)).Select(Ref).ToList(),
                returns.Where(r => r.ProfileId == p.Id).OrderByDescending(r => r.TaxYear)
                    .Select(r => (r, s: json.TryRead<StoredInputs>(r.EncryptedInputs)))
                    .Select(x => new ReturnListItem(x.r.Id, x.r.TaxYear, x.r.UpdatedAtUtc, x.r.SubmittedAtUtc, x.s?.Inputs.Progress, x.s?.Notice?.Result ?? x.s?.Submitted?.Refund, x.s?.Notice is not null, x.s?.Submitted?.Joint ?? false)).ToList());
        }).ToList();
        var unassigned = profiles.Count > 1 ? all.Where(a => a.TaxProfileId is null).Select(Ref).ToList() : [];
        return new ProfileOverview(cards, unassigned, Enumerable.Range(0, 5).Select(n => Today.Year - n).ToList());
    }

    public async Task<ProfileDetail?> GetProfileAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await store.GetProfileAsync(id, cancellationToken) is not { } p) return null;
        var own = await OwnAccountsAsync(p.Id, cancellationToken);
        return new ProfileDetail(p.Id, p.Kind, p.DisplayName, json.Read<ProfileData>(p.EncryptedData), own.Select(a => a.Id).ToList());
    }

    public async Task<Guid> SaveProfileAsync(Guid? id, SaveProfileRequest request, CancellationToken cancellationToken)
    {
        var data = Normalize(request.Data);
        Validate(data);
        var name = string.IsNullOrWhiteSpace(request.DisplayName)
            ? request.Kind == TaxProfileKind.Company ? data.CompanyName : $"{data.FirstName} {data.LastName}".Trim()
            : request.DisplayName.Trim();
        if (string.IsNullOrWhiteSpace(name)) throw new TaxReturnException("Bitte einen Namen eintragen.");
        if (name.Length > 200) throw new TaxReturnException("Der Name ist zu lang (höchstens 200 Zeichen).");

        var partner = await PartnerAsync(id, request.Kind, data, cancellationToken);

        var known = (await accounts.ListAsync(cancellationToken)).Select(a => a.Id).ToHashSet();
        if (request.AccountIds?.Any(a => !known.Contains(a)) == true) throw new TaxReturnException("Ein ausgewähltes Konto gibt es nicht mehr. Bitte neu laden.");

        var now = clock.GetUtcNow();
        var encrypted = json.Write(data);
        var profile = id is { } existing ? await store.GetProfileAsync(existing, cancellationToken) ?? throw new KeyNotFoundException() : null;
        if (profile is null)
        {
            profile = new TaxProfile { Kind = request.Kind, DisplayName = name, EncryptedData = encrypted, CreatedAtUtc = now, UpdatedAtUtc = now };
        }
        else
        {
            if (profile.Kind != request.Kind) throw new TaxReturnException("Die Art des Profils lässt sich nicht ändern. Bitte ein neues Profil anlegen.");
            profile.DisplayName = name;
            profile.EncryptedData = encrypted;
            profile.UpdatedAtUtc = now;
        }

        await store.SaveProfileAsync(profile, request.AccountIds, cancellationToken);
        await LinkAsync(profile.Id, data, partner, cancellationToken);
        return profile.Id;
    }

    public async Task<bool> DeleteProfileAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await store.DeleteProfileAsync(id, cancellationToken)) return false;
        await LinkAsync(id, null, null, cancellationToken);
        return true;
    }

    private async Task<TaxProfile?> PartnerAsync(Guid? id, TaxProfileKind kind, ProfileData data, CancellationToken cancellationToken)
    {
        if (data.PartnerId is not { } partnerId) return null;
        if (kind == TaxProfileKind.Company || partnerId == id) throw new TaxReturnException("Gemeinsam erklären können nur zwei verschiedene Personen.");
        var partner = await store.GetProfileAsync(partnerId, cancellationToken) ?? throw new TaxReturnException("Das Profil der anderen Person gibt es nicht mehr. Bitte neu laden.");
        if (partner.Kind == TaxProfileKind.Company) throw new TaxReturnException("Gemeinsam erklären können nur zwei verschiedene Personen.");
        if (json.TryRead<ProfileData>(partner.EncryptedData) is null) throw new TaxReturnException($"Das Profil „{partner.DisplayName}“ ist nicht lesbar.");
        return partner;
    }

    /// <summary>Hält die Verbindung eines Paares auf beiden Seiten gleich und löst alte Verbindungen zu dieser Person.</summary>
    private async Task LinkAsync(Guid id, ProfileData? data, TaxProfile? partner, CancellationToken cancellationToken)
    {
        foreach (var listed in await store.ListProfilesAsync(cancellationToken))
        {
            if (listed.Id == id || json.TryRead<ProfileData>(listed.EncryptedData) is not { } other) continue;
            var next = listed.Id == partner?.Id ? other with { PartnerId = id, MaritalStatus = "married", MarriedSince = data!.MarriedSince, FormColumn = data.FormColumn switch { "A" => "B", "B" => "A", _ => null } }
                : other.PartnerId == id || (partner is not null && other.PartnerId == partner.Id) ? other with { PartnerId = null, FormColumn = null } : other;
            if (next == other || await store.GetProfileAsync(listed.Id, cancellationToken) is not { } profile) continue;
            profile.EncryptedData = json.Write(next);
            profile.UpdatedAtUtc = clock.GetUtcNow();
            await store.SaveProfileAsync(profile, null, cancellationToken);
        }
    }

    // ---- Steuererklärungen ----

    public async Task<Guid> CreateReturnAsync(Guid profileId, int year, CancellationToken cancellationToken)
    {
        var profile = await store.GetProfileAsync(profileId, cancellationToken) ?? throw new KeyNotFoundException();
        if (profile.Kind == TaxProfileKind.Company)
            throw new TaxReturnException("Für Unternehmen erstellt die App keine Steuererklärung: Im Betriebsvermögen gelten andere Regeln (keine Haltefrist, Körperschaft- und Gewerbesteuer).");
        if (year < 2021 || year > Today.Year) throw new TaxReturnException($"Bitte ein Jahr zwischen 2021 und {Today.Year} wählen.");
        var existing = await store.ListReturnsAsync(cancellationToken);
        if (existing.Any(r => r.ProfileId == profileId && r.TaxYear == year))
            throw new TaxReturnException($"Für {year} gibt es schon eine Steuererklärung.", conflict: true);

        // Was von Jahr zu Jahr gleich bleibt, steht schon da und muss nur bestätigt werden.
        var last = existing.FirstOrDefault(r => r.ProfileId == profileId && r.TaxYear == year - 1) is { } previous ? json.TryRead<StoredInputs>(previous.EncryptedInputs) : null;
        var areas = await AreasAsync(profileId, year, last?.Areas, cancellationToken);
        var partner = await PartnerReturnAsync(json.Read<ProfileData>(profile.EncryptedData), year, cancellationToken);
        var now = clock.GetUtcNow();
        var entity = new TaxReturn
        {
            ProfileId = profileId, TaxYear = year, CreatedAtUtc = now, UpdatedAtUtc = now,
            EncryptedInputs = json.Write(new StoredInputs(areas, last is null ? new ReturnInputs() : LastYear.Carry(last.Inputs, year), partner is not null && json.Read<StoredInputs>(partner.EncryptedInputs).Separate)),
        };
        await store.SaveReturnAsync(entity, cancellationToken);
        return entity.Id;
    }

    /// <summary>Vorauswahl: alles, wozu es Daten gibt, dazu Job und Ausgaben (dort liegt meist die Erstattung). Wer im Vorjahr keinen Job hatte, hat ihn meist auch jetzt nicht.</summary>
    private async Task<IReadOnlyList<ReturnArea>> AreasAsync(Guid profileId, int year, IReadOnlyList<ReturnArea>? last, CancellationToken cancellationToken)
    {
        var preview = await taxRuns.PreviewAsync(await RequestAsync(profileId, year, new ReturnInputs(), cancellationToken), cancellationToken);
        return Enum.GetValues<ReturnArea>().Where(a => a == ReturnArea.Expenses || (a == ReturnArea.Employment ? last?.Contains(a) ?? true : Detect(a, preview).HasData)).ToList();
    }

    public async Task<bool> SaveReturnAsync(Guid id, SaveReturnRequest request, CancellationToken cancellationToken)
    {
        if (await store.GetReturnAsync(id, cancellationToken) is not { } r) return false;
        if (request.Areas.Count == 0) throw new TaxReturnException("Bitte mindestens einen Bereich auswählen.");
        ValidateInputs(request.Inputs);
        r.EncryptedInputs = json.Write(json.Read<StoredInputs>(r.EncryptedInputs) with { Areas = request.Areas.Distinct().Order().ToList(), Inputs = Tidy(request.Inputs) });
        r.UpdatedAtUtc = clock.GetUtcNow();
        // Unterlagen gehören zum Stand vor der Änderung.
        r.FilingId = null;
        await store.SaveReturnAsync(r, cancellationToken);
        return true;
    }

    /// <summary>Markiert als abgegeben und hält die eigenen Zahlen fest: Später Geändertes soll den Vergleich mit dem Bescheid nicht verfälschen.</summary>
    public async Task<bool> SetSubmittedAsync(Guid id, bool submitted, CancellationToken cancellationToken)
    {
        var figures = submitted && (await ViewAsync(id, cancellationToken))?.Estimate is { } estimate ? SubmittedFigures.From(estimate) : null;
        return await ChangeSharedAsync(id, (r, s) =>
        {
            if (!submitted && s.Receipt is not null) throw new TaxReturnException("Diese Steuererklärung liegt dem Finanzamt schon vor. Ändern geht nur mit einer berichtigten Erklärung.", conflict: true);
            r.SubmittedAtUtc = submitted ? clock.GetUtcNow() : null;
            return s with { Submitted = figures, Notice = submitted ? s.Notice : null };
        }, cancellationToken);
    }

    /// <summary>Sendet die Erklärung selbst ans Finanzamt, sobald die App das darf. Gesendet wird nur, was vollständig ist, und nie zweimal.</summary>
    public async Task<bool> SendAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await ViewAsync(id, cancellationToken) is not { } view) return false;
        if (sender.Blocker is { } reason) throw new TaxReturnException(reason, conflict: true);
        if (view.SubmittedAtUtc is not null) throw new TaxReturnException("Diese Steuererklärung ist schon abgegeben.", conflict: true);
        if (view.Estimate is not { } estimate) throw new TaxReturnException(view.EstimateNote ?? "Es fehlen noch Angaben.");
        if (view.Checks.FirstOrDefault(c => c.Severity == CheckSeverity.Error) is { } open) throw new TaxReturnException($"Vorher noch klären: {open.Text}");

        var receipt = await sender.SendAsync(view, cancellationToken);
        // Ab hier liegt die Erklärung beim Finanzamt: Das Festhalten bricht nicht mehr ab, auch wenn der Browser schließt.
        return await ChangeSharedAsync(id, (r, s) =>
        {
            r.SubmittedAtUtc = receipt.SentAtUtc;
            return s with { Submitted = SubmittedFigures.From(estimate), Receipt = receipt };
        }, CancellationToken.None);
    }

    /// <summary>Zahlen des Steuerbescheids eintragen oder entfernen (<c>null</c>).</summary>
    public Task<bool> SetNoticeAsync(Guid id, AssessmentNotice? notice, CancellationToken cancellationToken)
    {
        if (notice is not null)
        {
            if (notice is { TaxableIncome: null, IncomeTax: null, Solidarity: null, ChurchTax: null, Result: null }) throw new TaxReturnException("Bitte mindestens einen Betrag aus dem Steuerbescheid eintragen.");
            if (new[] { notice.TaxableIncome, notice.IncomeTax, notice.Solidarity, notice.ChurchTax }.Any(v => v < 0m)) throw new TaxReturnException("Beträge bitte ohne Minuszeichen eintragen.");
            if (new[] { notice.TaxableIncome, notice.IncomeTax, notice.Solidarity, notice.ChurchTax, notice.Result }.Any(v => Math.Abs(v ?? 0m) > 100_000_000m)) throw new TaxReturnException("Ein Betrag ist zu groß.");
            if (notice.IssuedOn is { } day && (day.Year < 2021 || day > Today)) throw new TaxReturnException("Bitte das Datum prüfen, das oben auf dem Steuerbescheid steht.");
        }

        return ChangeSharedAsync(id, (r, s) =>
        {
            // Wer den Bescheid hat, hat auch abgegeben.
            if (notice is not null) r.SubmittedAtUtc ??= clock.GetUtcNow();
            return s with { Notice = notice };
        }, cancellationToken);
    }

    /// <summary>Hakt ein Formular als übertragen ab. Gemerkt wird die Prüfsumme seiner Werte, damit spätere Änderungen auffallen.</summary>
    public async Task<bool> SetTransferredAsync(Guid id, TransferredRequest request, CancellationToken cancellationToken)
    {
        if (await ViewAsync(id, cancellationToken) is not { } view) return false;
        if (view.Forms.FirstOrDefault(f => f.Name == request.Form) is not { } form) throw new TaxReturnException("Dieses Formular gibt es nicht mehr. Bitte neu laden.");
        return await ChangeSharedAsync(id, (_, s) =>
        {
            var next = new Dictionary<string, string>(s.Transferred ?? new Dictionary<string, string>());
            if (request.Done) next[form.Name] = Fingerprint(form);
            else next.Remove(form.Name);
            return s with { Transferred = next };
        }, cancellationToken);
    }

    /// <summary>Beginnt die Fragen von vorn. Profil, Lohnbelege, Belege, Konten und Buchungen bleiben.</summary>
    public async Task<bool> ResetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await store.GetReturnAsync(id, cancellationToken) is not { } r) return false;
        if (r.SubmittedAtUtc is not null) throw new TaxReturnException("Diese Steuererklärung ist schon abgegeben. Nimm das zuerst zurück.");
        r.EncryptedInputs = json.Write(new StoredInputs(await AreasAsync(r.ProfileId, r.TaxYear, null, cancellationToken), new ReturnInputs(), json.Read<StoredInputs>(r.EncryptedInputs).Separate));
        r.FilingId = null;
        r.UpdatedAtUtc = clock.GetUtcNow();
        await store.SaveReturnAsync(r, cancellationToken);
        return true;
    }

    private static string Fingerprint(ElsterForm form) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', form.Lines.Select(l => $"{l.Line}|{l.Label}|{l.Copy}")))))[..16];

    private static ElsterForm Marked(ElsterForm form, IReadOnlyDictionary<string, string>? transferred) =>
        transferred?.GetValueOrDefault(form.Name) is not { } known ? form : known == Fingerprint(form) ? form with { Done = true } : form with { Changed = true };

    /// <summary>Ändert, was für eine gemeinsame Erklärung bei beiden Personen gleich ist.</summary>
    private async Task<bool> ChangeSharedAsync(Guid id, Func<TaxReturn, StoredInputs, StoredInputs> change, CancellationToken cancellationToken)
    {
        if (await store.GetReturnAsync(id, cancellationToken) is not { } r) return false;
        var partner = json.Read<StoredInputs>(r.EncryptedInputs).Separate ? null : await PartnerReturnAsync(r, cancellationToken);
        foreach (var each in new[] { r, partner }.OfType<TaxReturn>())
        {
            each.EncryptedInputs = json.Write(change(each, json.Read<StoredInputs>(each.EncryptedInputs)));
            await store.SaveReturnAsync(each, cancellationToken);
        }

        return true;
    }

    /// <summary>Gemeinsam oder einzeln erklären; die Wahl gilt immer für beide (§ 26 Abs. 2 EStG).</summary>
    public async Task<bool> SetSeparateAsync(Guid id, bool separate, CancellationToken cancellationToken)
    {
        if (await store.GetReturnAsync(id, cancellationToken) is not { } r) return false;
        foreach (var each in new[] { r, await PartnerReturnAsync(r, cancellationToken) }.OfType<TaxReturn>())
        {
            each.EncryptedInputs = json.Write(json.Read<StoredInputs>(each.EncryptedInputs) with { Separate = separate });
            each.UpdatedAtUtc = clock.GetUtcNow();
            await store.SaveReturnAsync(each, cancellationToken);
        }

        return true;
    }

    private async Task<TaxReturn?> PartnerReturnAsync(TaxReturn r, CancellationToken cancellationToken) =>
        await store.GetProfileAsync(r.ProfileId, cancellationToken) is { } p ? await PartnerReturnAsync(json.Read<ProfileData>(p.EncryptedData), r.TaxYear, cancellationToken) : null;

    private async Task<TaxReturn?> PartnerReturnAsync(ProfileData data, int year, CancellationToken cancellationToken)
    {
        if (!IsMarried(data, year) || data.PartnerId is not { } partner) return null;
        var found = (await store.ListReturnsAsync(cancellationToken)).FirstOrDefault(r => r.ProfileId == partner && r.TaxYear == year);
        return found is null ? null : await store.GetReturnAsync(found.Id, cancellationToken);
    }

    /// <summary>Gemeinsam erklären darf ein Paar schon für das Jahr der Hochzeit (§ 26 Abs. 1 EStG).</summary>
    private static bool IsMarried(ProfileData d, int year) => d.MaritalStatus == "married" && (d.MarriedSince is null || d.MarriedSince.Value.Year <= year);

    public Task<bool> DeleteReturnAsync(Guid id, CancellationToken cancellationToken) => store.DeleteReturnAsync(id, cancellationToken);

    /// <summary>Speichert einen Krypto-Report mit den Krypto-Unterlagen (Report, Kontonachweise, Rohdaten) und verknüpft sie.</summary>
    public async Task<Guid?> CreateDocumentsAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await store.GetReturnAsync(id, cancellationToken) is not { } r) return null;
        var profile = await store.GetProfileAsync(r.ProfileId, cancellationToken) ?? throw new KeyNotFoundException();
        var data = json.Read<ProfileData>(profile.EncryptedData);
        var stored = json.Read<StoredInputs>(r.EncryptedInputs);
        var request = await RequestAsync(r.ProfileId, r.TaxYear, stored.Inputs, cancellationToken);
        var name = $"{data.FirstName} {data.LastName}".Trim();
        if (name.Length == 0) name = profile.DisplayName;
        // Derselbe Stand ist schon gespeichert (z. B. über „Krypto prüfen“): verknüpfen statt doppelt anlegen.
        r.FilingId = await taxRuns.FindCurrentFilingAsync(request, name, cancellationToken)
            ?? (await taxRuns.RunAsync(request, cancellationToken, new SaveFilingRequest(request, $"Krypto-Report {r.TaxYear}", name))).Id;
        await store.SaveReturnAsync(r, cancellationToken);
        return r.FilingId;
    }

    public async Task<TaxReturnView?> ViewAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await store.GetReturnAsync(id, cancellationToken) is not { } r) return null;
        var stored = json.Read<StoredInputs>(r.EncryptedInputs);
        var me = await CaseAsync(r, cancellationToken);
        var (year, profile, data, own, inputs, wages, facts, areas) = (r.TaxYear, me.Profile, me.Data, me.Own, me.Inputs, me.Wages, me.Facts, me.Areas);

        var married = IsMarried(data, year);
        var partnerProfile = married && data.PartnerId is { } pid ? await store.GetProfileAsync(pid, cancellationToken) : null;
        var other = partnerProfile is not null && await PartnerReturnAsync(data, year, cancellationToken) is { } pr ? await CaseAsync(pr, cancellationToken) : null;

        var alone = me.WageMissing ? null : IncomeTaxEstimator.Estimate(me.Tax);
        // Gemeinsame Kinder stehen nur bei einer Person. Zusammen zählt der ganze Freibetrag, einzeln je die Hälfte.
        var (mine, theirs) = (me.Tax, other?.Tax);
        if (other is not null)
        {
            mine = mine with { Children = ReturnEstimate.Children(year, false, inputs.Children, other.Inputs.Children) };
            theirs = other.Tax with { Children = ReturnEstimate.Children(year, false, other.Inputs.Children, inputs.Children) };
            alone = me.WageMissing ? null : IncomeTaxEstimator.Estimate(mine);
        }

        var shared = me.Tax with { Children = ReturnEstimate.Children(year, true, inputs.Children, other?.Inputs.Children), SingleParentMonths = 0 };
        var partnerTax = theirs is null ? null : theirs with { Children = [], SingleParentMonths = 0 };
        var both = me.WageMissing || other is not { WageMissing: false } ? null : IncomeTaxEstimator.EstimateJoint(shared, partnerTax!);
        var joint = married && !me.Separate;
        var estimate = joint ? both : alone;
        var now = estimate is null ? null : SubmittedFigures.From(estimate);
        const string Limits = "Schätzung ohne Gewähr. Nicht berücksichtigt: Vermietung, Selbstständigkeit, private Renten, Riester, Unterhalt und Verlustvorträge bei Kapitalerträgen";
        var note = me.WageMissing ? "Lade deine Gehaltsabrechnungen hoch oder trage Bruttolohn und Lohnsteuer ein, dann siehst du hier deine voraussichtliche Erstattung."
            : joint && partnerProfile is null ? "Für ein Paar zählen die Einkünfte beider Personen. Lege für die zweite Person ein Profil an und verbinde beide Profile unter „Gemeinsam mit“."
            : joint && other is null ? $"Für das gemeinsame Ergebnis fehlen noch die Angaben von {NameOf(partnerProfile!)}."
            : joint && other!.WageMissing ? $"Für das gemeinsame Ergebnis fehlt noch der Lohn von {other.FirstName}. Ohne Job im Jahr wählst du dort den Bereich „Job“ ab."
            : estimate is null ? $"Für {year} sind die Tarifwerte noch nicht hinterlegt."
            : areas.Contains(ReturnArea.Employment) && own.GrossWage is null && wages.Missing.Count > 0 ? $"Vorläufig: Für {WageYear.MonthList(wages.Missing)} fehlt noch die Gehaltsabrechnung."
            : joint && (me.Tax.ChurchTaxRate > 0m) != (other!.Tax.ChurchTaxRate > 0m) ? Limits + ", ebenso das besondere Kirchgeld, das manche Kirchen verlangen, wenn nur eine Person Mitglied ist."
            : Limits + ".";

        // Die Unterlagen können inzwischen als Krypto-Report gelöscht oder ersetzt worden sein.
        var filingId = r.FilingId is { } f && await taxRuns.FilingExistsAsync(f, cancellationToken) ? r.FilingId : null;
        var together = joint ? other : null;
        var checks = await ChecksAsync(me, estimate, cancellationToken);
        CoupleView? couple = null;
        if (partnerProfile is not null)
        {
            var open = other is null ? 0 : (await ChecksAsync(other, estimate, cancellationToken)).Count(c => c.Severity == CheckSeverity.Error);
            couple = new CoupleView(partnerProfile.Id, NameOf(partnerProfile), other?.Return.Id, me.Separate, both, alone?.Refund,
                other is null || other.WageMissing ? null : IncomeTaxEstimator.Estimate(theirs!)?.Refund, open);
        }

        checks = checks.Concat(CoupleChecks(year, joint, me, other, couple)).OrderBy(c => c.Severity).ToList();

        // Person A laut Anleitung zum Hauptvordruck: der Ehemann (eigene Angabe), sonst Nachname, Vorname, ältere Person. Von beiden Seiten gleich.
        var forms = together is null ? ElsterForms.Build(year, [me.Filer], estimate, married && me.Separate)
            : ElsterForms.Build(year, new[] { me, together }.OrderBy(c => c.Data.FormColumn ?? "", StringComparer.Ordinal).ThenBy(c => c.Data.LastName, German).ThenBy(c => c.Data.FirstName, German)
                .ThenBy(c => c.Data.BirthDate).ThenBy(c => c.Profile.Id).Select(c => c.Filer).ToList(), estimate);
        var deadlines = new[] { me, together }.OfType<Case>()
            .Select(c => Deadline(year, c.Facts, c.Inputs, c.Areas.Contains(ReturnArea.Employment) && c.Wages.ParallelJobs)).ToList();
        return new TaxReturnView(r.Id, profile.Id, profile.DisplayName, year, me.Infos, own, checks,
            estimate, note, ReturnEstimate.Benefits(joint ? shared : mine, estimate, areas, inputs, facts, joint ? partnerTax : null, couple?.OwnRefund + couple?.PartnerRefund), ReturnEstimate.Ideas(areas, together is null ? inputs : ElsterForms.Together([inputs, together.Filer.Expenses]), facts),
            forms.Select(f => Marked(f, stored.Transferred)).ToList(), ElsterForms.LinesVerified(year),
            wages, deadlines.FirstOrDefault(d => d.LikelyMandatory) ?? deadlines[0], filingId, r.SubmittedAtUtc, r.UpdatedAtUtc, facts.Securities, couple,
            areas.Contains(ReturnArea.Employment) && IncomeTaxRules.For(year) is { } rules
                ? new WorkCostView(ReturnEstimate.WorkExpenses(year, inputs).Total + (rules.UnionFeesOnTop ? 0m : inputs.UnionFees ?? 0m), rules.WorkAllowance) : null,
            stored.Notice is { } notice ? AssessmentNotices.Compare(notice, stored.Submitted ?? now, Today) : null,
            stored.Submitted is { } then && then != now, new DirectSendView(sender.Blocker is null, sender.Blocker, stored.Receipt));
    }

    // ---- Bausteine ----

    private string NameOf(TaxProfile p) => json.TryRead<ProfileData>(p.EncryptedData)?.FirstName ?? p.DisplayName;

    private async Task<Case> CaseAsync(TaxReturn r, CancellationToken cancellationToken)
    {
        var profile = await store.GetProfileAsync(r.ProfileId, cancellationToken) ?? throw new KeyNotFoundException();
        var data = json.Read<ProfileData>(profile.EncryptedData);
        var stored = json.Read<StoredInputs>(r.EncryptedInputs);
        var (selected, own, separate) = (stored.Areas, stored.Inputs, stored.Separate);
        var areas = selected.ToHashSet();
        var year = r.TaxYear;
        // Eigene Eintragungen gehen vor, sonst gelten die Werte aus den Lohnbelegen.
        var wages = await wageDocuments.YearAsync(profile.Id, year, own.MonthsWithoutJob ?? [], cancellationToken);
        var inputs = WageInputs.Fill(own, wages.Values);

        var request = await RequestAsync(profile.Id, year, inputs, cancellationToken);
        var preview = await taxRuns.PreviewAsync(request, cancellationToken);
        var computed = await taxRuns.ComputeAsync(request, cancellationToken, throughYearEnd: true);
        var names = (await accounts.ListAsync(cancellationToken)).ToDictionary(a => a.Id, a => a.Name);
        var disposals = DisposalReport.Build(year, computed.Result, computed.Input.Assets, names);
        var facts = Facts(year, preview.Summary, computed.Result, disposals) with { Securities = await SecuritiesAsync(profile.Id, year, cancellationToken) };
        if (facts.Section23Total != 0m || disposals.Rows.Count > 0) facts = facts with { Basis = await BasisAsync(profile.Id, year, preview, facts, cancellationToken) };
        var infos = Enum.GetValues<ReturnArea>().Select(a => (a == ReturnArea.Employment ? WageInfo(wages) : Detect(a, preview)) with { Selected = areas.Contains(a) }).ToList();
        return new Case(r, profile, data, areas, separate, own, inputs, wages, preview, facts, ReturnEstimate.Input(year, data, areas, inputs, facts), infos);
    }

    private static IEnumerable<ReturnCheck> CoupleChecks(int year, bool joint, Case me, Case? other, CoupleView? couple)
    {
        if (couple is { Separate: true } && me.Areas.Contains(ReturnArea.Expenses))
            yield return new ReturnCheck(CheckSeverity.Info, "Bei der Einzelveranlagung zählen nur Ausgaben, die jede Person selbst getragen hat, bei gemeinsamen Rechnungen der eigene Anteil.", "inputs");
        if (!joint) yield break;
        if (me.Data.MarriedSince is null) yield return new ReturnCheck(CheckSeverity.Warning, $"Im Profil fehlt der Tag der Hochzeit. Gemeinsam erklären geht ab diesem Jahr; die App nimmt an, dass das für {year} gilt.", "profile");
        if (couple is null)
        {
            yield return new ReturnCheck(CheckSeverity.Warning, "Ein Paar gibt in der Regel eine gemeinsame Steuererklärung ab. Dafür fehlt noch das Profil der zweiten Person.", "profile");
            yield break;
        }

        if (couple.PartnerReturnId is null) yield return new ReturnCheck(CheckSeverity.Error, $"Die Angaben von {couple.PartnerName} für {year} fehlen noch.", "partner");
        else if (couple.PartnerOpen > 0) yield return new ReturnCheck(CheckSeverity.Error, $"{(couple.PartnerOpen == 1 ? "Ein Punkt" : $"{couple.PartnerOpen} Punkte")} bei {couple.PartnerName} noch offen.", "partner");
        if (me.Inputs.GrossWage > 0m && other?.Inputs.GrossWage > 0m)
            yield return new ReturnCheck(CheckSeverity.Info, "Ihr hattet beide Arbeitslohn. Mit den Steuerklassen III und V oder IV mit Faktor ist die Abgabe Pflicht (§ 46 Abs. 2 Nr. 3a EStG).");
        if (other is not null && me.Areas.Contains(ReturnArea.Expenses) && other.Areas.Contains(ReturnArea.Expenses))
            yield return new ReturnCheck(CheckSeverity.Info, "Gemeinsame Ausgaben wie Handwerker nur bei einer Person eintragen. Die App zählt beide zusammen.", "inputs");
    }

    /// <summary>Konten des Profils. Gibt es nur ein Profil, gehören ihm auch nicht zugeordnete Konten.</summary>
    private async Task<IReadOnlyList<Account>> OwnAccountsAsync(Guid profileId, CancellationToken cancellationToken)
    {
        var single = (await store.ListProfilesAsync(cancellationToken)).Count == 1;
        return (await accounts.ListAsync(cancellationToken)).Where(a => a.TaxProfileId == profileId || (single && a.TaxProfileId is null)).ToList();
    }

    private async Task<SecurityFacts?> SecuritiesAsync(Guid profileId, int year, CancellationToken cancellationToken) =>
        SecurityFacts.From(await securities.GetAsync(year, (await OwnAccountsAsync(profileId, cancellationToken)).Select(a => a.Id).ToHashSet(), cancellationToken));

    private async Task<TaxRunRequest> RequestAsync(Guid profileId, int year, ReturnInputs inputs, CancellationToken cancellationToken)
    {
        var own = await OwnAccountsAsync(profileId, cancellationToken);
        var all = await accounts.ListAsync(cancellationToken);
        var request = new TaxRunRequest
        {
            // Die eigene Angabe meint Verkäufe außerhalb der App und kommt zu denen aus den Depots hinzu: Die Freigrenze gilt für alle zusammen.
            Year = year, OtherPrivateSalesGainEur = (inputs.OtherPrivateSales ?? 0m) + ((await SecuritiesAsync(profileId, year, cancellationToken))?.PrivateSales ?? 0m),
            Section22ExpensesEur = inputs.Section22Expenses ?? 0m,
            // Gehören alle Konten dem Profil, bleibt der Filter leer: Dann sind Ergebnis und Prüfsumme gleich wie im Krypto-Report.
            AccountIds = own.Count == all.Count ? null : own.Select(a => a.Id).Order().ToList(),
        };
        var carry = inputs.AssessedLossCarry ?? Math.Round((await taxRuns.LossCarryAsync(request, cancellationToken)).CarryInEur, 2, MidpointRounding.AwayFromZero);
        return request with { LossCarryForwardInEur = carry };
    }

    /// <summary>Welche Konten für die Freigrenze zählen und bei welchen bis zum Jahresende etwas fehlen kann.</summary>
    private async Task<Section23Basis> BasisAsync(Guid profileId, int year, TaxRunResult run, CryptoFacts facts, CancellationToken cancellationToken)
    {
        var own = (await OwnAccountsAsync(profileId, cancellationToken)).Where(a => a.Type != AccountType.Bank).Select(a => a.Id).ToHashSet();
        var states = (await ledger.StatusAsync(cancellationToken)).Where(s => own.Contains(s.AccountId)).ToList();
        var (start, end) = (BerlinTime.ToUtc(new DateOnly(year, 1, 1), TimeOnly.MinValue), BerlinTime.ToUtc(new DateOnly(year + 1, 1, 1), TimeOnly.MinValue));
        var known = states.Where(s => s.TransactionCount > 0).ToList();
        // Ein Abruf oder eine Datei nach Silvester gilt als vollständig, auch wenn die letzte Buchung älter ist.
        bool Reaches(AccountLedgerStatus s) => clock.GetUtcNow() < end || new[] { s.CompleteUntilUtc, s.LastUpdatedUtc, s.CheckedAtUtc }.Any(t => t >= end);
        return new Section23Basis(run.Summary.Section23.FreigrenzeEur, known.Count,
            [.. known.Where(s => !Reaches(s) || s.Gaps.Any(g => g.FromUtc < end && g.ToUtc > start)).Select(s => s.Account)],
            [.. states.Where(s => s.TransactionCount == 0).Select(s => s.Account)],
            clock.GetUtcNow() < end || OpenPoints.Count(run.Findings) > 0 || facts.Securities is { OpenNeeded: > 0 });
    }

    private static CryptoFacts Facts(int year, YearSummary s, TaxEngineResult result, DisposalReport disposals)
    {
        static decimal R(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
        // Verluste: geschlossene und liquidierte Positionen mit negativem Ergebnis nach ihren Gebühren. Funding und Gebühren stecken im Nettoergebnis.
        var losses = result.Futures.Where(f => f.TaxYear == year && f.Kind is (FuturesKind.RealizedPnl or FuturesKind.Liquidation))
            .Select(f => f.AmountEur - f.FeeEur).Where(v => v < 0m).Sum(v => -v);
        return new CryptoFacts
        {
            Disposals = disposals.Rows.Where(r => r.Taxable).ToList(), OtherPrivateSales = s.Section23.OtherPrivateSalesEur,
            Section23BelowLimit = s.Section23.BelowFreigrenze, Section23Taxable = R(s.Section23.TaxableEur),
            LossCarryIn = R(s.Section23.LossCarryInEur), LossCarryUsed = R(s.Section23.LossUsedEur), LossCarryOut = R(s.Section23.LossCarryOutEur),
            Section22Income = R(s.Section22.IncomeEur), Section22Expenses = R(s.Section22.ExpensesEur),
            Section22BelowLimit = s.Section22.BelowFreigrenze, Section22Taxable = R(s.Section22.TaxableEur),
            FuturesNet = R(s.Futures.NetEur), FuturesLosses = R(losses),
        };
    }

    private static AreaInfo Detect(ReturnArea area, TaxRunResult run)
    {
        var securities = (run.NonCrypto ?? []).Where(r => r.Category is NonCryptoSummary.Securities or NonCryptoSummary.SecurityBookings
            or NonCryptoSummary.Dividends or NonCryptoSummary.Interest).ToList();
        var disposals = run.ByAccount.Sum(a => a.Disposals);
        var incomes = run.ByAccount.Sum(a => a.Incomes);
        static string E(decimal v) => v.ToString("N2", De) + " €";
        // Auch ohne Coins: Gold-Papiere mit Lieferanspruch gehören in dieselbe Anlage und zur selben Freigrenze.
        var others = run.Summary.Section23.OtherPrivateSalesEur;
        return area switch
        {
            ReturnArea.CryptoSpot => new AreaInfo(area, false, disposals > 0 || others != 0m,
                disposals == 0 ? (others == 0m ? "Keine Verkäufe im Jahr" : $"Andere private Verkäufe, Ergebnis {E(others)}") : $"{disposals.ToString("N0", De)} Verkäufe, Ergebnis {E(run.Summary.Section23.NetEur)}"),
            ReturnArea.CryptoIncome => new AreaInfo(area, false, incomes > 0,
                incomes == 0 ? "Keine Zuflüsse im Jahr" : $"{incomes.ToString("N0", De)} Zuflüsse, {E(run.Summary.Section22.IncomeEur)}"),
            ReturnArea.Futures => new AreaInfo(area, false, run.Summary.Futures.Records > 0,
                run.Summary.Futures.Records == 0 ? "Keine Futures im Jahr" : $"Ergebnis {E(run.Summary.Futures.NetEur)}"),
            ReturnArea.Securities => new AreaInfo(area, false, securities.Count > 0,
                securities.Count == 0 ? "Keine Buchungen importiert" : $"{securities.Sum(s => s.Count).ToString("N0", De)} Buchungen bei {string.Join(", ", securities.Select(s => s.Account).Distinct())}"),
            _ => new AreaInfo(area, false, false, "Handwerker, Spenden, Krankheitskosten"),
        };
    }

    private async Task<IReadOnlyList<ReturnCheck>> ChecksAsync(
        Case me, IncomeTaxEstimate? estimate, CancellationToken cancellationToken)
    {
        var (profile, data, year, areas, i, infos, run, facts) = (me.Profile, me.Data, me.Return.TaxYear, me.Areas, me.Inputs, me.Infos, me.Preview, me.Facts);
        var list = new List<ReturnCheck>();
        void Error(string text, string? target = null, string? question = null) => list.Add(new ReturnCheck(CheckSeverity.Error, text, target, question));
        void Warn(string text, string? target = null, string? question = null) => list.Add(new ReturnCheck(CheckSeverity.Warning, text, target, question));
        void Info(string text, string? target = null, string? question = null) => list.Add(new ReturnCheck(CheckSeverity.Info, text, target, question));

        if (Missing(profile.Kind, data) is { Count: > 0 } missing) Error($"Im Profil fehlt noch: {string.Join(", ", missing)}.", "profile");
        if (year >= Today.Year) Warn($"{year} ist noch nicht vorbei. Das ist eine Vorschau; abgeben kannst du ab Januar {year + 1}.");
        var crypto = areas.Contains(ReturnArea.CryptoSpot) || areas.Contains(ReturnArea.CryptoIncome) || areas.Contains(ReturnArea.Futures);
        if (crypto && OpenPoints.Count(run.Findings) is > 0 and var unresolved)
            Error($"{(unresolved == 1 ? "1 Punkt" : $"{unresolved.ToString("N0", De)} Punkte")} in deinen Krypto-Daten noch offen. Bis dahin stimmen die Beträge nicht.", "data");

        if (facts.Securities is { OpenNeeded: > 0 and var asked } && !ForeignCapital.Stated(i) && (areas.Contains(ReturnArea.Securities) || areas.Contains(ReturnArea.CryptoSpot)))
            Error($"{(asked == 1 ? "1 Frage" : $"{asked} Fragen")} zu deinen Wertpapieren noch offen. Bis dahin fehlen Beträge.", "securities");

        if (facts.Basis is { Behind: { Count: > 0 } behind } && (crypto || facts.OtherPrivateSales != 0m))
            Warn($"Von {string.Join(", ", behind)} fehlen Buchungen aus {year}. Verkäufe von dort zählen noch nicht mit.", "accounts");
        if (i.OtherPrivateSales is not null && facts.Securities is { PrivateSales: not 0m and var papers } && areas.Contains(ReturnArea.CryptoSpot))
            Info($"Deine Angabe zu anderen Verkäufen kommt zu {papers.ToString("N2", De)} € aus deinen Depots hinzu. Gold-Papiere aus den Depots hier also nicht noch einmal eintragen.", "inputs", "othersales");

        // Alle Einkünfte gehören in die Erklärung: abgewählte Bereiche mit steuerpflichtigem Ergebnis melden.
        bool Skipped(ReturnArea a) => !areas.Contains(a) && infos.First(x => x.Area == a).HasData;
        if (Skipped(ReturnArea.CryptoSpot) && !(facts.Section23BelowLimit && facts.Section23Total >= 0m)) Warn("Du hast Verkäufe von Coins und Gold abgewählt, sie müssen aber erklärt werden.", "areas", "income");
        if (Skipped(ReturnArea.CryptoIncome) && !facts.Section22BelowLimit) Warn("Du hast Staking und Boni abgewählt, sie müssen aber erklärt werden.", "areas", "income");
        if (Skipped(ReturnArea.Futures)) Warn("Du hast Futures abgewählt. Gewinne ohne deutschen Steuerabzug müssen immer erklärt werden.", "areas", "income");
        if (!areas.Contains(ReturnArea.Securities) && facts.Securities is { ForeignAccounts.Count: > 0 }) Warn("Du hast Aktien und ETF abgewählt. Erträge ohne deutschen Steuerabzug müssen immer erklärt werden.", "areas", "income");

        if ((i.OtherIncomeKinds ?? []).Contains(OtherIncomeKind.Pension) && (i.PensionGross is null || i.PensionStartYear is null))
            Warn("Deine gesetzliche Rente zählt erst mit Betrag und Beginn. Eine private Rente rechnet die App nicht mit, sie gehört auch in die Anlage R.", "inputs", "pension");
        if (i.PensionIncrease > (i.PensionGross ?? 0m)) Error("Der Rentenanpassungsbetrag ist ein Teil der Rente und kann nicht höher sein.", "inputs", "pension");
        ChildChecks(year, data, i, Error, Warn, Info);
        if (i.HomeStudy > 0m && i.HomeOfficeDays > 0) Info("Arbeitszimmer und Homeoffice-Tage zählen nicht für dieselbe Zeit.", "inputs", "homeoffice");
        if (i.CareGrade is not null && i.CareCosts > 0m) Info("Für die Pflege derselben Person zählt entweder der Pauschbetrag oder die Kosten.", "inputs", "care");
        if (i.SavingsBonus == true) Info($"Arbeitnehmer-Sparzulage gibt es in der Regel bis zu einem zu versteuernden Einkommen von {(IsMarried(data, year) ? "80.000 € zu zweit" : "40.000 €")}. Den Betrag setzt das Finanzamt fest, die Schätzung enthält ihn nicht.");
        foreach (var kind in (i.OtherIncomeKinds ?? []).Distinct().Where(Uncounted.ContainsKey))
            Warn($"{Uncounted[kind].Income} rechnet die App nicht mit, die Schätzung ist deshalb unvollständig. In Mein ELSTER gehört dafür die {Uncounted[kind].Form} dazu.", "areas", "income");
        if ((i.Answers ?? new Dictionary<string, string>()).Where(a => a.Value == Answer.Later).Select(a => a.Key).ToList() is { Count: > 0 } later)
            Warn(later.Count == 1 ? "1 Frage ist für später vorgemerkt." : $"{later.Count} Fragen sind für später vorgemerkt.", "inputs", later[0]);

        if ((await store.ListProfilesAsync(cancellationToken)).Count > 1 && (await accounts.ListAsync(cancellationToken)).Count(a => a.TaxProfileId is null && a.Type != AccountType.Bank) is > 0 and var open)
            Warn(open == 1 ? "Ein Konto gehört noch zu keinem Profil und fehlt deshalb in der Rechnung." : $"{open} Konten gehören noch zu keinem Profil und fehlen deshalb in der Rechnung.", "profile");

        if (areas.Contains(ReturnArea.Employment))
        {
            if (i.GrossWage is null) Info("Bruttolohn und Lohnsteuer fehlen noch. Am einfachsten lädst du deine Gehaltsabrechnungen hoch.", "inputs", "wages");
            if (i.WageTax > i.GrossWage) Error("Die Lohnsteuer ist höher als der Bruttolohn. Bitte prüfen.", "inputs", "wages");
            if (i is { CommuteKilometres: > 0 } != i is { CommuteDays: > 0 }) Warn("Für den Arbeitsweg braucht es Kilometer und Tage.", "inputs", "commute");
            if ((i.CommuteDays ?? 0) + (i.HomeOfficeDays ?? 0) > 260) Warn("Arbeitsweg und Homeoffice ergeben zusammen mehr als 260 Tage. Bitte prüfen.", "inputs", "commute");
            if (i.HomeOfficeDays > IncomeTaxRules.HomeOfficeMaxDays) Info($"Homeoffice zählt höchstens an {IncomeTaxRules.HomeOfficeMaxDays} Tagen.", "inputs", "homeoffice");
        }

        if (areas.Contains(ReturnArea.Securities))
        {
            if (facts.Securities is { ForeignAccounts.Count: > 0 } s && !ForeignCapital.Stated(i))
                Info($"Die Werte ohne deutschen Steuerabzug kommen aus deinen Buchungen bei {string.Join(", ", s.ForeignAccounts)}.", "securities");
            if (facts.Securities is { DomesticAccounts.Count: > 0 } d && i.DomesticIncome is { } stated && Math.Abs(stated - d.DomesticIncome) is var gap && gap > Math.Max(5m, stated * 0.02m))
                Info($"Deine Buchungen ergeben {d.DomesticIncome.ToString("N2", De)} € Kapitalerträge, die Steuerbescheinigung {stated.ToString("N2", De)} €. Es gilt die Bescheinigung."
                    + (d.OpenCompare > 0 ? " Für einen genauen Vergleich sind noch Fragen zu deinen Papieren offen." : ""), "securities");
            if (facts.Securities is { LossOffsetOpen: true } && i.DomesticLossesOther is null && i.DomesticLossesStocks is null)
                Info("Bei einem Broker blieb ein Verlust übrig, bei einem anderen fiel Steuer an. Beides zusammen verrechnet nur das Finanzamt, und nur mit einer Verlustbescheinigung.", "securities");
            if (i.DomesticIncome is null && (facts.Securities is null ? infos.First(x => x.Area == ReturnArea.Securities).HasData : facts.Securities.DomesticAccounts.Count > 0))
                Info("Aktien und ETF: Werte aus der Jahressteuerbescheinigung deines Brokers eintragen. Hat der Broker alles versteuert, darfst du sie auch weglassen.", "inputs", "broker");
            if (i.WithheldTax > ((i.DomesticIncome ?? 0m) * 0.25m) + 1m) Warn("Die Kapitalertragsteuer ist höher als 25 % der Kapitalerträge. Bitte mit der Steuerbescheinigung vergleichen.", "inputs", "broker");
            if (i.DomesticStockGains > (i.DomesticIncome ?? 0m)) Warn("Die Aktiengewinne sind höher als die gesamten Kapitalerträge. Bitte prüfen.", "inputs", "broker");
            if ((i.AllowanceUsed ?? 0m) + (i.AllowanceUsedElsewhere ?? 0m) > 1000m && data.MaritalStatus != "married") Warn("Der Sparer-Pauschbetrag beträgt für eine Person höchstens 1.000 €.", "inputs", "broker");
            if (estimate is { TariffForCapital: true } && i.AllowanceUsedElsewhere > 0m)
                Warn("Für die Günstigerprüfung müssen alle Kapitalerträge erklärt sein. Trage auch die Erträge ein, für die der Pauschbetrag schon genutzt wurde.", "inputs", "broker");
            if (i.DomesticLossesOther > 0m || i.DomesticLossesStocks > 0m) Info("Für diese Verluste braucht das Finanzamt die Verlustbescheinigung deines Brokers.");
        }

        if (areas.Contains(ReturnArea.CryptoSpot) && facts.LossCarryIn > 0m && i.AssessedLossCarry is null)
            Warn($"Aus deinen Daten ergeben sich {facts.LossCarryIn.ToString("N2", De)} € Krypto-Verluste aus Vorjahren. Sie zählen nur, wenn sie in den Vorjahren erklärt und festgestellt wurden. Trage den Betrag aus dem Bescheid ein, sonst 0.", "inputs", "losscarry");
        if (areas.Contains(ReturnArea.Employment)) list.AddRange(WageInputs.Checks(year, me.Own, me.Wages, Today));
        return list;
    }

    private static void ChildChecks(int year, ProfileData data, ReturnInputs i, Action<string, string?, string?> error, Action<string, string?, string?> warn, Action<string, string?, string?> info)
    {
        foreach (var c in i.Children ?? [])
        {
            var name = string.IsNullOrWhiteSpace(c.Name) ? "ein Kind" : c.Name;
            if (c.BirthDate is null) error($"Für {name} fehlt der Geburtstag.", "inputs", "children");
            else if (c.Months(year) == 0)
                warn(c.BirthDate.Value.Year > year ? $"{name} ist erst nach {year} geboren und zählt noch nicht." : $"{name} zählt nicht: Ab 18 gibt es Kindergeld nur in Ausbildung und bis 25.", "inputs", "children");
            else if (c.TaxId is null) warn($"Für {name} fehlt die Steuer-ID. Ohne sie gibt es weder Kindergeld noch Freibetrag.", "inputs", "children");
            if (c.TaxId is not null && !TaxIdentifiers.IsTaxId(c.TaxId)) error($"Die Steuer-ID von {name} stimmt nicht: Sie hat 11 Ziffern mit einer Prüfziffer.", "inputs", "children");
            if (c.Childcare > 0m && c.BirthDate is not null && !c.CareCounts(year)) info($"Betreuungskosten zählen nur bis zum 14. Geburtstag, bei {name} also nicht mehr.", "inputs", "children");
            if (c.OtherParent == OtherParent.Spouse && !IsMarried(data, year)) warn($"Bei {name} steht als anderer Elternteil die Person, mit der du verheiratet bist. Im Profil steht das nicht.", "inputs", "children");
        }

        if (i.SingleParent == true && IsMarried(data, year)) warn("Der Entlastungsbetrag für Alleinerziehende gilt nicht für Paare, die gemeinsam erklären.", "inputs", "singleparent");
    }

    /// <summary>Einnahmen, die erklärt werden müssen, für die es hier aber keine Rechnung gibt.</summary>
    private static readonly Dictionary<OtherIncomeKind, (string Income, string Form)> Uncounted = new()
    {
        [OtherIncomeKind.Freelance] = ("Deine freiberuflichen Einnahmen", "Anlage S"),
        [OtherIncomeKind.Business] = ("Dein Gewerbe", "Anlage G"), [OtherIncomeKind.Rental] = ("Deine Einnahmen aus Vermietung", "Anlage V"),
        [OtherIncomeKind.Farming] = ("Deine Land- und Forstwirtschaft", "Anlage L"),
    };

    private static AreaInfo WageInfo(WageView wages) => new(ReturnArea.Employment, false, wages.Values.Count > 0,
        wages.Values.Count == 0 ? "Aus deinen Gehaltsabrechnungen"
            : wages.Missing.Count == 0 ? $"Lohn {wages.Values.GetValueOrDefault(WageField.GrossWage).ToString("N2", De)} €, nichts fehlt" : $"Es fehlt noch: {WageYear.MonthList(wages.Missing)}");

    private ReturnDeadline Deadline(int year, CryptoFacts c, ReturnInputs i, bool parallelJobs)
    {
        var other = c.Section23Taxable + c.Section22Taxable;
        var abroad = ForeignCapital.Of(i, c);
        var untaxedCapital = c.FuturesNet + abroad.Net + abroad.FundsTaxable;
        var increase = Math.Min(i.PensionIncrease ?? 0m, i.PensionGross ?? 0m);
        var pension = i.PensionStartYear is { } since ? (((i.PensionGross ?? 0m) - increase) * IncomeTaxRules.PensionShare(since)) + increase - IncomeTaxRules.PensionExpenses + other : 0m;
        var (mandatory, reason) = untaxedCapital > 1000m ? (true, "Du hast Kapitalerträge ohne deutschen Steuerabzug (z. B. Futures).")
            : (i.WageReplacement ?? 0m) + (i.TransferPayments ?? 0m) > 410m ? (true, "Du hast mehr als 410 € Lohnersatz bekommen, etwa Elterngeld oder Krankengeld.")
            : pension > (i.GrossWage > 0m ? 410m : IncomeTaxRules.For(year)?.BasicAllowance ?? 0m)
                ? (true, i.GrossWage > 0m ? "Du hast neben dem Lohn eine Rente bekommen." : "Der steuerpflichtige Teil deiner Rente liegt über dem Grundfreibetrag.")
            : parallelJobs ? (true, "Du hattest mehrere Jobs zur selben Zeit.")
            : other > 410m ? (true, "Du hast mehr als 410 € steuerpflichtige Einkünfte neben dem Lohn.")
            : i.AssessedLossCarry > 0m ? (true, "Für dich wurde ein Verlustvortrag festgestellt.")
            : (false, "Nach deinen Angaben ist die Abgabe voraussichtlich freiwillig.");
        return ReturnDeadlines.For(year, Today, mandatory, reason);
    }

    private static List<string> Missing(TaxProfileKind kind, ProfileData d)
    {
        (string Label, string? Value)[] required = kind == TaxProfileKind.Company
            ? [("Firmenname", d.CompanyName), ("Rechtsform", d.LegalForm), ("Steuernummer", d.TaxNumber), ("Finanzamt", d.TaxOffice)]
            : [("Vorname", d.FirstName), ("Nachname", d.LastName), ("Geburtsdatum", d.BirthDate?.ToString(De)), ("Steuer-ID", d.TaxId), ("Straße", d.Street),
               ("Hausnummer", d.HouseNumber), ("Postleitzahl", d.PostalCode), ("Ort", d.City), ("Bundesland", d.State), ("Religion", d.Religion),
               ("Familienstand", d.MaritalStatus), ("IBAN", d.Iban)];
        return required.Where(r => string.IsNullOrWhiteSpace(r.Value)).Select(r => r.Label).ToList();
    }

    private static ProfileData Normalize(ProfileData d)
    {
        static string? T(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        var married = d.MaritalStatus?.Trim() == "married";
        return d with
        {
            PartnerId = married ? d.PartnerId : null, MarriedSince = married ? d.MarriedSince : null, FormColumn = married && d.PartnerId is not null && d.FormColumn is "A" or "B" ? d.FormColumn : null,
            FirstName = T(d.FirstName), LastName = T(d.LastName), Occupation = T(d.Occupation), TaxId = TaxIdentifiers.Compact(d.TaxId), TaxNumber = T(d.TaxNumber),
            TaxOffice = T(d.TaxOffice), Street = T(d.Street), HouseNumber = T(d.HouseNumber), PostalCode = T(d.PostalCode), City = T(d.City), State = T(d.State),
            Religion = T(d.Religion), MaritalStatus = T(d.MaritalStatus), Iban = TaxIdentifiers.Compact(d.Iban), CompanyName = T(d.CompanyName),
            LegalForm = T(d.LegalForm), VatId = TaxIdentifiers.Compact(d.VatId), BusinessId = TaxIdentifiers.Compact(d.BusinessId),
        };
    }

    private void Validate(ProfileData d)
    {
        if (d.TaxId is not null && !TaxIdentifiers.IsTaxId(d.TaxId)) throw new TaxReturnException("Die Steuer-ID stimmt nicht: Sie hat 11 Ziffern mit einer Prüfziffer. Bitte vergleichen.");
        if (d.Iban is not null && !TaxIdentifiers.IsIban(d.Iban)) throw new TaxReturnException("Die IBAN stimmt nicht. Bitte vergleichen.");
        if (d.PostalCode is not null && (d.PostalCode.Length != 5 || !d.PostalCode.All(char.IsAsciiDigit))) throw new TaxReturnException("Die Postleitzahl hat 5 Ziffern.");
        if (d.BirthDate is { } b && (b.Year < 1900 || b > Today)) throw new TaxReturnException("Das Geburtsdatum stimmt nicht.");
        if (d.MarriedSince is { } m && (m.Year < 1930 || m > Today)) throw new TaxReturnException("Der Tag der Hochzeit stimmt nicht.");
        var texts = new[] { d.FirstName, d.LastName, d.Occupation, d.TaxNumber, d.TaxOffice, d.Street, d.HouseNumber, d.City, d.State, d.Religion, d.MaritalStatus, d.CompanyName, d.LegalForm, d.VatId, d.BusinessId };
        if (texts.Any(t => t?.Length > 200)) throw new TaxReturnException("Eine Angabe ist zu lang (höchstens 200 Zeichen).");
    }

    /// <summary>Nur diese Felder dürfen negativ sein (Verlust); alles andere sind positive Beträge oder Anzahlen.</summary>
    private static readonly HashSet<string> Signed = [nameof(ReturnInputs.ForeignFundGains), nameof(ReturnInputs.OtherPrivateSales)];

    private static ReturnInputs Tidy(ReturnInputs i) => i.Children is null ? i
        : i with { Children = [.. i.Children.Select(c => c with { Name = string.IsNullOrWhiteSpace(c.Name) ? null : c.Name.Trim(), TaxId = TaxIdentifiers.Compact(c.TaxId) })] };

    private static void ValidateInputs(ReturnInputs inputs)
    {
        foreach (var p in typeof(ReturnInputs).GetProperties())
        {
            decimal? value = p.GetValue(inputs) switch { decimal d => d, int n => n, _ => null };
            if (value is null) continue;
            if (value < 0m && !Signed.Contains(p.Name)) throw new TaxReturnException("Beträge bitte ohne Minuszeichen eintragen.");
            if (Math.Abs(value.Value) > 1_000_000_000m) throw new TaxReturnException("Ein Betrag ist zu groß.");
        }

        if (inputs.Progress > 100 || inputs.Answers is { } answers && (answers.Count > 200 || answers.Any(a => a.Key.Length is 0 or > 40 || !Answer.All.Contains(a.Value))))
            throw new TaxReturnException("Eine Antwort ist nicht lesbar. Bitte neu laden.");
        if (inputs.MonthsWithoutJob?.Any(m => m is < 1 or > 12) == true) throw new TaxReturnException("Ein Monat liegt zwischen 1 und 12.");
        if (inputs.PensionStartYear is < 1950 or > 2100) throw new TaxReturnException("Bitte das Jahr eintragen, in dem die Rente begann, z. B. 2019.");
        if (inputs.CareGrade is < 2 or > 5) throw new TaxReturnException("Der Pflegegrad liegt zwischen 2 und 5.");
        if (inputs.DisabilityGrade is < 20 or > 100) throw new TaxReturnException("Der Grad der Behinderung liegt zwischen 20 und 100.");
        if (inputs.Children is { Count: > 20 }) throw new TaxReturnException("Es sind höchstens 20 Kinder möglich.");
        foreach (var c in inputs.Children ?? [])
        {
            if (c.Name?.Length > 200 || c.TaxId?.Length > 50) throw new TaxReturnException("Eine Angabe ist zu lang (höchstens 200 Zeichen).");
            if (c.BirthDate is { Year: < 1930 or > 2100 }) throw new TaxReturnException("Das Geburtsdatum eines Kindes stimmt nicht.");
            if (c.Childcare < 0m || c.SchoolFees < 0m) throw new TaxReturnException("Beträge bitte ohne Minuszeichen eintragen.");
            if (c.Childcare > 1_000_000m || c.SchoolFees > 1_000_000m) throw new TaxReturnException("Ein Betrag ist zu groß.");
            if (c.TrainingMonths is < 0 or > 12 || c.AwayMonths is < 0 or > 12) throw new TaxReturnException("Ein Jahr hat 12 Monate.");
            if (c.DisabilityGrade is < 20 or > 100) throw new TaxReturnException("Der Grad der Behinderung liegt zwischen 20 und 100.");
        }

        if (inputs.CommuteDays > 366 || inputs.HomeOfficeDays > 366) throw new TaxReturnException("Ein Jahr hat höchstens 366 Tage.");
        if (inputs.CommuteKilometres > 2000) throw new TaxReturnException("Bitte die einfache Entfernung zur Arbeit in Kilometern eintragen.");
    }
}
