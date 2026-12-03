package com.etayhteys.android

/**
 * IP-säännöt: yhteys sallitaan vain, jos jokin sääntö kattaa parin (lähde-IP, kohde-IP).
 * Vastaa Python-version etayhteys/iprules.py-moduulia. Tuetaan IPv4-osoitteita ja CIDR-verkkoja.
 * Ilman sääntöjä kaikki yhteydet estetään.
 */
data class Rule(val src: Cidr, val dst: Cidr) {
    override fun toString(): String = "$src → $dst"
}

data class Cidr(val network: Long, val prefix: Int) {
    fun contains(ip: Long): Boolean {
        if (prefix == 0) return true
        val shift = 32 - prefix
        return (ip ushr shift) == (network ushr shift)
    }

    override fun toString(): String = "${longToIp(network)}/$prefix"
}

/** Jäsentää "192.168.1.20" tai "192.168.1.0/24". Heittää IllegalArgumentException-poikkeuksen virheellisestä. */
fun parseCidr(text: String): Cidr {
    val parts = text.trim().split("/")
    require(parts.size <= 2) { "Virheellinen verkko: $text" }
    val ip = ipToLong(parts[0])
    val prefix = if (parts.size == 2) {
        parts[1].trim().toIntOrNull() ?: throw IllegalArgumentException("Virheellinen CIDR: $text")
    } else {
        32
    }
    require(prefix in 0..32) { "Virheellinen CIDR-pituus: $text" }
    val mask = if (prefix == 0) 0L else (0xFFFFFFFFL shl (32 - prefix)) and 0xFFFFFFFFL
    return Cidr(ip and mask, prefix)
}

/**
 * Jäsentää yhden puolen säännöstä: osoitteen, CIDR-verkon (10.0.0.0/24) tai osoitevälin (10.0.0.0-10.0.0.128).
 * Väli muutetaan pienimmiksi vastaaviksi CIDR-verkoiksi.
 */
fun parseSpec(text: String): List<Cidr> {
    val t = text.trim()
    val dash = t.indexOf('-')
    if (dash < 0 || t.contains('/')) return listOf(parseCidr(t))
    val lo = ipToLong(t.substring(0, dash).trim())
    val hi = ipToLong(t.substring(dash + 1).trim())
    require(lo <= hi) { "Välin alku on suurempi kuin loppu: $text" }
    return coverRange(lo, hi)
}

private fun coverRange(lo: Long, hi: Long): List<Cidr> {
    val result = mutableListOf<Cidr>()
    var s = lo
    while (s <= hi) {
        var bits = 0
        while (bits < 32) {
            val size = 1L shl (bits + 1)
            if (s % size != 0L || s + size - 1 > hi) break
            bits++
        }
        result.add(Cidr(s, 32 - bits))
        s += 1L shl bits
    }
    return result
}

/** Kaikki säännöt CIDR-muodossa: väli laajenee useiksi verkoiksi, ja lähde × kohde muodostavat parit. */
fun expandRules(pairs: List<Pair<String, String>>): List<Rule> =
    pairs.flatMap { (src, dst) ->
        parseSpec(src).flatMap { s -> parseSpec(dst).map { d -> Rule(s, d) } }
    }

fun isAllowed(rules: List<Rule>, srcIp: String, dstIp: String): Boolean {
    val src = runCatching { ipToLong(srcIp) }.getOrNull() ?: return false
    val dst = runCatching { ipToLong(dstIp) }.getOrNull() ?: return false
    return rules.any { it.src.contains(src) && it.dst.contains(dst) }
}

private fun ipToLong(text: String): Long {
    val parts = text.trim().split(".")
    require(parts.size == 4) { "Virheellinen IP-osoite: $text" }
    var result = 0L
    for (part in parts) {
        val value = part.toIntOrNull()
        require(value != null && value in 0..255) { "Virheellinen IP-osoite: $text" }
        result = (result shl 8) or value.toLong()
    }
    return result
}

private fun longToIp(n: Long): String =
    "${(n shr 24) and 255}.${(n shr 16) and 255}.${(n shr 8) and 255}.${n and 255}"
