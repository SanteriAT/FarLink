# FarLink

> **Tekoälyavusteinen projekti:** FarLink on toteutettu tekoälyavusteisesti. Koodi ja dokumentaatio on tuotettu tekoälytyökalujen avulla tekijän ohjauksessa.

Etätyöpöytäsovellus Windowsille, joka

- **luo kohdekoneelle virtuaalinäytön** asiakkaan valitsemalla resoluutiolla ja virkistystaajuudella istunnon ajaksi ja poistaa sen istunnon päättyessä,
- **toimii vain sallituista IP-osoitteista sallittuihin IP-osoitteisiin**: jokainen yhteys tarkistetaan (lähde-IP, kohde-IP) -parina sekä asiakkaalla että palvelimella. Ilman sääntöjä kaikki estetään.

Etänäkymä näyttää vain virtuaalinäytön, ja hiiri/näppäimistö ohjautuu sille. Kohdekoneen fyysiset näytöt jatkavat toimintaansa normaalisti; virtuaalinäyttö lisätään niiden oikealle puolelle.

## Windows-sovellus (suositeltu)

Kansiossa [`windows/`](windows/) on natiivi WPF-sovellus EQ16-lasityylillä (animoitu värivalotausta, lasikortit, kelluva välilehtipalkki ja seitsemän väriteemaa). Asiakas ja palvelin ovat samassa ohjelmassa, eikä Pythonia tarvita.

- **Versiot:** jokainen versio on omassa kansiossaan `windows\dist\<versio>\`:
  - `FarLink-<versio>.exe` on kannettava ohjelma, joka käynnistyy ilman asennusta.
  - `FarLink-<versio>-asennus.exe` asentaa version rinnakkain muiden versioiden kanssa.
  - `FarLink-<versio>-lahdekoodi.zip` sisältää version lähdekoodin.

  Muutokset on kirjattu tiedostoon [windows/MUUTOKSET.md](windows/MUUTOKSET.md).
- **Asennus:** aja esimerkiksi `windows\dist\1.1.0\FarLink-1.1.0-asennus.exe`. Ohjelma asennetaan Program Filesiin, ja Käynnistä-valikkoon tulee pikakuvake. Halutessasi voit valita työpöydän pikakuvakkeen ja palvelimen automaattisen käynnistyksen kirjautuessa.
- **Välilehdet:**
  - *Yhdistä*: kohdekone, salasana, näyttö (virtuaalinäyttö tai kohdekoneen oma näyttö), resoluutio, virkistystaajuus, kuvanopeus ja laatu sekä ääni ja leikepöytä. Etäikkunasta voi lähettää tiedostoja.
  - *Säännöt*: lähtevät ja saapuvat IP-säännöt.
  - *Palvelin*: jaa tämä kone, tila, salasana, palomuurisääntö, oman näytön jakamisen sekä äänen ja leikepöydän salliminen, tiedostot ja tapahtumaloki.
  - *Asetukset*: väriteema, tunnetut palvelimet ja tietoja.
- **Päivitykset:** ohjelma tarkistaa käynnistyessään ja kerran päivässä GitHubin julkaisuista, onko uudempi versio saatavilla. Päivitys asennetaan vain, kun käyttäjä hyväksyy sen. Asennusohjelman SHA256-tarkistussumma tarkistetaan ennen ajoa. Tarkistuksen voi kytkeä pois Asetukset-välilehdeltä.
- Asetukset tallentuvat kansioon `%APPDATA%\FarLink`.
- Protokolla on sama kuin alla kuvatussa Python-versiossa, joten versiot toimivat ristiin.
- **Uusi versio:** nosta `<Version>` tiedostossa `windows\Etayhteys.csproj` ja aja `windows\build.ps1`. Skripti ei korvaa jo rakennettua versiota. Se vaatii .NET 11 SDK:n ja Inno Setup 6:n. Sovelluskuvake luodaan komennolla `python windows\tools\make_icon.py`.
- **Linuxilla:** `TFM=net10.0-windows windows/tools/build_nsis.sh` rakentaa kannettavan exen ja NSIS-asennusohjelman (`windows/installer/nsis/FarLink.nsi`) kansioon `windows\dist\<versio>-nsis\`. Tarvitaan `dotnet` ja `makensis`. Inno Setup toimii vain Windowsilla.
- **GitHub-julkaisu:** luo GitHubissa julkaisu, jonka tunniste on `v<versio>` (esim. `v2.16.0`). Työnkulku [`.github/workflows/julkaisu.yml`](.github/workflows/julkaisu.yml) rakentaa silloin Windows-koneella kannettavan exen, asennusohjelman ja lähdekoodipaketin ja liittää ne julkaisuun tarkistussummineen. Tunnisteen pitää vastata csproj-tiedoston versiota.
- Palvelin-välilehden *Käynnistä valvojana* -painike käynnistää ohjelman uudelleen järjestelmänvalvojana, jolloin myös mukautetut resoluutiot toimivat.

### Windows-palvelu (2.16)

FarLink voi toimia Windows-palveluna kuten Parsec. Silloin etäyhteys toimii jo ennen kirjautumista, lukitusnäytössä ja UAC-kehotteissa.

- **Käyttöönotto:** valitse asennusohjelmassa *Asenna FarLink-palvelu* tai ota se käyttöön *Palvelin*-välilehden *Windows-palvelu*-kytkimellä. Ensin pitää asettaa salasana ja vähintään yksi saapuva IP-sääntö. Käyttöönotto vaatii kerran järjestelmänvalvojan hyväksynnän.
- **Toiminta:** palvelu `FarLink` käynnistyy koneen mukana LocalSystem-tilissä. Se käynnistää palvelinprosessin aktiiviseen konsoli-istuntoon SYSTEM-oikeuksin ja siirtää sen uuteen istuntoon, kun käyttäjä kirjautuu ulos tai vaihtaa käyttäjää. Kaappaus ja syöte seuraavat näkyvää työpöytää: kirjautumisruutu, lukitusnäyttö ja UAC-kehotteet näkyvät ja niitä voi ohjata. Myös järjestelmänvalvojana ajetut ikkunat toimivat.
- **Ctrl+Alt+Del:** käytä etäikkunan työkalupalkin *Ctrl+Alt+Del*-painiketta tai paina Ctrl+Alt+End.
- **Asetukset:** palvelu käyttää palvelun asentaneen käyttäjän asetuksia (`%APPDATA%\FarLink`). Salasanan, sääntöjen ja portin muutokset tulevat voimaan heti. Varmenne on sama kuin ennen, joten asiakkaiden tallentamat sormenjäljet kelpaavat edelleen.
- Palvelu luo itse palomuurisäännön `FarLink-palvelu`, joka sallii vain IP-sääntöjen osoitteet palvelun porttiin, ja päivittää sen asetusten muuttuessa.
- Kun palvelu on käynnissä, ohjelman oma palvelin ei käynnisty. Tapahtumat kirjataan tiedostoon `%APPDATA%\FarLink\palvelu.log`, ja ne näkyvät myös Palvelin-välilehdellä.
- Palvelu ajaa ohjelmaa SYSTEM-oikeuksin. Asenna FarLink siksi asennusohjelmalla Program Filesiin, jotta muut kuin järjestelmänvalvojat eivät voi vaihtaa ohjelmatiedostoa.
- Komentorivi järjestelmänvalvojana: `FarLink.exe --asenna-palvelu` ja `FarLink.exe --poista-palvelu --pakota`.

### Matalan viiveen kuvavirta (1.1)

- **DXGI Desktop Duplication:** näytönohjain antaa kuvan ja muuttuneet alueet. Kaappaus herää vain, kun näyttö muuttuu. HDR-näytöillä käytetään GDI-kaappausta, koska 8-bittinen DXGI-kuva vääristäisi siellä värit. Parsecin virtuaalinäyttö on SDR-näyttö.
- **Ruutupalat:** vain muuttuneet 128 × 128 -palat pakataan JPEG-kuviksi, rinnakkain kaikilla ytimillä. Vierekkäiset palat yhdistetään enintään 1024 × 512 -alueiksi.
- **Vuonhallinta:** asiakas kuittaa jokaisen näytetyn kuvan, ja matkalla on enintään kaksi kuvaa. Hitaalla yhteydellä välikuvat jätetään väliin, eikä viive kasva jonoon. Laatu laskee automaattisesti ja nousee takaisin, kun yhteys vetää.
- Etänäkymän yläpalkissa näkyvät viive, kuvanopeus, kaistankäyttö, laatu ja kaappaustapa.

Mittaus samalla koneella, virtuaalinäyttö 1920 × 1080 ja jatkuvasti liikkuva animaatio. Viive on mitattu siitä, kun kuva piirtyy kohdenäytölle, siihen kun se on purettu asiakkaalla.

| | 1.0 | 1.1 |
|---|---|---|
| Viive, rajaton kaista | 42 ms | 31 ms |
| Kaistankäyttö | 40 Mbit/s | 8,4 Mbit/s |
| Viive 30 Mbit/s:n yhteydellä | 1 079 ms (95 %: 2 181 ms) | 31 ms (95 %: 34 ms) |
| 4K-kuvan kaappaus ja pakkaus | 53 ms | 12 ms (pieni muutos 0,6 ms) |

Python-asiakas ja -palvelin toimivat edelleen: palvelin käyttää vanhaa koko kuvan virtaa, jos asiakas ei tue ruutupaloja.

## Python-versio

### Vaatimukset

- Windows 10 21H2 / Windows 11
- Python 3.10+ ja `pip install -r requirements.txt`
- **Kohdekoneella:** [Parsec Virtual Display Driver](https://github.com/nomi-san/parsec-vdd) (esim. `parsec-vdd-0.45.0.0.exe`, tai 0.41, jos 0.45 ei toimi). Parsec-sovellusta ei tarvita.

## Kohdekone (palvelin)

```powershell
python server.py --set-password                       # yhteyssalasana (väh. 4 merkkiä, suositus 8; alle 8 näytetään varoitus)
python server.py --add-rule 192.168.1.20 192.168.1.10 # salli 192.168.1.20 -> tämän koneen 192.168.1.10
python server.py --add-rule 192.168.1.0/24 192.168.1.10
python server.py --list-rules
python server.py --remove-rule 2
python server.py --firewall                           # (admin) Windowsin palomuurisääntö lisäsuojaksi
python server.py                                      # käynnistä (tai kaynnista_palvelin.bat)
```

- *Lähde* = asiakaskoneen IP, *kohde* = palvelinkoneen IP, johon yhteys otetaan. Kumpikin voi olla osoite tai CIDR-verkko.
- Palvelin hylkää yhteyden heti TCP-tasolla ennen TLS-kättelyä, jos mikään sääntö ei vastaa.
- Käynnistyksessä tulostuu **varmenteen sormenjälki** – vertaa sitä asiakkaan ensimmäisellä yhteydellä näyttämään.
- Aja palvelin kirjautuneen käyttäjän työpöydällä (ei Windows-palveluna), mieluiten järjestelmänvalvojana (`kaynnista_palvelin.bat`). Järjestelmänvalvojaa tarvitaan, jos
  - resoluutio ei ole ajurin valmiissa listassa (mukautettu tila kirjoitetaan `HKLM\SOFTWARE\Parsec\vdd\<slot>` -avaimeen istunnon ajaksi ja palautetaan sen jälkeen), tai
  - haluat ohjata järjestelmänvalvojana ajettuja ikkunoita.
- Asetukset: `data/server_config.json` (`listen_address`, `port`, `max_width`, `max_height`, `max_fps`, `custom_resolution_slot`).
- Yksi istunto kerrallaan. 5 väärän salasanan jälkeen lähde-IP lukitaan 2 minuutiksi.

Ajurin valmiit tilat: 1280×720 ja 1600×900 (60/120/144/160/240 Hz), 1920×1080, 2560×1080, 2560×1440, 3440×1440 ja 3840×2160 (24/30/60/120/144/160/240 Hz). Muut resoluutiot toimivat mukautettuna tilana.

## Asiakas

```powershell
python client.py      # tai kaynnista_asiakas.bat
```

1. Lisää oikean puolen listaan sallitut parit *oma IP → kohdekoneen IP* (”Oma IP lähteeksi” täyttää lähteen automaattisesti).
2. Anna kohdekoneen IP, portti (oletus 47900) ja salasana.
3. Valitse resoluutio (tai *Mukautettu*), virkistystaajuus, kuvanopeus ja JPEG-laatu.
4. **Yhdistä**. Ensimmäisellä kerralla hyväksy palvelimen sormenjälki.

Asiakas sitoo yhteyden sallittuun lähdeosoitteeseen ja tarkistaa vielä toteutuneen (lähde, kohde) -parin. Jos koneessa on useita verkkokortteja, kiinteän lähdeosoitteen voi asettaa `data/client_config.json` -tiedoston kenttään `source_ip`.

Etäikkunassa **F11** vaihtaa koko näytön tilaan. Ikkunaa voi skaalata vapaasti.

## Tietoturva

- Liikenne on salattu **TLS 1.3**:lla. Palvelimen itse allekirjoitettu varmenne kiinnitetään asiakkaalla (`data/known_hosts.json`); muuttunut varmenne estää yhteyden.
- Salasanaa ei lähetetä: palvelin lähettää haasteen, asiakas vastaa HMAC-todisteella (PBKDF2-SHA256-avain, 300 000 kierrosta), joka on sidottu palvelimen varmenteeseen.
- IP-rajaus tehdään sovelluksessa tarkkoina pareina. `--firewall` lisää Windowsin palomuuriin saapuvan säännön (etä-IP:t, paikalliset IP:t, portti, python.exe) – palomuuri ei tunne pareja, joten se on karkeampi lisäkerros. Varmista, ettei muita laajempia sallivia sääntöjä samalle portille ole.
- Jos palvelin kaatuu, ajuri poistaa virtuaalinäytön itsestään noin sekunnissa (ajuria pitää pingata alle 100 ms välein).

## Rajoitukset

- Kuva siirretään JPEG-kehyksinä (ei H.264), mikä riittää lähiverkkoon; 4K vie paljon kaistaa.
- Ääni ja leikepöytä ovat vain Windows-sovelluksessa. Leikepöydällä siirtyy teksti, ei kuvia eikä tiedostoja. Ctrl+Alt+Del ei välity. Win-näppäin, Alt+Tab ja Ctrl+Esc välittyvät, kun etäikkuna on aktiivinen.
- Tiedostonsiirto on vain Windows-sovelluksessa (ei Python-versiossa). Kohdekoneen oman näytön jakamisessa näytön resoluution muutos kesken istunnon ei päivity.
- Kohdekoneen hiiren kohdistin piirretään kuvaan. Asiakkaan oma kohdistin näkyy lisäksi omalla paikallaan.

## Tiedostot

| Tiedosto | Sisältö |
|---|---|
| `server.py` | palvelin ja sen komentorivityökalut |
| `client.py` | asiakkaan graafinen käyttöliittymä |
| `etayhteys/vdd.py` | Parsec VDD -ajurin ohjaus, näyttötilan asetus |
| `etayhteys/iprules.py` | IP-sääntöjen tarkistus |
| `etayhteys/security.py` | TLS-varmenne, sormenjäljet, tunnistautuminen |
| `etayhteys/inputinject.py` | hiiri/näppäimistö (SendInput) |
| `etayhteys/protocol.py` | viestikehykset |

## Lisenssi

FarLink on julkaistu [MIT-lisenssillä](LICENSE).
