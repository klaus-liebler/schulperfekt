package de.schulperfekt.geraete

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

/** Befehlsarten wie auf dem Server (Geraetebefehlsart). */
@Serializable
enum class Befehlsart { Sperren, Entsperren, Pruefungsmodus, PruefungsmodusEnde, Zuruecksetzen, BildschirmSenden, BildschirmZeigen, BildschirmEnde, AdresseOeffnen }

@Serializable
data class Befehl(val befehlId: String, val art: Befehlsart, val parameter: String? = null)

/** Gültige Richtlinie, vom Server zur Laufzeit abgeleitet (GeraeteDienst.Ableiten). */
@Serializable
data class Richtlinie(
    val geraetId: String,
    val bezeichnung: String,
    val eigentumsmodell: String,
    val gesperrt: Boolean,
    val sperrtext: String? = null,
    val pruefungsmodus: Boolean,
    val pruefungsApp: String? = null,
    val kameraAus: Boolean,
    val installierenAus: Boolean,
    val usbDebuggingAus: Boolean,
    val abrufSekunden: Int = 60,
    val befehle: List<Befehl> = emptyList(),
    val pruefwert: String,
    /** Unterrichtsprofil der laufenden Stunde (FA-1510): nur diese Apps sind nutzbar (null = keine Einschränkung), Fokus = eine App im Vollbild. */
    val unterrichtsprofil: String? = null,
    val erlaubteApps: List<String>? = null,
    val fokusApp: String? = null,
) {
    val privatgeraet: Boolean get() = eigentumsmodell == "Privatgeraet"
}

/** Ist-Stand an den Server; quittiert ausgeführte Befehle. */
@Serializable
data class Bericht(
    val richtlinienPruefwert: String,
    val deviceOwner: Boolean,
    val gesperrt: Boolean,
    val kiosk: Boolean,
    val androidVersion: String?,
    val appVersion: String?,
    val ausgefuehrteBefehle: List<String>,
)

@Serializable
data class Einrichtungsanfrage(
    val code: String,
    val oeffentlicherSchluessel: String,
    val besitznachweis: String,
    val seriennummer: String?,
    val androidVersion: String?,
    val appVersion: String?,
)

@Serializable
data class Einrichtung(val geraetId: String, val token: String, val zertifikat: String, val caZertifikat: String, val bezeichnung: String)

@Serializable
data class Serverfehler(val grundcode: String = "UNBEKANNT", val text: String = "Unbekannter Fehler")

val JsonFormat = Json {
    ignoreUnknownKeys = true
    explicitNulls = false
}

/** Herausforderung für den Besitznachweis – muss mit GeraeteDienst.Herausforderung übereinstimmen. */
fun herausforderung(code: String) = "SchulPerfekt-Geraeteeinrichtung:${code.trim().lowercase()}"
