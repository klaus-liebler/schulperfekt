package de.schulperfekt.geraete

import android.content.Context
import android.content.SharedPreferences
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/**
 * Einstellungen der Geräte-App. Das Geräte-Token liegt nur verschlüsselt vor (AES-GCM mit einem Schlüssel im Android-Keystore,
 * der das Gerät nicht verlässt). Keine personenbezogenen Daten.
 */
class Speicher(context: Context) {
    private val prefs = context.applicationContext.getSharedPreferences("schulperfekt", Context.MODE_PRIVATE)

    var server: String?
        get() = prefs.getString("server", null)
        set(wert) = schreiben { putString("server", wert) }

    /** Einrichtungscode aus dem QR-Code, bis die Einrichtung gelungen ist. */
    var ausstehenderCode: String?
        get() = prefs.getString("code", null)
        set(wert) = schreiben { putString("code", wert) }

    var bezeichnung: String?
        get() = prefs.getString("bezeichnung", null)
        set(wert) = schreiben { putString("bezeichnung", wert) }

    var letzterAbgleich: String?
        get() = prefs.getString("abgleich", null)
        set(wert) = schreiben { putString("abgleich", wert) }

    var letzterFehler: String?
        get() = prefs.getString("fehler", null)
        set(wert) = schreiben { putString("fehler", wert) }

    // Umgesetzter Zustand (für Ist-Stand und nach Neustart)
    var gesperrt: Boolean
        get() = prefs.getBoolean("gesperrt", false)
        set(wert) = schreiben { putBoolean("gesperrt", wert) }

    var kiosk: Boolean
        get() = prefs.getBoolean("kiosk", false)
        set(wert) = schreiben { putBoolean("kiosk", wert) }

    var sperrtext: String?
        get() = prefs.getString("sperrtext", null)
        set(wert) = schreiben { putString("sperrtext", wert) }

    var pruefungsApp: String?
        get() = prefs.getString("pruefungsApp", null)
        set(wert) = schreiben { putString("pruefungsApp", wert) }

    /** Überschrift im Lock-Task-Modus: „Prüfungsmodus“ oder der Name des Unterrichtsprofils. */
    var kioskTitel: String?
        get() = prefs.getString("kioskTitel", null)
        set(wert) = schreiben { putString("kioskTitel", wert) }

    var gesperrteApps: Set<String>
        get() = prefs.getStringSet("gesperrteApps", emptySet()).orEmpty().toSet()
        set(wert) = schreiben { putStringSet("gesperrteApps", wert) }

    var token: String?
        get() = prefs.getString("token", null)?.let { entschluesseln(it) }
        set(wert) = schreiben { putString("token", wert?.let { verschluesseln(it) }) }

    val eingerichtet: Boolean get() = prefs.contains("token")

    fun allesLoeschen() = schreiben { clear() }

    /** Synchron schreiben: der Zustand (Token, Sperre) muss auch ein sofortiges Prozessende oder einen Neustart überstehen. */
    private fun schreiben(aenderung: SharedPreferences.Editor.() -> Unit) {
        prefs.edit().apply(aenderung).commit()
    }

    private fun schluessel(): SecretKey {
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        (ks.getKey(TOKEN_ALIAS, null) as? SecretKey)?.let { return it }
        val gen = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
        gen.init(
            KeyGenParameterSpec.Builder(TOKEN_ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .build(),
        )
        return gen.generateKey()
    }

    private fun verschluesseln(klartext: String): String {
        val c = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.ENCRYPT_MODE, schluessel()) }
        val daten = c.iv + c.doFinal(klartext.toByteArray())
        return Base64.encodeToString(daten, Base64.NO_WRAP)
    }

    private fun entschluesseln(text: String): String? = runCatching {
        val daten = Base64.decode(text, Base64.NO_WRAP)
        val c = Cipher.getInstance("AES/GCM/NoPadding").apply { init(Cipher.DECRYPT_MODE, schluessel(), GCMParameterSpec(128, daten, 0, 12)) }
        String(c.doFinal(daten, 12, daten.size - 12))
    }.getOrNull()

    private companion object {
        const val TOKEN_ALIAS = "schulperfekt-token"
    }
}
