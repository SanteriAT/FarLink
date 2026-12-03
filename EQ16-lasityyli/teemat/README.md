# Teemat

Tyylissä on seitsemän tummaa väriteemaa, ja jokainen on tässä kansiossa omana tiedostonaan. Käyttöliittymän rakenne ja mitat pysyvät samoina, kun teema vaihtuu. Vain alla olevat 11 väriä muuttuvat.

| Tiedosto | id | Nimi | Luonne |
|---|---|---|---|
| `01-aurora.json` | aurora | Revontuli | Oletus. Syaani, violetti ja vaaleanpunainen tummansinisellä |
| `02-sunset.json` | sunset | Auringonlasku | Oranssi ja koralli viininpunaisella |
| `03-ocean.json` | ocean | Meri | Turkoosi ja sininen syvänsinisellä |
| `04-forest.json` | forest | Metsä | Vaaleanvihreä ja sinivihreä tummanvihreällä |
| `05-amethyst.json` | amethyst | Ametisti | Laventeli ja magenta purppuralla |
| `06-gold.json` | gold | Kulta | Kulta ja oranssi tummanruskealla |
| `07-graphite.json` | graphite | Grafiitti | Lähes väritön. Sopii asiallisiin työkaluihin |

## Teeman kentät

| Kenttä | Käyttö |
|---|---|
| `tausta.ylä` / `tausta.ala` | Koko näkymän pystysuuntainen liukuväri. Ylempi väri on myös ikkunan taustaväri ennen kuin piirto alkaa. |
| `korostus.pää` | Valinnat, aktiivinen välilehden kuvake, muuttunut arvo, käyrän alku ja hehku, tekstikentän reuna. Koodissa nimi on `Glass.CYAN`. |
| `korostus.toinen` | Liukuvärin loppupää valitussa sirussa, kytkimessä ja säätimessä. Koodissa `Glass.VIOLET`. |
| `korostus.kolmas` | Varoitus- ja poistopainikkeet sekä otsikon liukuvärin loppu. Koodissa `Glass.PINK`. |
| `värivalot[0..3]` | Neljä pehmeää valoa, jotka leijuvat taustalla. Lasipinnat näyttävät lasilta juuri niiden takia. |
| `käyränLoppu` | Sama väri kuin `värivalot[2]`. Kaavioiden liukuväri on pää → toinen → käyränLoppu. |
| `ikkuna.ylä` / `ikkuna.ala` | Dialogin (ponnahdusikkunan) pinta, käytetään 95 % peittävänä. |

Nämä värit eivät vaihdu teeman mukana:

- teksti on aina valkoinen (100 %, 70 % tai 40 %);
- lasipinta on aina valkoinen (18 % → 5 % ja 20 % reuna);
- tilavärit ovat aina OK `#4CE3A0`, varoitus `#FFC857` ja virhe `#FF6F7D`;
- tumma teksti korostusvärin päällä on aina `#0A0E1F`.

## Uuden teeman lisääminen

1. Kopioi jokin JSON-tiedosto, anna sille seuraava numero ja muuta värit.
2. Pidä tausta hyvin tummana, kirkkaus noin 3–12 %. Valkoinen teksti ja lasi vaativat sen.
3. Pidä pääkorostus kirkkaana ja vaaleana, koska sen päälle tulee tumma teksti `#0A0E1F`.
4. Valitse kolmanneksi korostukseksi lämmin punertava sävy, jotta varoitus erottuu.
5. Kirjoita värivaloiksi täysin kylläiset värit. Koodi himmentää ne itse (55 % → 18 % → 0).
6. Lisää teema myös alustan koodiin:
   - **Android:** `android/ui/Themes.kt` (`ColorTheme(...)` ja `ALL`-lista). Jos sovelluskuvake seuraa teemaa, lisää uusi kuvake `android/tools/gen_icons.ps1`:llä ja manifestiin uusi `activity-alias`.
   - **Web:** `web/glass.css`, uusi `[data-theme="…"]`-lohko.
   - **Windows (WPF):** `muut-alustat/windows-wpf/Themes.cs`.
   - **iOS (SwiftUI):** `muut-alustat/ios-swiftui/Theme.swift`.

Tiedostot ovat lähde, josta värit kopioidaan koodiin. Mikään alusta ei lue niitä ajon aikana.
