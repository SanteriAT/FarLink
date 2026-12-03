package com.etayhteys.android

import android.media.AudioAttributes
import android.media.AudioFormat
import android.media.AudioTrack

/**
 * Toistaa palvelimen äänen: 48 kHz, 16-bit, stereo PCM (little-endian), sama muoto kuin Windows-palvelimella.
 * Puskuri on lyhyt ja kirjoitus ei blokkaa: kun puskuri on täynnä, paketti pudotetaan, jotta viive ei kasva.
 */
class PcmPlayer {
    private val lock = Any()
    private var released = false

    private val track: AudioTrack = run {
        val minBuf = AudioTrack.getMinBufferSize(RATE, AudioFormat.CHANNEL_OUT_STEREO, AudioFormat.ENCODING_PCM_16BIT)
        // noin 250 ms puskuri tai minimi, sen mukaan kumpi on suurempi
        val bufferSize = maxOf(minBuf, RATE * 4 / 4)
        AudioTrack.Builder()
            .setAudioAttributes(
                AudioAttributes.Builder()
                    .setUsage(AudioAttributes.USAGE_MEDIA)
                    .setContentType(AudioAttributes.CONTENT_TYPE_MOVIE)
                    .build(),
            )
            .setAudioFormat(
                AudioFormat.Builder()
                    .setSampleRate(RATE)
                    .setChannelMask(AudioFormat.CHANNEL_OUT_STEREO)
                    .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                    .build(),
            )
            .setBufferSizeInBytes(bufferSize)
            .setTransferMode(AudioTrack.MODE_STREAM)
            .build()
            .also { it.play() }
    }

    fun play(pcm: ByteArray) {
        synchronized(lock) {
            if (released) return
            track.write(pcm, 0, pcm.size, AudioTrack.WRITE_NON_BLOCKING)
        }
    }

    fun release() {
        synchronized(lock) {
            if (released) return
            released = true
            try {
                track.stop()
            } catch (e: IllegalStateException) {
                // ei käynnissä
            }
            track.release()
        }
    }

    companion object {
        const val RATE = 48000
    }
}
