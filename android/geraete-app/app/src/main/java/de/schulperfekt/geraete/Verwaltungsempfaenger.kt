package de.schulperfekt.geraete

import android.app.Activity
import android.app.admin.DeviceAdminReceiver
import android.app.admin.DevicePolicyManager
import android.content.BroadcastReceiver
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.os.Bundle
import android.os.PersistableBundle
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch

/** Device Policy Controller. Nach der QR-Einrichtung stehen Server und Einrichtungscode im „Admin Extras Bundle“. */
class Verwaltungsempfaenger : DeviceAdminReceiver() {
    override fun onProfileProvisioningComplete(context: Context, intent: Intent) {
        @Suppress("DEPRECATION")
        val extras = intent.getParcelableExtra<PersistableBundle>(DevicePolicyManager.EXTRA_PROVISIONING_ADMIN_EXTRAS_BUNDLE)
        uebernehmen(context, extras)
        val dpm = context.getSystemService(DevicePolicyManager::class.java)
        if (dpm.isProfileOwnerApp(context.packageName)) {
            dpm.setProfileEnabled(komponente(context)) // Arbeitsprofil (Privatgerät) aktivieren
        }
        AbgleichDienst.starten(context)
    }

    companion object {
        fun komponente(context: Context) = ComponentName(context, Verwaltungsempfaenger::class.java)

        private val bereich = CoroutineScope(SupervisorJob() + Dispatchers.Default)

        /** Server und Code aus der QR-Einrichtung merken und die Einrichtung im Hintergrund versuchen. */
        fun uebernehmen(context: Context, extras: PersistableBundle?) {
            val server = extras?.getString("server") ?: return
            val code = extras.getString("code") ?: return
            val speicher = Speicher(context)
            speicher.server = server
            speicher.ausstehenderCode = code
            bereich.launch {
                runCatching { Abgleich.einrichten(context.applicationContext, server, code) }
                    .onFailure { speicher.letzterFehler = it.message }
                AbgleichDienst.starten(context.applicationContext)
            }
        }
    }
}

/** Nach dem Neustart den Abgleich wieder aufnehmen (Sperre und Prüfungsmodus bleiben bestehen). */
class Startempfaenger : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        if (intent.action == Intent.ACTION_BOOT_COMPLETED && Speicher(context).eingerichtet) {
            AbgleichDienst.starten(context)
        }
    }
}

/** QR-Einrichtung ab Android 10: vollständig verwaltet (Schul-/Leihgerät) bevorzugt, sonst Arbeitsprofil. */
class BereitstellungsmodusAktivitaet : Activity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val erlaubt = intent.getIntegerArrayListExtra(DevicePolicyManager.EXTRA_PROVISIONING_ALLOWED_PROVISIONING_MODES).orEmpty()
        val modus = if (erlaubt.isEmpty() || DevicePolicyManager.PROVISIONING_MODE_FULLY_MANAGED_DEVICE in erlaubt) {
            DevicePolicyManager.PROVISIONING_MODE_FULLY_MANAGED_DEVICE
        } else {
            DevicePolicyManager.PROVISIONING_MODE_MANAGED_PROFILE
        }
        setResult(RESULT_OK, Intent().putExtra(DevicePolicyManager.EXTRA_PROVISIONING_MODE, modus))
        finish()
    }
}

/** Letzter Schritt der Einrichtung: Extras übernehmen, Einrichtung beim Server starten. */
class RichtlinienAktivitaet : Activity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        @Suppress("DEPRECATION")
        val extras = intent.getParcelableExtra<PersistableBundle>(DevicePolicyManager.EXTRA_PROVISIONING_ADMIN_EXTRAS_BUNDLE)
        Verwaltungsempfaenger.uebernehmen(this, extras)
        setResult(RESULT_OK)
        finish()
    }
}
