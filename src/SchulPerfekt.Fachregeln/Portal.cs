namespace SchulPerfekt.Fachregeln.Portal;

// Datenverträge der REST-API zwischen Server und PWA (geteilt, ohne Abhängigkeiten).

/// <summary>Ausgegebenes Zeugnis eines Kindes (PDF über die Prüfadresse).</summary>
public sealed record Zeugniszeile(Guid KindId, string Kind, string Titel, string Pruefcode);

/// <summary>Förderplan eines Kindes für die Eltern (FA-701): Ziele und Überprüfung; „gesehen“ nach der Kenntnisnahme.</summary>
public sealed record Foerderplanzeile(Guid Id, string Kind, string Anlass, IReadOnlyList<string> Ziele, DateOnly Evaluation, bool Gesehen);

/// <summary>Elternsprechtag in der App: Lehrkräfte je Kind zum Wünschen, nach der Veröffentlichung mit Uhrzeit.</summary>
public sealed record Sprechtagansicht(Guid SprechtagId, DateOnly Datum, string Zeit, DateOnly Frist, bool Veroeffentlicht, IReadOnlyList<Sprechkind> Kinder);

public sealed record Sprechkind(Guid KindId, string Kind, IReadOnlyList<Sprechwahl> Lehrkraefte);

public sealed record Sprechwahl(Guid PersonId, string Name, string? Raum, bool Gewuenscht, string? Termin);

public sealed record Sprechwunschanfrage(Guid SprechtagId, Guid KindId, Guid LehrkraftId, bool Dringend);

/// <summary>Zahlung für ein eigenes Kind in einer laufenden Einsammlung (FA-1608/1609): nur die eigene Familie.</summary>
public sealed record Zahlungsposten(string Zweck, DateOnly Frist, string Kind, decimal Soll, decimal Bezahlt, string Status, string Begruendung);

public sealed record Lernuebersicht(IReadOnlyList<Zeugniszeile> Zeugnisse, IReadOnlyList<Foerderplanzeile> Plaene);

/// <summary>Laufende Notfalllage für Beschäftigte in der App (Hinweis oben mit Link zum Lagebild).</summary>
public sealed record Lagehinweis(string Art, bool Uebung, DateTimeOffset Beginn, string Anweisung);

/// <summary>Ganztag eines Kindes heute (Eltern): Heimweg laut Buchung bzw. Ausnahme.</summary>
public sealed record Ganztagheute(Guid KindId, string Kind, string Heimweg, string? Ausnahme);

public sealed record Ganztagsausnahmeanfrage(Guid KindId, DateOnly Tag, string Art, TimeOnly? Uhrzeit, string? Abholer);

/// <summary>Web-Push: eingeschaltet auf dem Server, öffentlicher VAPID-Schlüssel, Zahl der eigenen Abos.</summary>
public sealed record Pushstand(bool Verfuegbar, string? Schluessel, int Abos);

public sealed record Pushanfrage(string Endpunkt, string P256dh, string Auth);

public sealed record Ich(string Name, string Kontoart, bool Lehrkraft, bool Eltern, bool Schueler, string Schule, string Kontext);

public sealed record Kind(Guid KindId, string Name, string? Klasse, string Schule);

public sealed record Folge(string Meldung, string? Hauptschritt, string? Ziel);

public sealed record Fehler(string Grundcode, string Text, string? WerDarf, string? Abhilfe);

public sealed record Krankmeldungsanfrage(IReadOnlyList<Guid> Kinder, DateOnly Von, DateOnly Bis, int? AbStunde, string? Bemerkung);

public sealed record Meldung(Guid Id, Guid KindId, string Kind, string Zeitraum, string Art, string GemeldetUm, bool Kenntnis, bool Zurueckziehbar);

public sealed record Antwortmoeglichkeit(int Nummer, string Text);

public sealed record Posteingang(Guid NachrichtId, Guid KindId, string Kind, string Titel, string Inhalt, string Wichtigkeit, string Art, DateOnly? Frist, bool Pflichtig,
    string? MeineAntwort, IReadOnlyList<Antwortmoeglichkeit> Optionen, IReadOnlyList<string> AndereAntworten, bool Nachfrage, DateTimeOffset? Versandt);

public sealed record Bestaetigungsanfrage(Guid NachrichtId, Guid KindId, string Antwort);

public sealed record Entschuldigungsanfrage(Guid KindId, DateOnly Von, DateOnly Bis, bool Attest, string? Bemerkung);

public sealed record Beurlaubungsanfrage(Guid KindId, DateOnly Von, DateOnly Bis, string Anlass, string? Text);

/// <summary>Stunde im Plan; für Eltern und Schüler/innen nur die Änderung, nie der Grund (FK-06 R8).</summary>
public sealed record Stunde(Guid StundeninstanzId, DateOnly Datum, int Nummer, string Beginn, string Ende, string Fach, string Lerngruppe, string Lehrkraft, string Raum, string? Aenderung,
    bool Entfall, bool Vertretung, Guid? MassnahmeId);

public sealed record Einwilligungszeile(Guid KindId, string Kind, Guid TextId, string Zweck, string Text, bool? MeineAntwort, string Stand);

public sealed record Einwilligungsanfrage(Guid KindId, Guid TextId, bool Erteilt);

/// <summary>Zeile der Anwesenheitsliste für die Offline-Erfassung (Erklärungen des Tages sind vorbelegt, FA-502).</summary>
public sealed record Schuelerzeile(Guid PersonId, string Name, string? Vorbelegung, bool Besonderheit, string? Beobachtung);

/// <summary>Alles, was die Lehrkraft für einen Tag offline braucht (FK-07 R4): Stunden, Lerngruppenlisten, Erklärungen.</summary>
public sealed record Lehrkrafttag(DateOnly Datum, IReadOnlyList<Stunde> Stunden, IReadOnlyDictionary<Guid, IReadOnlyList<Schuelerzeile>> Listen, IReadOnlyDictionary<Guid, string> Arbeitsauftraege,
    DateTimeOffset Stand);

public sealed record Abweichungszeile(Guid PersonId, string Art, int? Minuten);

/// <summary>Eine Erfassung aus der App, ggf. offline mit Gerätezeit gespeichert (R4).</summary>
public sealed record Erfassungsanfrage(Guid Id, Guid StundeninstanzId, DateOnly Tag, DateTimeOffset Geraetezeit, string Geraet, IReadOnlyList<Abweichungszeile> Abweichungen);

public sealed record Erfassungsergebnis(Guid Id, bool Ok, string? Text);

public sealed record Abwesenheitsanfrage(DateOnly Von, DateOnly Bis, int? AbStunde);

public sealed record Vertretungszeile(Guid MassnahmeId, DateOnly Datum, int Stunde, string Lerngruppe, string Fach, string Raum, bool Bestaetigt, string? Arbeitsauftrag);
