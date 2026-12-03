package com.etayhteys.android

import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress

/**
 * Wake-on-LAN: jäsentää MAC-osoitteen (esim. AA:BB:CC:DD:EE:FF, AA-BB-… tai AABBCCDDEEFF).
 * Palauttaa null, jos osoite on virheellinen.
 */
fun parseMac(text: String): ByteArray? {
    val hex = text.trim().replace(Regex("[:\\-.\\s]"), "")
    if (hex.length != 12 || !hex.all { it.isDigit() || it.lowercaseChar() in 'a'..'f' }) return null
    return ByteArray(6) { hex.substring(it * 2, it * 2 + 2).toInt(16).toByte() }
}

/** Herätyspaketti: 6 × 0xFF ja MAC-osoite 16 kertaa. */
fun magicPacket(mac: ByteArray): ByteArray {
    val packet = ByteArray(6 + 16 * mac.size)
    for (i in 0 until 6) packet[i] = 0xFF.toByte()
    for (r in 0 until 16) System.arraycopy(mac, 0, packet, 6 + r * mac.size, mac.size)
    return packet
}

/** Lähettää herätyspaketin UDP-broadcastina portille 9. Kutsutaan taustasäikeestä. */
fun sendMagicPacket(mac: ByteArray) {
    val packet = magicPacket(mac)
    val broadcast = InetAddress.getByName("255.255.255.255")
    DatagramSocket().use { socket ->
        socket.broadcast = true
        repeat(3) {
            socket.send(DatagramPacket(packet, packet.size, broadcast, 9))
        }
    }
}
