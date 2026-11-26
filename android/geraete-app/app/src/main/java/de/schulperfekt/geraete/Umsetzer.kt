package de.schulperfekt.geraete

import android.app.admin.DevicePolicyManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.UserManager
import android.util.Log
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.time.LocalDateTime
import java.time.format.DateTimeFormatter

/** Setzt Maßnahmen mit dem DevicePolicyManager um (Device Owner bzw. Arbeitsprofil-Verwalter). */
class Umsetzer(private val context: Context) {
    private val dpm = context.getSystemService(DevicePolicyManager::class.java)
    private val admin = Verwaltungsempfaenger.komponente(context)
    private val speicher = Speicher(context)

    val deviceOwner: Boolean get() = dpm.isDeviceOwnerApp(context.packageName)
    val profileOwner: Boolean get() = dpm.isProfileOwnerApp(context.packageName)

    fun ist(): Istzustand {
        val einschraenkungen = context.getSystemService(UserManager::class.java).userRestrictions
        return Istzustand(
            gesperrt = speicher.gesperrt,
            kiosk = speicher.kiosk,
            pruefungsApp = speicher.pruefungsApp,
            kameraAus = (deviceOwner || profileOwner) && dpm.getCameraDisabled(admin),
            installierenAus = einschraenkungen.getBoolean(UserManager.DISALLOW_INSTALL_APPS),
            usbDebuggingAus = einschraenkungen.getBoolean(UserManager.DISALLOW_DEBUGGING_FEATURES),
            gesperrteApps = speicher.gesperrteApps,
        )
    }

    /** Startbare Apps (Launcher-Einträge) ohne die Geräte-App selbst – Grundlage für das Unterrichtsprofil. */
    fun installiert(): Set<String> =
        context.packageManager.queryIntentActivities(Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER), 0)
            .map { it.activityInfo.packageName }.filter { it != context.packageName }.toSet()

    fun ausfuehren(m: Massnahme) {
        when (m) {
            is Massnahme.Sperrbildschirm -> {
                dpm.setLockTaskPackages(admin, arrayOf(context.packageName))
                speicher.gesperrt = true
                speicher.kiosk = false
                speicher.sperrtext = m.text
                SperrAktivitaet.zeigen(context)
            }

            is Massnahme.Kiosk -> {
                dpm.setLockTaskPackages(admin, listOfNotNull(context.packageName, m.pruefungsApp).distinct().toTypedArray())
                speicher.gesperrt = false
                speicher.kiosk = true
                speicher.pruefungsApp = m.pruefungsApp
                speicher.kioskTitel = m.titel
                SperrAktivitaet.zeigen(context)
            }

            Massnahme.LockTaskEnde -> {
                speicher.gesperrt = false
                speicher.kiosk = false
                speicher.sperrtext = null
                speicher.pruefungsApp = null
                speicher.kioskTitel = null
                SperrAktivitaet.beenden()
                dpm.setLockTaskPackages(admin, emptyArray())
            }

            is Massnahme.Kamera -> dpm.setCameraDisabled(admin, m.aus)

            is Massnahme.Einschraenkung ->
                if (m.an) dpm.addUserRestriction(admin, m.schluessel) else dpm.clearUserRestriction(admin, m.schluessel)

            is Massnahme.AppsAussetzen -> {
                val frei = speicher.gesperrteApps - m.pakete
                if (frei.isNotEmpty()) dpm.setPackagesSuspended(admin, frei.toTypedArray(), false)
                // Apps, die sich nicht aussetzen lassen (z. B. Systemapps), meldet Android zurück; sie bleiben nutzbar
                val nicht = if (m.pakete.isNotEmpty()) dpm.setPackagesSuspended(admin, m.pakete.toTypedArray(), true).toSet() else emptySet()
                speicher.gesperrteApps = m.pakete - nicht
            }

            is Massnahme.BildschirmSenden -> AufnahmeAktivitaet.anfragen(context, m.uebertragung)

            is Massnahme.BildschirmZeigen -> {
                dpm.setLockTaskPackages(admin, arrayOf(context.packageName))
                BildschirmAnzeige.zeigen(context, m.uebertragung)
            }

            is Massnahme.BildschirmEnde -> {
                UebertragungsDienst.beenden(context, m.uebertragung)
                BildschirmAnzeige.beenden(m.uebertragung)
            }

            is Massnahme.AdresseOeffnen -> {
                // Browser öffnen; im Fokusmodus eines Unterrichtsprofils muss der Browser freigegeben sein ⚑ prüfen
                val absicht = android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse(m.adresse))
                    .addFlags(android.content.Intent.FLAG_ACTIVITY_NEW_TASK)
                try { context.startActivity(absicht) } catch (e: android.content.ActivityNotFoundException) { Log.w("SchulPerfektGeraete", "Kein Browser für ${m.adresse}") }
            }

            is Massnahme.Zuruecksetzen -> {
                speicher.allesLoeschen()
                when {
                    // Privatgerät bzw. Arbeitsprofil: wipeData im Profil entfernt nur den Schulbereich
                    m.nurArbeitsprofil || !deviceOwner -> dpm.wipeData(0)
                    Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE -> dpm.wipeDevice(0)
                    else -> dpm.wipeData(0)
                }
            }
        }
    }
}

/** Ein Abgleich: Richtlinie holen, Schritte planen und umsetzen, Ist-Stand melden. */
object Abgleich {
    private const val TAG = "SchulPerfektGeraete"

    suspend fun einrichten(context: Context, server: String, code: String): Einrichtung = withContext(Dispatchers.IO) {
        val e = Verbindung(server).einrichten(code)
        Speicher(context).apply {
            this.server = server
            token = e.token
            bezeichnung = e.bezeichnung
            ausstehenderCode = null
            letzterFehler = null
        }
        Log.i(TAG, "Gerät eingerichtet")
        e
    }

    /**
     * Liefert die Richtlinie nach dem Bericht, oder null, wenn das Gerät nicht eingerichtet ist bzw. zurückgesetzt wird.
     * Mit [warten] (Sekunden) hält der Server den Abruf offen, bis ein Befehl vorliegt (langer Abruf).
     */
    suspend fun einmal(context: Context, warten: Int = 0): Richtlinie? {
        val speicher = Speicher(context)
        val server = speicher.server ?: return null
        val token = speicher.token ?: return null
        val verbindung = Verbindung(server)
        val umsetzer = Umsetzer(context)
        return try {
            val soll = withContext(Dispatchers.IO) { verbindung.richtlinie(token, warten) }
            val schritte = planen(soll, umsetzer.ist(), BuildConfig.DEBUG, umsetzer.installiert())
            val reset = schritte.filterIsInstance<Massnahme.Zuruecksetzen>().firstOrNull()
            if (reset != null) {
                // erst quittieren, dann löschen – danach kann das Gerät nichts mehr melden
                withContext(Dispatchers.IO) { verbindung.bericht(token, bericht(soll, umsetzer, listOf(reset.befehlId))) }
                withContext(Dispatchers.Main) { umsetzer.ausfuehren(reset) }
                return null
            }

            withContext(Dispatchers.Main) {
                schritte.forEach { s -> runCatching { umsetzer.ausfuehren(s) }.onFailure { Log.w(TAG, "Maßnahme fehlgeschlagen: ${s::class.simpleName}", it) } }
            }
            val neu = withContext(Dispatchers.IO) { verbindung.bericht(token, bericht(soll, umsetzer, quittierbar(soll))) }
            speicher.letzterAbgleich = LocalDateTime.now().format(DateTimeFormatter.ofPattern("dd.MM. HH:mm:ss"))
            speicher.letzterFehler = null
            neu
        } catch (a: Ablehnung) {
            speicher.letzterFehler = a.fehler.text
            if (a.status == 401) Log.w(TAG, "Token ungültig – Gerät muss neu eingerichtet werden")
            null
        } catch (e: java.io.IOException) {
            speicher.letzterFehler = "Server nicht erreichbar"
            Log.i(TAG, "Server nicht erreichbar: ${e.javaClass.simpleName}")
            null
        }
    }

    private fun bericht(soll: Richtlinie, u: Umsetzer, quittiert: List<String>): Bericht {
        val ist = u.ist()
        return Bericht(
            richtlinienPruefwert = soll.pruefwert,
            deviceOwner = u.deviceOwner,
            gesperrt = ist.gesperrt,
            kiosk = ist.kiosk,
            androidVersion = Build.VERSION.RELEASE,
            appVersion = BuildConfig.VERSION_NAME,
            ausgefuehrteBefehle = quittiert,
        )
    }
}
