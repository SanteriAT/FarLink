# Etäyhteys – Android-asiakas

Android-asiakas Windows-palvelimelle (`windows\`-kansion ohjelma). Yhdistää samalla protokollalla kuin Windows- ja Python-versiot:
TLS 1.3, sormenjälkitarkistus, salasanaan perustuva tunnistautuminen ja IP-säännöt.

Sovellus on **vain asiakas**: se katselee etänäyttöä ja lähettää kosketukset hiireksi. Palvelin vaatii Windowsin.

## Rakentaminen

1. Avaa Android Studiossa kansio `android\` (**File → Open**).
2. Odota Gradle-synkronointi. Studio luo Gradle-wrapperin ja lataa tarvittavat osat.
3. **Build → Build APK(s)** tai **Run** puhelimeen tai emulaattoriin.

Vaatimukset: Android Studio (sisältää JDK:n), Android SDK 35, minSdk 29 (Android 10).

## Käyttö

- Syötä kohdekoneen IP, portti ja salasana (sama kuin palvelimessa).
- Lisää vähintään yksi IP-sääntö (lähde → kohde). Ilman sääntöjä yhteys estetään.
- Ensimmäisellä yhteydellä näytetään palvelimen varmenteen sormenjälki. Vertaa sitä palvelimen näyttämään sormenjälkeen ja hyväksy.
- Etänäytössä: napautus = vasen hiiren painike, pitkä painallus = oikea, vetäminen = hiiren liike.
- **Katkaise** sulkee yhteyden.

## Rajoitukset (versio 1.0)

- Näppäimistö ja rullaus eivät ole vielä mukana.
- Lähdeosoitetta ei voi asettaa käsin; käytetään laitteen oletusreitin osoitetta.
- Vain IPv4.
