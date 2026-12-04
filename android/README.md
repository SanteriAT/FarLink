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
- Etänäytössä: napautus = vasen hiiren painike, pitkä painallus = oikea, vetäminen = rullaus.
- **Valikko (⋯):** pieni läpikuultava painike. Sen voi vetää mihin kohtaan tahansa, jotta se ei peitä etäkoneen painikkeita, ja paikka muistetaan. Valikossa ovat *Näppäimistö*, *Ctrl+Alt+Del*, *Lähetä tiedosto* ja *Katkaise*.
- **Näppäimistö:** puhelimen näppäimistöllä kirjoitettu teksti menee etäkoneelle, rivinvaihto on Enter. Näppäimistön yläpuolella on rivi näppäimiä, joita puhelimessa ei ole: Esc, Tab, Win, nuolet, Del ja Ctrl+Alt+Del. Kun palvelin on FarLink 2.17.2 tai uudempi, myös ä, ö ja erikoismerkit toimivat. Vanhempi palvelin saa kirjaimet A–Z, numerot ja välilyönnin.
- **Ctrl+Alt+Del** ja kirjautumisruutu toimivat, kun kohdekone ajaa FarLink-palvelua (Windows-version Palvelin-välilehti).

## Muutokset

- **1.1.1:** ä, ö ja å toimivat myös vanhemman palvelimen kanssa (suomalainen tai ruotsalainen näppäimistö kohdekoneella). Jos kohdekoneen FarLink on vanhempi kuin 2.17.2, sovellus kertoo siitä.
- **1.1.0:** valikkopainike on pienempi, läpikuultava ja siirrettävä. Lisäksi tulivat näppäimistö, erikoisnäppäimet ja Ctrl+Alt+Del.

## Rajoitukset

- Lähdeosoitetta ei voi asettaa käsin; käytetään laitteen oletusreitin osoitetta.
- Vain IPv4.
