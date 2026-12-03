import java.util.Properties

plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose")
}

// Julkaisuallekirjoitus: luetaan android\keystore.properties (käyttäjän oma avain), tai varavaihtoehtona
// ~/.etayhteys/signing.properties. Ilman kumpaakaan release-APK jää allekirjoittamattomaksi.
val signingFile = listOf(
    rootProject.file("keystore.properties"),
    file(System.getProperty("user.home") + "/.etayhteys/signing.properties"),
).firstOrNull { it.exists() } ?: file("puuttuu")
val signingProps = Properties().apply {
    if (signingFile.exists()) signingFile.inputStream().use { load(it) }
}

android {
    namespace = "com.etayhteys.android"
    compileSdk = 35

    defaultConfig {
        applicationId = "com.etayhteys.android"
        // TLS 1.3 vaaditaan (palvelin käyttää vain TLS 1.3:a), ja se on Androidilla 10 (API 29) alkaen.
        minSdk = 29
        targetSdk = 35
        versionCode = 21
        versionName = "1.0.20"
    }

    signingConfigs {
        create("release") {
            if (signingProps.isNotEmpty()) {
                storeFile = file(signingProps.getProperty("storeFile"))
                storePassword = signingProps.getProperty("storePassword")
                keyAlias = signingProps.getProperty("keyAlias")
                keyPassword = signingProps.getProperty("keyPassword")
            }
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = false
            if (signingProps.isNotEmpty()) signingConfig = signingConfigs.getByName("release")
        }
    }

    // Lint-tarkistus ei toimi tämän työkaluketjun kanssa (AGP 8.7.3, Android Studio JBR); ohitetaan
    lint {
        checkReleaseBuilds = false
        abortOnError = false
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    buildFeatures {
        compose = true
        buildConfig = true
    }
}

kotlin {
    compilerOptions {
        jvmTarget.set(org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17)
    }
}

dependencies {
    implementation("androidx.core:core-ktx:1.13.1")
    implementation("androidx.activity:activity-compose:1.9.2")
    implementation(platform("androidx.compose:compose-bom:2024.09.00"))
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.foundation:foundation")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.lifecycle:lifecycle-viewmodel-compose:2.8.6")
}

