namespace KryptoSteuer.Application.Knowledge;

/// <summary>Allgemeines Wissen über Geldanlage aus gemessener Geschichte. Für jeden Leser gleich: Dieser Bereich kennt weder Konten noch Einkommen noch Angaben des Nutzers, ein Architekturtest prüft das.</summary>
public sealed record KnowledgeView(LongRunView World, MixesView Mixes);
