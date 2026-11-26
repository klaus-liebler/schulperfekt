package de.schulperfekt.geraete

/** Was das Gerät gerade umgesetzt hat (aus DevicePolicyManager und dem eigenen Zustand gelesen). */
data class Istzustand(
    val gesperrt: Boolean,
    val kiosk: Boolean,
    val pruefungsApp: String?,
    val kameraAus: Boolean,
    val installierenAus: Boolean,
    val usbDebuggingAus: Boolean,
    /** Durch das Unterrichtsprofil gerade ausgesetzte Apps. */
    val gesperrteApps: Set<String> = emptySet(),
)

/** Einzelne Schritte, die der Umsetzer mit dem DevicePolicyManager ausführt. */
sealed interface Massnahme {
    data class Zuruecksetzen(val befehlId: String, val nurArbeitsprofil: Boolean) : Massnahme
    data class Sperrbildschirm(val text: String) : Massnahme
    /** Lock-Task mit einer App: Prüfungsmodus oder Fokus-App eines Unterrichtsprofils ([titel] erscheint auf dem Gerät). */
    data class Kiosk(val pruefungsApp: String?, val titel: String = "Prüfungsmodus") : Massnahme
    data object LockTaskEnde : Massnahme
    data class Kamera(val aus: Boolean) : Massnahme
    data class Einschraenkung(val schluessel: String, val an: Boolean) : Massnahme

    /** Unterrichtsprofil (FA-1510): genau diese Apps aussetzen, alle anderen wieder freigeben. */
    data class AppsAussetzen(val pakete: Set<String>) : Massnahme

    /** Bildschirmübertragung (FA-1526): Bildschirm an die Lehrkraft senden, Bild der Lehrkraft im Vollbild zeigen, beenden. */
    data class BildschirmSenden(val uebertragung: String) : Massnahme
    data class BildschirmZeigen(val uebertragung: String) : Massnahme
    data class BildschirmEnde(val uebertragung: String) : Massnahme

    /** Adresse im Browser öffnen (Podium-Runde mit Konto, FA-1426), nur auf Schulgeräten und nicht während Sperre oder Prüfungsmodus. */
    data class AdresseOeffnen(val adresse: String) : Massnahme
}

object Einschraenkungen {
    const val INSTALLIEREN = "no_install_apps"
    const val DEBUGGING = "no_debugging_features"
}

/**
 * Plant aus Soll (Richtlinie) und Ist die nötigen Schritte. Reine Funktion ohne Android-Abhängigkeit (Unit-Tests).
 *
 * - Zurücksetzen hat Vorrang und schließt alles andere aus (danach ist das Gerät nicht mehr eingerichtet).
 * - Sperre vor Prüfungsmodus: Ein gesperrtes Gerät zeigt nur den Sperrbildschirm.
 * - Bei Privatgeräten (Arbeitsprofil) gibt es keine Gerätesperre und keinen Kiosk; der Server lässt das gar nicht zu.
 * - Fokus-App des Unterrichtsprofils wie ein Kiosk, aber nachrangig zu Sperre und Prüfungsmodus.
 * - [installiert]: startbare Apps auf dem Gerät (ohne die Geräte-App); daraus folgt, was das Unterrichtsprofil aussetzt.
 * - [debugErlaubt]: im Emulator-Test bleiben adb und adb install nutzbar (Debug-Build).
 */
fun planen(soll: Richtlinie, ist: Istzustand, debugErlaubt: Boolean, installiert: Set<String> = emptySet()): List<Massnahme> {
    soll.befehle.firstOrNull { it.art == Befehlsart.Zuruecksetzen }?.let {
        return listOf(Massnahme.Zuruecksetzen(it.befehlId, soll.privatgeraet || it.parameter == "nur Arbeitsprofil"))
    }

    val schritte = mutableListOf<Massnahme>()
    if (!soll.privatgeraet) {
        when {
            soll.gesperrt -> if (!ist.gesperrt) schritte += Massnahme.Sperrbildschirm(soll.sperrtext ?: "Dieses Gerät ist von der Schule gesperrt.")
            soll.pruefungsmodus -> if (!ist.kiosk || ist.gesperrt || ist.pruefungsApp != soll.pruefungsApp) schritte += Massnahme.Kiosk(soll.pruefungsApp)
            soll.fokusApp != null -> if (!ist.kiosk || ist.gesperrt || ist.pruefungsApp != soll.fokusApp) schritte += Massnahme.Kiosk(soll.fokusApp, soll.unterrichtsprofil ?: "Unterricht")
            ist.gesperrt || ist.kiosk -> schritte += Massnahme.LockTaskEnde
        }
    }

    val aussetzen = if (soll.privatgeraet || soll.erlaubteApps == null) emptySet() else installiert - soll.erlaubteApps.toSet()
    if (aussetzen != ist.gesperrteApps) schritte += Massnahme.AppsAussetzen(aussetzen)

    if (ist.kameraAus != soll.kameraAus) schritte += Massnahme.Kamera(soll.kameraAus)
    val installierenSoll = soll.installierenAus && !debugErlaubt
    if (ist.installierenAus != installierenSoll) schritte += Massnahme.Einschraenkung(Einschraenkungen.INSTALLIEREN, installierenSoll)
    val debuggingSoll = soll.usbDebuggingAus && !debugErlaubt
    if (ist.usbDebuggingAus != debuggingSoll) schritte += Massnahme.Einschraenkung(Einschraenkungen.DEBUGGING, debuggingSoll)

    // Bildschirmübertragung: einmalige Befehle in der Reihenfolge des Servers
    for (b in soll.befehle) {
        val id = b.parameter ?: continue
        when (b.art) {
            Befehlsart.BildschirmSenden -> schritte += Massnahme.BildschirmSenden(id)
            Befehlsart.BildschirmZeigen -> if (!soll.privatgeraet) schritte += Massnahme.BildschirmZeigen(id)
            Befehlsart.BildschirmEnde -> schritte += Massnahme.BildschirmEnde(id)
            Befehlsart.AdresseOeffnen -> if (!soll.privatgeraet && !soll.gesperrt && !soll.pruefungsmodus && id.startsWith("http")) schritte += Massnahme.AdresseOeffnen(id)
            else -> Unit
        }
    }
    return schritte
}

/** Befehle, die nach dem Umsetzen als ausgeführt gemeldet werden (Zustandsbefehle sind mit der Richtlinie erledigt). */
fun quittierbar(soll: Richtlinie): List<String> =
    soll.befehle.filter { it.art != Befehlsart.Zuruecksetzen }.map { it.befehlId }
