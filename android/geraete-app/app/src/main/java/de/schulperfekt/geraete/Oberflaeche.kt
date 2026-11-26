package de.schulperfekt.geraete

import android.app.Activity
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.Service
import android.app.admin.DevicePolicyManager
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.graphics.Color
import android.os.Build
import android.os.Bundle
import android.os.IBinder
import android.view.Gravity
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.TextView
import android.window.OnBackInvokedDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import java.lang.ref.WeakReference

/**
 * Hält den Abgleich am Laufen (Abruf alle [Richtlinie.abrufSekunden] Sekunden). Eine dauerhafte Verbindung (WebSocket) ist als
 * nächster Schritt vorgesehen; bis dahin genügt der Abruf – Befehle wirken spätestens nach einer Minute.
 */
class AbgleichDienst : Service() {
    private val bereich = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private var schleife: Job? = null

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        val kanal = NotificationChannel("abgleich", "Geräteverwaltung", NotificationManager.IMPORTANCE_MIN)
        getSystemService(NotificationManager::class.java).createNotificationChannel(kanal)
        val hinweis = Notification.Builder(this, "abgleich")
            .setSmallIcon(android.R.drawable.ic_lock_lock)
            .setContentTitle("Von der Schule verwaltet")
            .setContentText("SchulPerfekt prüft regelmäßig die Geräteregeln.")
            .build()
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            startForeground(1, hinweis, ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE)
        } else {
            startForeground(1, hinweis)
        }

        if (schleife?.isActive != true) {
            schleife = bereich.launch {
                while (isActive) {
                    // langer Abruf: der Server antwortet sofort, wenn ein Befehl vorliegt, sonst nach höchstens 25 Sekunden
                    val r = Abgleich.einmal(applicationContext, warten = 25)
                    if (r == null && !Speicher(applicationContext).eingerichtet) {
                        stopSelf()
                        break
                    }
                    delay(if (r == null) 15_000L else 500L)
                }
            }
        }
        return START_STICKY
    }

    override fun onDestroy() {
        bereich.cancel()
        super.onDestroy()
    }

    companion object {
        fun starten(context: Context) {
            context.startForegroundService(Intent(context, AbgleichDienst::class.java))
        }
    }
}

/** Startbildschirm: Status, Einrichtung von Hand (Emulator, ohne QR-Code) und Abgleich auf Knopfdruck. */
class HauptAktivitaet : Activity() {
    private val bereich = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private lateinit var status: TextView

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val speicher = Speicher(this)
        status = TextView(this).apply { textSize = 16f }
        val server = EditText(this).apply { hint = "Server"; setText(speicher.server ?: "http://10.0.2.2:5300/") }
        val code = EditText(this).apply { hint = "Einrichtungscode"; setText(speicher.ausstehenderCode ?: "") }
        val einrichten = Button(this).apply {
            text = "Einrichten"
            setOnClickListener {
                bereich.launch {
                    runCatching { Abgleich.einrichten(this@HauptAktivitaet, server.text.toString(), code.text.toString()) }
                        .onSuccess { AbgleichDienst.starten(this@HauptAktivitaet) }
                        .onFailure { speicher.letzterFehler = it.message }
                    anzeigen()
                }
            }
        }
        val abgleichen = Button(this).apply {
            text = "Jetzt abgleichen"
            setOnClickListener { bereich.launch { Abgleich.einmal(this@HauptAktivitaet); anzeigen() } }
        }
        setContentView(
            LinearLayout(this).apply {
                orientation = LinearLayout.VERTICAL
                setPadding(48, 96, 48, 48)
                addView(TextView(context).apply {
                text = "SchulPerfekt Geräte"
                textSize = 24f
                setTextColor(getColor(R.color.sc_tanne))
                setCompoundDrawablesRelativeWithIntrinsicBounds(R.drawable.logo_marke, 0, 0, 0)
                compoundDrawablePadding = 24
            })
                addView(status)
                addView(server)
                addView(code)
                addView(einrichten)
                addView(abgleichen)
            },
        )
        if (speicher.eingerichtet) AbgleichDienst.starten(this)
    }

    override fun onResume() {
        super.onResume()
        anzeigen()
    }

    private fun anzeigen() {
        val s = Speicher(this)
        val u = Umsetzer(this)
        status.text = buildString {
            appendLine(if (u.deviceOwner) "Device Owner: ja" else if (u.profileOwner) "Arbeitsprofil: ja" else "Nicht als Geräteverwaltung aktiv")
            appendLine(if (s.eingerichtet) "Eingerichtet als „${s.bezeichnung}“" else "Noch nicht eingerichtet")
            s.letzterAbgleich?.let { appendLine("Letzter Abgleich: $it") }
            s.letzterFehler?.let { appendLine("Hinweis: $it") }
        }
    }

    override fun onDestroy() {
        bereich.cancel()
        super.onDestroy()
    }
}

/** Sperrbildschirm bzw. Prüfungsmodus im Lock-Task-Modus (Home, Übersicht und Benachrichtigungen gesperrt). */
class SperrAktivitaet : Activity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        aktuell = WeakReference(this)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            onBackInvokedDispatcher.registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_DEFAULT) { /* Zurück ist gesperrt */ }
        }
        aufbauen()
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        aufbauen()
    }

    private fun aufbauen() {
        val s = Speicher(this)
        val inhalt = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER
            setBackgroundColor(getColor(if (s.gesperrt) R.color.sc_krit else R.color.sc_tanne))
            setPadding(64, 64, 64, 64)
            addView(TextView(context).apply {
                textSize = 26f
                setTextColor(Color.WHITE)
                gravity = Gravity.CENTER
                text = if (s.gesperrt) s.sperrtext ?: "Dieses Gerät ist gesperrt." else s.kioskTitel ?: "Prüfungsmodus"
            })
            val app = s.pruefungsApp
            if (!s.gesperrt && app != null && app != packageName) {
                addView(Button(context).apply {
                    text = "App öffnen"
                    setOnClickListener { appOeffnen(app) }
                })
            }
        }
        setContentView(inhalt)
        appGeoeffnet = false
    }

    private var appGeoeffnet = false

    private fun appOeffnen(app: String) {
        packageManager.getLaunchIntentForPackage(app)?.let { startActivity(it) }
    }

    override fun onResume() {
        super.onResume()
        val dpm = getSystemService(DevicePolicyManager::class.java)
        if (dpm.isLockTaskPermitted(packageName)) startLockTask()
        // erst im Lock-Task-Modus die Fokus- bzw. Prüfungs-App öffnen (sie ist dafür freigegeben); einmal je Aufbau
        val s = Speicher(this)
        if (!appGeoeffnet && !s.gesperrt) {
            s.pruefungsApp?.takeIf { it != packageName }?.let { appGeoeffnet = true; appOeffnen(it) }
        }
    }

    @Deprecated("Nur bis Android 12; ab Android 13 über OnBackInvokedCallback")
    @Suppress("OVERRIDE_DEPRECATION")
    override fun onBackPressed() {
        // Zurück ist gesperrt
    }

    fun freigeben() {
        runCatching { stopLockTask() }
        finish()
    }

    override fun onDestroy() {
        if (aktuell?.get() === this) aktuell = null
        super.onDestroy()
    }

    companion object {
        private var aktuell: WeakReference<SperrAktivitaet>? = null

        fun zeigen(context: Context) {
            context.startActivity(Intent(context, SperrAktivitaet::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_SINGLE_TOP))
        }

        fun beenden() {
            aktuell?.get()?.freigeben()
        }
    }
}
