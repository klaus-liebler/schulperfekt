package de.schulperfekt.geraete

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class MassnahmenTest {
    // Antwort von GET /geraet/richtlinie im Format des Servers (camelCase, Enums als Text)
    private val serverJson = """
        {"geraetId":"0193a1b2-0000-7000-8000-000000000001","bezeichnung":"Tablet 2b-01","eigentumsmodell":"Schulgeraet",
         "gesperrt":true,"sperrtext":"Bitte im Sekretariat melden.","pruefungsmodus":false,"pruefungsApp":null,"kameraAus":false,
         "installierenAus":true,"usbDebuggingAus":true,"abrufSekunden":60,
         "befehle":[{"befehlId":"b1","art":"Sperren","parameter":"Bitte im Sekretariat melden."}],"pruefwert":"abcdef0123456789","unbekannt":1}
    """.trimIndent()

    private val frei = Istzustand(gesperrt = false, kiosk = false, pruefungsApp = null, kameraAus = false, installierenAus = true, usbDebuggingAus = true)

    private fun soll(vararg befehle: Befehl, gesperrt: Boolean = false, pruefung: Boolean = false, modell: String = "Schulgeraet") =
        Richtlinie("g", "Tablet", modell, gesperrt, null, pruefung, if (pruefung) "de.schulperfekt.geraete" else null, pruefung,
            modell != "Privatgeraet", modell != "Privatgeraet", 60, befehle.toList(), "p")

    @Test
    fun serverantwort_wird_gelesen_und_unbekannte_Felder_ignoriert() {
        val r = JsonFormat.decodeFromString(Richtlinie.serializer(), serverJson)
        assertTrue(r.gesperrt)
        assertEquals(Befehlsart.Sperren, r.befehle.single().art)
        assertEquals(listOf(Massnahme.Sperrbildschirm("Bitte im Sekretariat melden.")), planen(r, frei, debugErlaubt = false))
        assertEquals(listOf("b1"), quittierbar(r))
    }

    @Test
    fun nichts_zu_tun_wenn_Ist_gleich_Soll() {
        assertEquals(emptyList<Massnahme>(), planen(soll(), frei, debugErlaubt = false))
    }

    @Test
    fun Pruefungsmodus_setzt_Kiosk_und_Kamera() {
        val schritte = planen(soll(pruefung = true), frei, debugErlaubt = false)
        assertEquals(listOf(Massnahme.Kiosk("de.schulperfekt.geraete"), Massnahme.Kamera(true)), schritte)
    }

    @Test
    fun Sperre_hat_Vorrang_vor_Pruefungsmodus_und_Ende_hebt_LockTask_auf() {
        val beides = soll(gesperrt = true, pruefung = true)
        assertTrue(planen(beides, frei, false).first() is Massnahme.Sperrbildschirm)
        val gesperrt = frei.copy(gesperrt = true)
        assertEquals(listOf(Massnahme.LockTaskEnde), planen(soll(), gesperrt, false))
    }

    @Test
    fun Zuruecksetzen_schliesst_alles_andere_aus_und_wird_nicht_vorab_quittiert() {
        val r = soll(Befehl("s", Befehlsart.Sperren), Befehl("z", Befehlsart.Zuruecksetzen), gesperrt = true)
        assertEquals(listOf(Massnahme.Zuruecksetzen("z", nurArbeitsprofil = false)), planen(r, frei, false))
        assertEquals(listOf("s"), quittierbar(r))
    }

    @Test
    fun Privatgeraet_kein_Kiosk_und_Zuruecksetzen_nur_Arbeitsprofil() {
        val privat = soll(pruefung = true, modell = "Privatgeraet")
        val ist = frei.copy(installierenAus = false, usbDebuggingAus = false)
        assertEquals(listOf(Massnahme.Kamera(true)), planen(privat, ist, false))
        val reset = soll(Befehl("z", Befehlsart.Zuruecksetzen), modell = "Privatgeraet")
        assertEquals(listOf(Massnahme.Zuruecksetzen("z", nurArbeitsprofil = true)), planen(reset, ist, false))
    }

    @Test
    fun Debug_Build_laesst_adb_im_Emulator_an() {
        val schritte = planen(soll(), frei, debugErlaubt = true)
        assertEquals(
            listOf(Massnahme.Einschraenkung(Einschraenkungen.INSTALLIEREN, false), Massnahme.Einschraenkung(Einschraenkungen.DEBUGGING, false)),
            schritte,
        )
    }

    @Test
    fun Bildschirmbefehle_werden_zu_Schritten_in_Serverreihenfolge() {
        val r = soll(Befehl("a", Befehlsart.BildschirmSenden, "u1"), Befehl("b", Befehlsart.BildschirmZeigen, "u2"), Befehl("c", Befehlsart.BildschirmEnde, "u1"))
        assertEquals(
            listOf(Massnahme.BildschirmSenden("u1"), Massnahme.BildschirmZeigen("u2"), Massnahme.BildschirmEnde("u1")),
            planen(r, frei, debugErlaubt = false),
        )
        assertEquals(listOf("a", "b", "c"), quittierbar(r))
    }

    @Test
    fun Podium_oeffnet_Adresse_nur_auf_freien_Schulgeraeten() {
        val url = "https://schule.example/podium/#/konto/123456"
        assertEquals(listOf(Massnahme.AdresseOeffnen(url)), planen(soll(Befehl("a", Befehlsart.AdresseOeffnen, url)), frei, false))
        assertEquals(emptyList<Massnahme>(), planen(soll(Befehl("a", Befehlsart.AdresseOeffnen, "javascript:alert(1)")), frei, false))
        val privat = frei.copy(installierenAus = false, usbDebuggingAus = false)
        assertEquals(emptyList<Massnahme>(), planen(soll(Befehl("a", Befehlsart.AdresseOeffnen, url), modell = "Privatgeraet"), privat, false))
        assertTrue(planen(soll(Befehl("a", Befehlsart.AdresseOeffnen, url), pruefung = true), frei, false).none { it is Massnahme.AdresseOeffnen })
    }

    @Test
    fun Privatgeraet_zeigt_nicht_im_gesperrten_Vollbild_sendet_aber_mit_Zustimmung() {
        val r = soll(Befehl("a", Befehlsart.BildschirmZeigen, "u2"), Befehl("b", Befehlsart.BildschirmSenden, "u1"), modell = "Privatgeraet")
        val ist = frei.copy(installierenAus = false, usbDebuggingAus = false)
        assertEquals(listOf(Massnahme.BildschirmSenden("u1")), planen(r, ist, false))
    }

    @Test
    fun Unterrichtsprofil_setzt_nicht_erlaubte_Apps_aus_und_gibt_sie_danach_frei() {
        val installiert = setOf("org.lernapp", "com.browser", "com.spiel")
        val profil = soll().copy(unterrichtsprofil = "Mathe", erlaubteApps = listOf("org.lernapp"))
        assertEquals(listOf(Massnahme.AppsAussetzen(setOf("com.browser", "com.spiel"))), planen(profil, frei, false, installiert))
        val ausgesetzt = frei.copy(gesperrteApps = setOf("com.browser", "com.spiel"))
        assertEquals(emptyList<Massnahme>(), planen(profil, ausgesetzt, false, installiert))
        assertEquals(listOf(Massnahme.AppsAussetzen(emptySet())), planen(soll(), ausgesetzt, false, installiert))
    }

    @Test
    fun Fokus_App_als_Kiosk_Pruefungsmodus_hat_Vorrang_Privatgeraet_unberuehrt() {
        val fokus = soll().copy(fokusApp = "org.lernapp")
        assertEquals(listOf(Massnahme.Kiosk("org.lernapp", "Unterricht")), planen(fokus, frei, false))
        val beides = soll(pruefung = true).copy(fokusApp = "org.lernapp")
        assertEquals(Massnahme.Kiosk("de.schulperfekt.geraete"), planen(beides, frei, false).first())
        val privat = soll(modell = "Privatgeraet").copy(fokusApp = "org.lernapp", erlaubteApps = listOf("org.lernapp"))
        assertEquals(emptyList<Massnahme>(), planen(privat, frei.copy(installierenAus = false, usbDebuggingAus = false), false, setOf("com.spiel")))
    }

    @Test
    fun Herausforderung_wie_auf_dem_Server() {
        assertEquals("SchulPerfekt-Geraeteeinrichtung:abc123", herausforderung(" ABC123 "))
    }
}
