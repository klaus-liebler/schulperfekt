package de.schulperfekt.geraete

import android.app.ActivityManager
import android.app.admin.DevicePolicyManager
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import kotlinx.coroutines.delay
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test
import org.junit.runner.RunWith

/**
 * Ende-zu-Ende gegen den SchulPerfekt-Server (FA-1525). Voraussetzungen schafft werkzeuge/emulator-test.ps1:
 * App ist Device Owner (adb shell dpm set-device-owner), Argumente „server“ und „code“ (frischer Einrichtungscode)
 * und für den zweiten Schritt „erwartung“ (gesperrt | frei).
 */
@RunWith(AndroidJUnit4::class)
class GeraeteAppTest {
    private val kontext = InstrumentationRegistry.getInstrumentation().targetContext
    private val argumente = InstrumentationRegistry.getArguments()

    @Test
    fun ist_Device_Owner() {
        assertTrue(kontext.getSystemService(DevicePolicyManager::class.java).isDeviceOwnerApp(kontext.packageName))
    }

    @Test
    fun einrichten_und_abgleichen() = runBlocking {
        val server = argumente.getString("server")
        val code = argumente.getString("code")
        assumeTrue("Argument code fehlt", server != null && code != null)
        val e = Abgleich.einrichten(kontext, server!!, code!!)
        assertTrue(e.token.contains('.'))
        val r = Abgleich.einmal(kontext)
        assertNotNull(Speicher(kontext).letzterFehler, r)
        assertEquals(e.geraetId, r!!.geraetId)
        assertFalse(r.gesperrt)
    }

    @Test
    fun abgleich_setzt_erwarteten_Zustand_um() = runBlocking {
        val erwartung = argumente.getString("erwartung")
        assumeTrue("Argument erwartung fehlt", erwartung != null)
        val r = Abgleich.einmal(kontext)
        assertNotNull("Abgleich fehlgeschlagen: ${Speicher(kontext).letzterFehler}", r)
        assertEquals(erwartung == "gesperrt", Speicher(kontext).gesperrt)
        assertEquals(erwartung == "gesperrt", r!!.gesperrt)

        // Lock-Task-Modus (Home, Übersicht, Benachrichtigungen gesperrt) muss dem Soll folgen
        val am = kontext.getSystemService(ActivityManager::class.java)
        val soll = if (erwartung == "gesperrt") ActivityManager.LOCK_TASK_MODE_LOCKED else ActivityManager.LOCK_TASK_MODE_NONE
        repeat(20) { if (am.lockTaskModeState != soll) delay(250) }
        assertEquals(soll, am.lockTaskModeState)
    }
}
