package de.schulperfekt.geraete

import android.os.Build
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import java.net.HttpURLConnection
import java.net.Socket
import java.net.URL
import java.security.KeyPairGenerator
import java.security.KeyStore
import java.security.Principal
import java.security.PrivateKey
import java.security.Signature
import java.security.cert.CertificateFactory
import java.security.cert.X509Certificate
import java.security.spec.ECGenParameterSpec
import javax.net.ssl.HttpsURLConnection
import javax.net.ssl.SSLContext
import javax.net.ssl.X509KeyManager

/** Fehler vom Server mit fachlichem Grund (gesperrte Aktion wird erklärt). */
class Ablehnung(val status: Int, val fehler: Serverfehler) : Exception(fehler.text)

/**
 * Geräteschlüssel im Android-Keystore (EC P-256, nicht exportierbar). Der Server stellt dazu ein Gerätezertifikat der Schul-CA aus.
 * Der Besitznachweis ist eine Signatur über die Herausforderung (DER-Format, wie GeraeteDienst erwartet).
 */
object Geraeteschluessel {
    private const val ALIAS = "schulperfekt-geraet"

    fun erzeugen(): ByteArray {
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        if (ks.containsAlias(ALIAS)) ks.deleteEntry(ALIAS)
        val gen = KeyPairGenerator.getInstance(KeyProperties.KEY_ALGORITHM_EC, "AndroidKeyStore")
        gen.initialize(
            KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_SIGN)
                .setAlgorithmParameterSpec(ECGenParameterSpec("secp256r1"))
                .setDigests(KeyProperties.DIGEST_SHA256)
                .build(),
        )
        return gen.generateKeyPair().public.encoded // X.509 SubjectPublicKeyInfo
    }

    /**
     * Gerätezertifikat der Schul-CA an den Schlüssel hängen (Kette Gerät → CA). Danach weist sich das Gerät bei jeder TLS-Verbindung damit aus
     * (mTLS, Fahrplan I6); der private Schlüssel verlässt den Keystore dabei nie.
     */
    fun zertifikatAblegen(zertifikatDer: ByteArray, caDer: ByteArray) {
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        val cf = CertificateFactory.getInstance("X.509")
        val kette = arrayOf(zertifikatDer, caDer).map { cf.generateCertificate(it.inputStream()) as X509Certificate }.toTypedArray()
        ks.setKeyEntry(ALIAS, ks.getKey(ALIAS, null), null, kette)
    }

    /** TLS-Kontext mit dem Gerätezertifikat als Client-Zertifikat; null, solange keins abgelegt ist (dann ohne mTLS wie bisher). */
    fun tlsKontext(): SSLContext? {
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        val kette = ks.getCertificateChain(ALIAS)?.map { it as X509Certificate }?.toTypedArray() ?: return null
        if (kette.size < 2) return null // nur das selbst erzeugte Zertifikat des Keystores, noch nicht von der Schul-CA
        val schluessel = ks.getKey(ALIAS, null) as PrivateKey
        val verwalter = object : X509KeyManager {
            override fun chooseClientAlias(keyType: Array<out String>?, issuers: Array<out Principal>?, socket: Socket?) = ALIAS
            override fun getCertificateChain(alias: String?) = kette
            override fun getPrivateKey(alias: String?) = schluessel
            override fun getClientAliases(keyType: String?, issuers: Array<out Principal>?) = arrayOf(ALIAS)
            override fun chooseServerAlias(keyType: String?, issuers: Array<out Principal>?, socket: Socket?) = null
            override fun getServerAliases(keyType: String?, issuers: Array<out Principal>?) = null
        }
        return SSLContext.getInstance("TLS").apply { init(arrayOf(verwalter), null, null) }
    }

    fun signieren(text: String): ByteArray {
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        val schluessel = ks.getKey(ALIAS, null) as PrivateKey
        return Signature.getInstance("SHA256withECDSA").run {
            initSign(schluessel)
            update(text.toByteArray())
            sign()
        }
    }
}

/** Eigene Verbindung zum SchulPerfekt-Server – kein Google-Dienst nötig (architektur.md). */
class Verbindung(private val server: String) {
    private fun adresse(pfad: String) = URL(server.trimEnd('/') + pfad)

    private val tls: SSLContext? by lazy { runCatching { Geraeteschluessel.tlsKontext() }.getOrNull() }

    /** Verbindung öffnen; bei https mit Gerätezertifikat (mTLS), sobald eines vorliegt. */
    private fun oeffnen(pfad: String): HttpURLConnection {
        val v = adresse(pfad).openConnection() as HttpURLConnection
        if (v is HttpsURLConnection) tls?.let { v.sslSocketFactory = it.socketFactory }
        return v
    }

    fun einrichten(code: String): Einrichtung {
        val spki = Geraeteschluessel.erzeugen()
        val nachweis = Geraeteschluessel.signieren(herausforderung(code))
        val anfrage = Einrichtungsanfrage(
            code = code.trim().lowercase(),
            oeffentlicherSchluessel = Base64.encodeToString(spki, Base64.NO_WRAP),
            besitznachweis = Base64.encodeToString(nachweis, Base64.NO_WRAP),
            seriennummer = Build.MODEL,
            androidVersion = Build.VERSION.RELEASE,
            appVersion = BuildConfig.VERSION_NAME,
        )
        val e: Einrichtung = JsonFormat.decodeFromString(senden("POST", "/geraet/einrichten", null, JsonFormat.encodeToString(Einrichtungsanfrage.serializer(), anfrage)))
        // ohne abgelegtes Zertifikat geht es mit Token allein weiter, solange der Server mTLS nicht verlangt (Geraete:ZertifikatPflicht)
        runCatching { Geraeteschluessel.zertifikatAblegen(Base64.decode(e.zertifikat, Base64.DEFAULT), Base64.decode(e.caZertifikat, Base64.DEFAULT)) }
            .onFailure { android.util.Log.w("SchulPerfekt", "Gerätezertifikat nicht abgelegt: ${it.javaClass.simpleName}") }
        return e
    }

    fun richtlinie(token: String, warten: Int = 0): Richtlinie =
        JsonFormat.decodeFromString(senden("GET", "/geraet/richtlinie" + (if (warten > 0) "?warten=$warten" else ""), token, null, lesezeit = (warten + 15) * 1000))

    /** Bild der eigenen Übertragung an die Lehrkraft senden; false, wenn die Übertragung beendet ist (410). */
    fun bildSenden(token: String, uebertragung: String, jpeg: ByteArray): Boolean =
        roh("POST", "/geraet/bildschirm/$uebertragung/bild", token, jpeg).first !in setOf(401, 410)

    /** Aktuelles Bild einer Übertragung an die Klasse; null = noch kein Bild, Ablehnung mit 410 = beendet. */
    fun bildHolen(token: String, uebertragung: String): ByteArray? {
        val (status, daten) = roh("GET", "/geraet/bildschirm/$uebertragung/bild", token, null)
        if (status == 410 || status == 401) throw Ablehnung(status, Serverfehler("UEBERTRAGUNG_BEENDET", "Die Bildschirmübertragung ist beendet."))
        return if (status == 200 && daten.isNotEmpty()) daten else null
    }

    private fun roh(methode: String, pfad: String, token: String, inhalt: ByteArray?): Pair<Int, ByteArray> {
        val v = oeffnen(pfad)
        try {
            v.requestMethod = methode
            v.connectTimeout = 10_000
            v.readTimeout = 15_000
            v.setRequestProperty("Authorization", "Geraet $token")
            if (inhalt != null) {
                v.doOutput = true
                v.setRequestProperty("Content-Type", "image/jpeg")
                v.setFixedLengthStreamingMode(inhalt.size)
                v.outputStream.use { it.write(inhalt) }
            }
            val status = v.responseCode
            val daten = (if (status in 200..299) v.inputStream else v.errorStream)?.use { it.readBytes() } ?: ByteArray(0)
            return status to daten
        } finally {
            v.disconnect()
        }
    }

    fun bericht(token: String, bericht: Bericht): Richtlinie =
        JsonFormat.decodeFromString(senden("POST", "/geraet/bericht", token, JsonFormat.encodeToString(Bericht.serializer(), bericht)))

    private fun senden(methode: String, pfad: String, token: String?, inhalt: String?, lesezeit: Int = 20_000): String {
        val v = oeffnen(pfad)
        try {
            v.requestMethod = methode
            v.connectTimeout = 15_000
            v.readTimeout = lesezeit
            v.setRequestProperty("Accept", "application/json")
            token?.let { v.setRequestProperty("Authorization", "Geraet $it") }
            if (inhalt != null) {
                v.doOutput = true
                v.setRequestProperty("Content-Type", "application/json; charset=utf-8")
                v.outputStream.use { it.write(inhalt.toByteArray()) }
            }

            val status = v.responseCode
            val antwort = (if (status in 200..299) v.inputStream else v.errorStream)?.bufferedReader()?.use { it.readText() } ?: ""
            if (status !in 200..299) {
                val fehler = runCatching { JsonFormat.decodeFromString(Serverfehler.serializer(), antwort) }.getOrDefault(Serverfehler(text = "HTTP $status"))
                throw Ablehnung(status, fehler)
            }
            return antwort
        } finally {
            v.disconnect()
        }
    }
}
