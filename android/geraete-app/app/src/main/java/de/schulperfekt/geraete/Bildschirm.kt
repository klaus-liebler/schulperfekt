package de.schulperfekt.geraete

import android.app.Activity
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.app.admin.DevicePolicyManager
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Color
import android.graphics.PixelFormat
import android.hardware.display.DisplayManager
import android.hardware.display.VirtualDisplay
import android.media.ImageReader
import android.media.projection.MediaProjection
import android.media.projection.MediaProjectionManager
import android.os.Build
import android.os.Bundle
import android.os.IBinder
import android.util.Log
import android.view.Gravity
import android.widget.FrameLayout
import android.widget.ImageView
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
import kotlinx.coroutines.withContext
import java.io.ByteArrayOutputStream
import java.lang.ref.WeakReference

private const val TAG = "SchulPerfektBildschirm"
private const val TAKT_MS = 700L

/**
 * Fragt die Aufnahme des Bildschirms an (FA-1526 b). Android verlangt die Zustimmung auf dem Gerät für jede Sitzung (FA-1527) –
 * das Kind sieht also immer, dass sein Bildschirm geteilt wird.
 */
class AufnahmeAktivitaet : Activity() {
    private var uebertragung: String? = null

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        uebertragung = intent.getStringExtra(EXTRA_ID)
        val mpm = getSystemService(MediaProjectionManager::class.java)
        @Suppress("DEPRECATION")
        startActivityForResult(mpm.createScreenCaptureIntent(), 1)
    }

    @Deprecated("startActivityForResult genügt hier; keine AndroidX-Abhängigkeit")
    @Suppress("OVERRIDE_DEPRECATION")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        @Suppress("DEPRECATION")
        super.onActivityResult(requestCode, resultCode, data)
        val id = uebertragung
        if (resultCode == RESULT_OK && data != null && id != null) {
            startForegroundService(
                Intent(this, UebertragungsDienst::class.java)
                    .putExtra(EXTRA_ID, id).putExtra(UebertragungsDienst.EXTRA_CODE, resultCode).putExtra(UebertragungsDienst.EXTRA_DATEN, data),
            )
        } else {
            Log.i(TAG, "Bildschirmübertragung am Gerät abgelehnt")
        }
        finish()
    }

    companion object {
        const val EXTRA_ID = "uebertragung"

        fun anfragen(context: Context, uebertragung: String) {
            if (UebertragungsDienst.laufend == uebertragung) return
            context.startActivity(
                Intent(context, AufnahmeAktivitaet::class.java).putExtra(EXTRA_ID, uebertragung).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
            )
        }
    }
}

/** Sendet den Bildschirm etwa 1,5-mal pro Sekunde als JPEG an den Server; dauerhafter Hinweis „Bildschirm wird geteilt“ (FA-1528). */
class UebertragungsDienst : Service() {
    private val bereich = CoroutineScope(SupervisorJob() + Dispatchers.Default)
    private var projektion: MediaProjection? = null
    private var anzeige: VirtualDisplay? = null
    private var leser: ImageReader? = null
    private var schleife: Job? = null

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        val id = intent?.getStringExtra(AufnahmeAktivitaet.EXTRA_ID)
        if (id == null) {
            stopSelf()
            return START_NOT_STICKY
        }

        // erst Vordergrunddienst mit Hinweis, dann die Projektion (Reihenfolge verlangt Android 14)
        val kanal = NotificationChannel("bildschirm", "Bildschirmübertragung", NotificationManager.IMPORTANCE_HIGH)
        getSystemService(NotificationManager::class.java).createNotificationChannel(kanal)
        val stopp = PendingIntent.getService(this, 0, Intent(this, UebertragungsDienst::class.java).setAction(AKTION_STOPP), PendingIntent.FLAG_IMMUTABLE)
        val hinweis = Notification.Builder(this, "bildschirm")
            .setSmallIcon(android.R.drawable.ic_menu_view)
            .setContentTitle("Bildschirm wird geteilt")
            .setContentText("Deine Lehrkraft sieht gerade deinen Bildschirm.")
            .setOngoing(true)
            .addAction(Notification.Action.Builder(null, "Beenden", stopp).build())
            .build()
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
            startForeground(2, hinweis, ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION)
        } else {
            startForeground(2, hinweis)
        }

        if (intent.action == AKTION_STOPP) {
            stopSelf()
            return START_NOT_STICKY
        }

        @Suppress("DEPRECATION")
        val daten = intent.getParcelableExtra<Intent>(EXTRA_DATEN)
        val code = intent.getIntExtra(EXTRA_CODE, 0)
        if (daten == null) {
            stopSelf()
            return START_NOT_STICKY
        }

        starten(id, code, daten)
        return START_NOT_STICKY
    }

    private fun starten(id: String, code: Int, daten: Intent) {
        aufraeumen()
        val mpm = getSystemService(MediaProjectionManager::class.java)
        val p = mpm.getMediaProjection(code, daten) ?: return stopSelf()
        p.registerCallback(object : MediaProjection.Callback() {
            override fun onStop() {
                stopSelf()
            }
        }, null)
        val metrik = resources.displayMetrics
        val faktor = 1024f / maxOf(metrik.widthPixels, metrik.heightPixels)
        val breite = (metrik.widthPixels * minOf(1f, faktor)).toInt() / 2 * 2
        val hoehe = (metrik.heightPixels * minOf(1f, faktor)).toInt() / 2 * 2
        val r = ImageReader.newInstance(breite, hoehe, PixelFormat.RGBA_8888, 2)
        anzeige = p.createVirtualDisplay("schulperfekt-bildschirm", breite, hoehe, metrik.densityDpi, DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR, r.surface, null, null)
        projektion = p
        leser = r
        laufend = id
        aktuell = WeakReference(this)

        val speicher = Speicher(this)
        val server = speicher.server
        val token = speicher.token
        if (server == null || token == null) return stopSelf()
        val verbindung = Verbindung(server)
        schleife = bereich.launch {
            while (isActive) {
                val jpeg = r.acquireLatestImage()?.use { bild ->
                    val ebene = bild.planes[0]
                    val zeilenbreite = ebene.rowStride / ebene.pixelStride
                    val roh = Bitmap.createBitmap(zeilenbreite, bild.height, Bitmap.Config.ARGB_8888)
                    roh.copyPixelsFromBuffer(ebene.buffer)
                    val zugeschnitten = Bitmap.createBitmap(roh, 0, 0, bild.width, bild.height)
                    ByteArrayOutputStream().also { zugeschnitten.compress(Bitmap.CompressFormat.JPEG, 60, it) }.toByteArray()
                }
                if (jpeg != null) {
                    val weiter = runCatching { verbindung.bildSenden(token, id, jpeg) }.getOrDefault(true)
                    if (!weiter) {
                        withContext(Dispatchers.Main) { stopSelf() }
                        break
                    }
                }
                delay(TAKT_MS)
            }
        }
    }

    private fun aufraeumen() {
        schleife?.cancel()
        anzeige?.release()
        leser?.close()
        projektion?.stop()
        schleife = null
        anzeige = null
        leser = null
        projektion = null
        laufend = null
    }

    override fun onDestroy() {
        aufraeumen()
        bereich.cancel()
        super.onDestroy()
    }

    companion object {
        const val EXTRA_CODE = "code"
        const val EXTRA_DATEN = "daten"
        private const val AKTION_STOPP = "de.schulperfekt.geraete.BILDSCHIRM_STOPP"

        @Volatile
        var laufend: String? = null
            private set

        private var aktuell: WeakReference<UebertragungsDienst>? = null

        fun beenden(context: Context, uebertragung: String) {
            if (laufend == uebertragung) context.stopService(Intent(context, UebertragungsDienst::class.java))
        }
    }
}

/** Zeigt den Bildschirm der Lehrkraft (oder einen weitergegebenen Schülerbildschirm) im Vollbild; andere Apps sind gesperrt (FA-1526 a). */
class BildschirmAnzeige : Activity() {
    private val bereich = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private lateinit var bildansicht: ImageView
    private var uebertragung: String? = null

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        aktuell = WeakReference(this)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            onBackInvokedDispatcher.registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_DEFAULT) { /* Zurück ist gesperrt */ }
        }
        bildansicht = ImageView(this).apply { scaleType = ImageView.ScaleType.FIT_CENTER; setBackgroundColor(Color.BLACK) }
        val band = TextView(this).apply {
            text = "Die Lehrkraft zeigt ihren Bildschirm"
            setTextColor(Color.WHITE)
            setBackgroundColor(getColor(R.color.sc_tanne))
            gravity = Gravity.CENTER
            setPadding(16, 12, 16, 12)
        }
        setContentView(FrameLayout(this).apply {
            addView(bildansicht, FrameLayout.LayoutParams(FrameLayout.LayoutParams.MATCH_PARENT, FrameLayout.LayoutParams.MATCH_PARENT))
            addView(band, FrameLayout.LayoutParams(FrameLayout.LayoutParams.MATCH_PARENT, FrameLayout.LayoutParams.WRAP_CONTENT, Gravity.TOP))
        })
        starten(intent)
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        starten(intent)
    }

    private fun starten(intent: Intent) {
        val id = intent.getStringExtra(AufnahmeAktivitaet.EXTRA_ID) ?: return
        if (id == uebertragung) return
        uebertragung = id
        laufend = id
        val speicher = Speicher(this)
        val server = speicher.server ?: return finish()
        val token = speicher.token ?: return finish()
        val verbindung = Verbindung(server)
        bereich.launch {
            while (isActive && uebertragung == id) {
                try {
                    val jpeg = withContext(Dispatchers.IO) { verbindung.bildHolen(token, id) }
                    if (jpeg != null) BitmapFactory.decodeByteArray(jpeg, 0, jpeg.size)?.let { bildansicht.setImageBitmap(it) }
                } catch (_: Ablehnung) {
                    freigeben()
                    break
                } catch (e: java.io.IOException) {
                    Log.i(TAG, "Bild nicht abrufbar: ${e.javaClass.simpleName}")
                }
                delay(TAKT_MS)
            }
        }
    }

    override fun onResume() {
        super.onResume()
        if (getSystemService(DevicePolicyManager::class.java).isLockTaskPermitted(packageName)) startLockTask()
    }

    @Deprecated("Nur bis Android 12; ab Android 13 über OnBackInvokedCallback")
    @Suppress("OVERRIDE_DEPRECATION")
    override fun onBackPressed() {
        // Zurück ist gesperrt
    }

    fun freigeben() {
        uebertragung = null
        laufend = null
        runCatching { stopLockTask() }
        finish()
    }

    override fun onDestroy() {
        bereich.cancel()
        if (aktuell?.get() === this) aktuell = null
        super.onDestroy()
    }

    companion object {
        @Volatile
        var laufend: String? = null
            private set

        private var aktuell: WeakReference<BildschirmAnzeige>? = null

        fun zeigen(context: Context, uebertragung: String) {
            context.startActivity(
                Intent(context, BildschirmAnzeige::class.java).putExtra(AufnahmeAktivitaet.EXTRA_ID, uebertragung)
                    .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_SINGLE_TOP),
            )
        }

        fun beenden(uebertragung: String) {
            aktuell?.get()?.takeIf { it.uebertragung == uebertragung }?.freigeben()
        }
    }
}
