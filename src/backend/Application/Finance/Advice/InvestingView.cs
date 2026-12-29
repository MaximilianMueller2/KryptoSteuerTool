namespace KryptoSteuer.Application.Finance.Advice;

/// <summary>„Wie lege ich an?“: eigene Stufe, was sie früher brachte, was das fürs eigene Geld heißt und wie die Märkte stehen.</summary>
/// <param name="Crypto">Selbst gewählter Anteil an Krypto; <c>null</c> ohne Angabe.</param>
/// <param name="Conduct"><c>null</c>, wenn die Buchungen nichts zeigen.</param>
/// <param name="Mixes"><c>null</c>, solange die lange Geschichte fehlt.</param>
/// <param name="Plan"><c>null</c> ohne Stufe oder solange die Reserve nicht bekannt ist.</param>
public sealed record InvestingView(ProfileView Profile, decimal? Crypto, ConductView? Conduct, MixesView? Mixes, AllocationView? Plan, IReadOnlyList<GoalForm> Goals, IReadOnlyList<MarketNote> Markets);
