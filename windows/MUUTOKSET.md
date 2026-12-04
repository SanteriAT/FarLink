# Muutokset

Jokainen versio rakennetaan omaan kansioonsa `dist\<versio>\` komennolla `build.ps1`:

| Tiedosto | Käyttö |
|---|---|
| `Etayhteys-<versio>.exe` | Kannettava ohjelma: käynnistyy suoraan ilman asennusta |
| `Etayhteys-<versio>-asennus.exe` | Asennusohjelma. Jokainen versio asentuu omaan kansioonsa (`Program Files\Paikallinen etayhteys\<versio>`), ja sillä on oma pikakuvake ja oma asennuksen poisto. |
| `Etayhteys-<versio>-lahdekoodi.zip` | Lähdekoodi, josta version voi rakentaa uudelleen |

Versiot käyttävät samoja asetuksia (`%APPDATA%\Etayhteys`), joten säännöt, salasana ja tunnetut palvelimet ovat valmiina kaikissa versioissa. Kaksi palvelinta ei voi kuunnella samaa porttia yhtä aikaa.

Uusi versio: nosta `<Version>` tiedostossa `Etayhteys.csproj`, kirjaa muutokset tähän tiedostoon ja aja `build.ps1`. Skripti ei korvaa jo rakennettua versiota.

## 2.17.3 – 04.12.2026
- Korjaus: Androidilta kirjoitetut ä, ö ja å eivät menneet perille. Merkit muunnettiin näppäimiksi palvelun oman näppäimistöasettelun mukaan, joka voi olla eri kuin käyttäjän (esim. englanti). Nyt asettelu luetaan edustalla olevasta ikkunasta, myös kirjautumisruudussa. Lokiin kirjataan kerran istunnossa, miten ensimmäinen erikoismerkki lähetettiin (diagnostiikka).
- Yhteyspalkki avautuu taas hiirellä: kun hiiri on hetken kahvan päällä, palkki avautuu, ja se sulkeutuu, kun hiiri siirtyy pois. Kahvan napsautus kiinnittää palkin auki. Kahva on läpikuultavampi (30 %).
- Kahvan voi piilottaa palkin *Piilota kahva* -painikkeella. Piilotettuna kahva on aina ikkunan yläreunan keskellä, eikä sitä näy: palkki avautuu, kun hiiri pysähtyy yläreunan keskelle (160 × 6 pikseliä). Napsautukset siinä kohdassa menevät silti etäkoneelle. *Näytä kahva* palauttaa sen. Valinta muistetaan.

## 2.17.2 – 04.12.2026
- Palvelin hyväksyy kirjoitetun tekstin (`"text"`-viesti, ready-viestissä `"text": true`), esim. Android-sovelluksen näppäimistöltä. Merkki lähetetään näppäimenä kohdekoneen näppäimistöasettelulla, myös vaihto- ja AltGr-merkit, joten teksti toimii myös kirjautumisruudussa ja UAC-kehotteessa. Muut merkit lähetetään Unicode-merkkeinä. Rivinvaihto on Enter ja sarkain Tab.

## 2.17.1 – 04.12.2026
- Etäikkunan yhteyspalkki ei enää peitä etäkoneen yläreunaa. Aiemmin palkki tuli näkyviin aina, kun hiiri vietiin ikkunan yläreunaan, ja esti esimerkiksi selaimen välilehtipainikkeiden käytön. Nyt reunassa on vain pieni kahva (• • •). Palkki avautuu kahvaa napsauttamalla ja sulkeutuu, kun hiiri poistuu palkilta tai etänäkymää napsautetaan. Kahvan voi vetää mihin kohtaan tahansa ylä- tai alareunassa, ja paikka muistetaan (`viewer.json`).
- Yhteyspalkki on lyhyempi: painikkeet *Ctrl+Alt+Del*, *Tiedosto…*, *Koko näyttö* ja *Katkaise*. Tilatieto lyhennetään tarvittaessa. Ilmoitukset, kuten vastaanotettu tiedosto, avaavat palkin hetkeksi.
- Korjaus: kohdekoneen oman näytön yhteys epäonnistui ilmoituksella *Kohdekoneen näyttöä ei löydy*, kun Windows oli vaihtanut näytön laitenimen (esim. `\\.\DISPLAY1` → `\\.\DISPLAY3`). Asiakas hakee nyt kohdekoneen näytöt ennen yhdistämistä ja tunnistaa valitut näytöt sijainnin ja koon, ensisijaisuuden tai järjestyksen perusteella. Valinnat päivittyvät uusiin nimiin. Jos näyttöä ei löydy, asiakas pyytää valitsemaan sen uudelleen eikä yritä turhaan. Palvelin jakaa ainoan näyttönsä, vaikka pyydetty nimi olisi vanha.

## 2.17.0 – 04.12.2026
- **Päivitysten tarkistus GitHubista.** Ohjelma tarkistaa käynnistyessään ja kerran päivässä, onko GitHubissa (SanteriAT/FarLink) julkaistu uudempi versio. Esijulkaisut ja luonnokset ohitetaan. Kun uusi versio löytyy, ohjelma näyttää julkaisun tiedot ja vaihtoehdot *Myöhemmin*, *Ohita tämä versio*, *Näytä julkaisu* ja *Asenna päivitys*. Jos ohjelma on piilotettuna ilmoitusalueella, se näyttää Windowsin ilmoituksen.
- *Asenna päivitys* lataa julkaisun asennusohjelman ja tarkistaa sen SHA256-tarkistussumman julkaisun `.sha256`- tai `SHA256SUMS.txt`-tiedostosta. Sen jälkeen se käynnistää asennusohjelman (järjestelmänvalvojan kehote) ja sulkee ohjelman. Ilman täsmäävää tarkistussummaa asennusohjelmaa ei ajeta. Kannettavassa versiossa tarjotaan julkaisusivua.
- Asetukset-välilehdellä on Päivitykset-kortti: automaattisen tarkistuksen kytkin, tila, *Tarkista nyt* ja linkki julkaisuihin.

## 2.16.5 – 04.12.2026
- Asennusohjelmassa on lisenssisivu: FarLink on julkaistu MIT-lisenssillä (© 2026 Santeri Ala-Turkia). Lisenssiteksti asennetaan ohjelmakansioon tiedostoksi `LICENSE.txt`, ja tekijänoikeus näkyy asennusohjelman tiedoissa.

## 2.16.4 – 03.12.2026
- Korjaus: asennusohjelma ei poistanut aiempia versioita. Aiemmat versiot ovat nyt oletuksena valittuina, ja ne poistetaan **ennen** uuden version asennusta. Sivulla *Aiemmat versiot* voi poistaa rastin, jos haluaa pitää version rinnakkain. Hiljaisessa asennuksessa (`/S`) aiemmat versiot poistetaan, ja `/POISTAVANHAT=0` jättää ne paikalleen.
- NSIS-asennusohjelma ajaa ensin vanhan version oman poisto-ohjelman. Jos versio jää silti rekisteriin (poisto-ohjelma puuttuu tai epäonnistuu), sen kansio, pikakuvakkeet, palomuurisääntö ja rekisteritieto poistetaan suoraan. Vaiheet kirjataan tiedostoon `asennusloki.txt` asennuskansiossa.
- Inno Setup -asennusohjelma ajaa NSIS-version poisto-ohjelman niin, että se odottaa poiston loppuun.
- Käynnistä-valikon kuvakkeen nimi on nyt *FarLink* ilman versionumeroa, samoin työpöydän pikakuvakkeen ja automaattisen käynnistyksen (*FarLink (palvelin)*) nimet. NSIS-version asennuksen poisto poistaa nämä kuvakkeet vain, jos sama versio loi ne viimeksi.

## 2.16.3 – 03.12.2026
- Asennusohjelman oletusvalinnat: FarLink-palvelu ja palvelimen käynnistys kirjautuessa ovat valittuina, työpöydän pikakuvake ei ole.
- NSIS-asennusohjelma (`installer/nsis/FarLink.nsi`, rakennus `tools/build_nsis.sh`) Inno Setupin rinnalle. Sen voi kääntää myös Linuxilla. Siinä on sama sivu aiempien versioiden poistolle kuin Inno-asennuksessa: muut asennetut versiot (Inno ja NSIS, kaikki käyttäjät ja vain tämä käyttäjä) luetellaan, ja valitut poistetaan asennuksen jälkeen. Hiljainen asennus: `/S`, ja muiden versioiden poisto samalla `/POISTAVANHAT=1`.

## 2.16.2 – 03.12.2026
- Korjaus (palvelutila): kohdekone ei vastannut, kun palvelu siirtyi uuteen versioon. Palomuurisääntö on versiokohtainen ja koskee vain kyseisen version ohjelmatiedostoa, joten uuden version yhteydet estettiin hiljaa. Palvelu luo nyt oman palomuurisääntönsä "FarLink-palvelu" ja päivittää sen aina, kun portti tai IP-säännöt muuttuvat. Sääntö sallii vain sääntöjen lähdeosoitteet sääntöjen kohdeosoitteisiin. Palvelun poisto poistaa myös säännön.

## 2.16.1 – 03.12.2026
- Korjaus (palvelutila): kirjautumisen jälkeen etäkuva jäi mustaksi, kunnes yhteys avattiin uudelleen, ja UAC-kehote jäädytti kuvan. Ruutupalojen JPEG-pakkaus loi kaappaussäikeeseen WPF:n piilotetun viesti-ikkunan, jonka jälkeen Windows ei antanut siirtää säiettä toiselle työpöydälle. Pakkaus tehdään nyt aina säikeistössä, joten kaappaus seuraa kirjautumisruudun, työpöydän ja UAC-kehotteen vaihtoja.
- Jos kaappausta tai syötettä ei voida siirtää näkyvälle työpöydälle, siitä kirjataan lokiin Windows-virhe.
- Palvelutilassa GDI-varatavalle siirtynyt kaappaus kokeilee DXGI:tä uudelleen 30 sekunnin välein (esim. jos DXGI ei ollut valmis kirjautumisen aikana).

## 2.16.0 – 03.12.2026
- **Windows-palvelu (kuten Parsec).** Palvelin-välilehdellä on uusi Windows-palvelu-kortti, ja asennusohjelmassa on vastaava valinta. Palvelu käynnistyy koneen mukana LocalSystem-tilissä. Se käynnistää palvelinprosessin (`FarLink.exe --agentti`) aktiiviseen konsoli-istuntoon SYSTEM-oikeuksin. Näin yhteyden voi ottaa jo ennen kirjautumista, ja kirjautumisruutu, lukitusnäyttö ja UAC-kehotteet näkyvät etänä ja niitä voi ohjata.
- Kaappaus ja syöte seuraavat syötetyöpöytää (Default ↔ Winlogon). DXGI-kaappaus luodaan uudelleen, kun työpöytä vaihtuu.
- Kun käyttäjä kirjautuu ulos tai vaihtaa käyttäjää, palvelu siirtää palvelinprosessin uuteen konsoli-istuntoon. Kaatunut prosessi käynnistetään uudelleen, ja odotusaika pitenee, jos se kaatuu toistuvasti.
- Ctrl+Alt+Del: etäikkunan työkalupalkissa on uusi painike, ja Ctrl+Alt+End toimii samoin. Palvelutilassa näppäinyhdistelmä lähetetään SendSAS-kutsulla. Asennus asettaa käytännön `SoftwareSASGeneration = 1`, jos ylläpitäjä ei ole asettanut sitä itse.
- Palvelu käyttää asentajan asetuksia (`%APPDATA%\FarLink`: salasana, säännöt ja varmenne). Muutokset tulevat voimaan heti tallennettaessa, eikä käynnissä olevia istuntoja katkaista, ellei portti tai kuunteluosoite muutu. Vastaanotetut tiedostot menevät asentajan kansioon `Tiedostot\FarLink Transfer`.
- Kun palvelu on käynnissä, ohjelman oma palvelin ei käynnisty, koska portti on palvelun käytössä. Palvelin-välilehti näyttää silloin palvelun lokin (`palvelu.log`).
- Komentorivi järjestelmänvalvojana: `FarLink.exe --asenna-palvelu [--data <kansio>] [--saapuneet <kansio>]` ja `FarLink.exe --poista-palvelu [--pakota]`. Version asennuksen poisto poistaa palvelun vain, jos palvelu kuuluu siihen versioon.

## 2.15.9 – 03.12.2026
- Palvelimen Asetukset-kohtaan tuli "Käynnistä korotettuna kirjautuessa" -kytkin. Se luo ajastetun tehtävän (korkeimmat oikeudet), joka käynnistää ohjelman kirjautumisen yhteydessä ilman UAC-kehotteita. Tehtävän luominen ja poistaminen vaatii kerran järjestelmänvalvojan hyväksynnän.

## 2.15.8 – 30.11.2026
- IP-säännöissä voi käyttää osoitevälejä (esim. 10.0.0.0-10.0.0.128). Väli muunnetaan CIDR-verkoiksi, ja se toimii lähde- ja kohdekentässä.

## 2.15.7 – 30.11.2026
- Syötteen välitys kirjaa palvelimen lokiin, jos Windows hylkää hiiri- tai näppäinsyötteen (virhekoodi ja mahdollinen syy, esim. etualalla oleva korotetun oikeustason ikkuna). Kukin virhekoodi kirjataan kerran.

## 2.15.6 – 30.11.2026
- Vierityspalkin ja korttien väliin tuli 12 dp:n väli, kuten Ikkunaohjeessa.

## 2.15.5 – 30.11.2026
- Pääikkunan ulkokulmien säde kasvoi 48 dp:stä 64 dp:hen.

## 2.15.4 – 30.11.2026
- Pääikkunan ulkokulmien säde kasvoi 36 dp:stä 48 dp:hen, jotta kaari ulottuu pidemmälle reunoille.

## 2.15.3 – 30.11.2026
- Pääikkunan ulkokulmien säde kasvoi 28 dp:stä 36 dp:hen.

## 2.15.2 – 30.11.2026
- Pääikkunan kulmat ovat 28 dp:n säteellä (ei Windowsin oletuskulma). Suurennettu ikkuna on suorakulmio.

## 2.15.1 – 30.11.2026
- Ikkunan kulmat pyöristetään Windows 11:n pyöreällä kulmalla (DWM 33), ja reunan väri poistetaan (DWM 34), kuten Ikkunaohjeessa.

## 2.15.0 – 30.11.2026
- Ikkuna mitoitettu Ikkunaohjeen mukaan (Ikkunaohje/OHJE.md): otsikkorivi 70 dp, ikkunan sisennys 30/16/20/16, sivu 20 dp otsikosta, kortin sisennys 22 × 18, pääpainikkeen sisennys 16 × 12, välilehden sisennys 22 × 10, ikkunapainikkeet 44 × 34 ja säde 12, dialogi enintään 620 dp leveä sisennyksellä 28/24/28/22.
- Ei vielä tehty: kohdistuksen tarkka tarkistus viitekuvaan (viite-paaikkuna.png) ja sivun 900 dp:n leveys suuressa ikkunassa.

## 2.14.0 – 30.11.2026
- Pääikkunassa ei ole enää Windowsin otsikkopalkkia. Sen tilalla on oma yläpalkki, jossa on pienennys-, koko näyttöön / palautus- ja sulkemisnapit (sama tyyli kuin FolderLinkissä). Ikkunaa voi raahata yläpalkista ja muuttaa kokoa reunoista.
- Tilarivi ja napit ovat yläpalkissa, ja tilarivi vie edelleen Asetukset-välilehdelle. Etäikkunat säilyttävät Windowsin otsikkopalkin.

## 2.13.3 – 30.11.2026
- Ulkoasu tarkistettiin EQ16-lasityylin ohjeen mukaan (EQ16-lasityyli/OHJE.md). Värit, lasipinnat, säteet, välit, kirjasimet, välilehtipalkki ja liukusäätimet vastasivat jo ohjetta. Valitun sirun ja korostusten liukuväri on nyt täysi (aiemmin 85 %).

## 2.13.2 – 30.11.2026
- Sama kuin 2.13.1; korjattu tekijänoikeusmerkki (©) ohjelman tiedoissa.

## 2.13.1 – 30.11.2026
- Korjaus: 120 Hz ja 160 Hz eivät enää ole ajurin esiasetuksia, koska ajuri ei tue niitä kaikilla resoluutioilla (esim. 3840×2160 antoi virheen koodi -2). Ne luodaan nyt mukautettuna tilana, joka vaatii järjestelmänvalvojan oikeudet.
- Liukusäädin napsahtaa edelleen 120 Hz:iin ja 160 Hz:iin.

## 2.13.0 – 30.11.2026
- **Käyttäjät on oma välilehtensä** Palvelin- ja Asetukset-välilehtien väliin.
- **Käyttäjäkohtaiset oikeudet:** jokaiselle lisätunnukselle voi valita, saako se käyttää kohdekoneen näyttöä, virtuaalinäyttöä, ääntä ja leikepöytää sekä tiedostoja. Oikeus ei ylitä palvelimen yleisasetuksia (esim. jos ääni on kiellettynä palvelimella, ei sitä anneta kenellekään).
- Oletuskäyttäjän oikeudet määräytyvät edelleen Palvelin-välilehdeltä.
- Kielletty toiminto hylätään yhteyden alussa virheilmoituksella. Ääni ja leikepöytä ja tiedostot pois kielletyiltä käyttäjiltä jätetään vain pois.

## 2.12.0 – 30.11.2026
- Vastaanotetut tiedostot tallentuvat nyt kansioon `Tiedostot\FarLink Transfer` (käyttäjän Asiakirjat-kirjasto). Aiemmin kansio oli `%APPDATA%\FarLink\Vastaanotetut`. Vanhat tiedostot jäävät siihen, joten siirrä ne tarvittaessa käsin.

## 2.11.0 – 30.11.2026
- **Tiedostot leikepöydällä:** kun kopioit tiedostoja Resurssienhallinnassa etäyhteyden ollessa auki, ne lähetetään kohdekoneelle tiedostonsiirrolla. Vastaanotetut tiedostot asetetaan kohdekoneen leikepöydälle, joten niitä voi liittää heti. Tiedostot tallentuvat kansioon `Vastaanotetut`.
- Kansioita ei lähetetä. Tiedostot yli 20 Gt ohitetaan.
- **Tilarivi:** pääikkunan tilassa näkyy yhdistetyn etäikkunan kuvanopeus ja viive sekunnin välein. Uudelleenyhdistyksen aikana rivi on keltainen ja kertoo, että yhteys yritetään palauttaa.

## 2.10.0 – 30.11.2026
- 120 Hz ja 160 Hz on lisätty ajurin esiasetuksiin kaikille tunnetuille resoluutioille. Ne toimivat siis ilman järjestelmänvalvojan oikeuksia, jos ajuri tukee niitä. Tämä on vielä testaamatta tavallisella käyttäjällä.
- Virkistystaajuuden liukusäädin napsahtaa hiirellä vedettäessä lähimpään ajurin esiasetukseen, kun arvo on 5 Hz:n sisällä. Näppäimistö ja hiiren rulla siirtävät yhden Hz:n kerrallaan.

## 2.9.0 – 30.11.2026
- **Virtuaalinäytön virkistystaajuus** on liukusäädin 24–240 Hz. Aiemmat valintapainikkeet (60, 144, 240 Hz jne.) korvattiin.
- 120 Hz ja 160 Hz ovat nyt valittavissa. Ne eivät ole ajurin valmiita tiloja, joten ne luodaan mukautettuna tilana. Se vaatii, että palvelin on käynnissä järjestelmänvalvojana (ohjelma kertoo tämän virheen sattuessa).

## 2.8.0 – 30.11.2026
- **Kuvanopeus:** asiakkaan liukusäädin ylittää aiemman 60 fps:n rajan. Enimmäismäärä on asiakkaan näytön virkistystaajuus (vähintään 60, enintään 240).
- **Kuvanlaatu:** enimmäisarvo on nyt 100 % (aiemmin 95 %). Palvelin hyväksyy saman alueen.
- Palvelimen asetustiedoston kenttä `max_fps` ei enää rajoita kuvanopeutta. Raja on kiinteä 240 fps.

## 2.7.0 – 30.11.2026
- **Käyttäjäkohtaiset tunnukset:** Palvelin-välilehdelle tuli kortti *Käyttäjät*. Lisää käyttäjä tunnuksella ja salasanalla. Palvelin tallentaa vain salasanan tiivisteen.
- Asiakas antaa tunnuksen Yhdistä-välilehden kentässä *Käyttäjätunnus*. Tyhjä kenttä = oletuskäyttäjä, eli yhteissalasana kuten ennen.
- Tuntematon tunnus hylätään samalla tavalla kuin väärä salasana. Palvelin ei paljasta, mitkä tunnukset ovat olemassa.
- Istuntolokiin tulee käyttäjän nimi.
- Vanha asiakas (ja Python-versio) toimii ilman tunnusta oletuskäyttäjänä.
- Oikeudet (esim. vain tietyt näytöt tai tiedostot per käyttäjä) eivät ole vielä mukana.

## 2.6.0 – 30.11.2026
- **Kuvat leikepöydällä:** kuvakaappaus kulkee nyt molempiin suuntiin PNG-muodossa. Kuvat välitetään vain, kun molemmat puolet tukevat sitä (ominaisuus `clipimg`). Vanhat versiot toimivat kuten ennen ilman kuvia.
- Leikepöydän muutokset tunnistetaan Windowsin sekvenssinumerolla, joten tyhjä tarkistus ei lue leikepöytää turhaan.
- Tiedostot leikepöydällä (Resurssienhallinnan kopioidut tiedostot) eivät vielä kulje. Käytä tiedostonsiirtoa.

## 2.5.0 – 30.11.2026
- **Suosikkiprofiilit:** Yhdistä-välilehden alussa on *Profiilit*. Tallenna nykyiset yhteysasetukset nimellä ja lataa ne yhdellä napsautuksella. Salasanaa ei tallenneta profiiliin.
- **Windows-näppäin ja Alt+Tab:** kun etäikkuna on aktiivinen, Windows-näppäin, Alt+Tab ja Ctrl+Esc välittyvät kohdekoneelle, eivätkä ne avaa Käynnistä-valikkoa tai vaihda ikkunaa tässä koneessa. Ctrl+Alt+Del ei edelleenkään välity.

## 2.4.0 – 30.11.2026
- **Automaattinen uudelleenyhdistys:** jos etäyhteys katkeaa (esim. verkon lyhyt katko), etäikkuna yhdistää uudelleen samoilla asetuksilla. Yritykset ovat 2, 4, 8 ja sitten 15 sekunnin välein, yhteensä kahdeksan kertaa. Jos yhteyttä ei saada takaisin, ikkuna sulkeutuu kuten ennenkin.
- Uudelleenyhdistys käyttää samaa salasanaa, joka annettiin yhdistettäessä. Ohjelman sulkeminen tai ikkunan kiinni painaminen lopettaa yritykset.
- Kohdekoneen kohdistimen piirtäminen kuvaan oli jo toteutettu. README:n rajoitus korjattiin vastaamaan toimintaa.

## 2.3.2 – 30.11.2026
- Herätys (Wake-on-LAN) on Yhdistä-välilehden alimmainen kortti, koska se on harvemmin käytetty.

## 2.3.1 – 30.11.2026
- Korjaus: asennusohjelma ei tunnistanut käynnissä olevaa FarLink-ohjelmaa, koska tunnistus etsi vain vanhaa prosessin nimeä (Etayhteys). Nyt se tunnistaa molemmat nimet ja kysyy ennen sulkemista.

## 2.3.0 – 30.11.2026
- **Wake-on-LAN:** Yhdistä-välilehdellä on kortti *Herätys (Wake-on-LAN)*. Anna kohdekoneen MAC-osoite ja paina *Herätä kone*. Ohjelma lähettää herätyspaketin lähiverkon yleislähetykseen ja muistaa MAC-osoitteen kohdekoneen osoitteen mukaan.
- Palvelin-välilehdellä näkyy tämän koneen verkkokorttien MAC-osoitteet, jotta ne voi kirjoittaa asiakkaan kenttään.
- Herätys täytyy sallia kohdekoneen BIOS/UEFI- ja verkkokorttiasetuksissa. Ohjelma ei yhdistä automaattisesti heräämisen jälkeen, vaan yhdistät itse, kun kone on käynnistynyt.
- Herätyspaketti ei kulje IP-sääntöjen kautta, koska se on yleislähetys eikä yhteys.

## 2.2.0 – 30.11.2026
- Lähes kaikki tekstit on käännetty: lokiviestit, virheilmoitukset, dynaamiset tilatekstit ja pitkät ohjeet. Kieli vaihtuu heti Asetukset-välilehdeltä.
- Asennusohjelman teksti (Inno Setup) on yhä suomeksi.
- Kääntämättä voi jäädä yksittäinen harvinainen viesti. Silloin näkyy suomeksi alkuperäinen teksti.

## 2.1.0 – 30.11.2026
- **Kielivalinta:** Asetukset → *Kieli*: suomi, English, svenska, Deutsch, français, italiano ja español. Vaihto on heti voimassa. Oletuksena on käyttöjärjestelmän kieli, jos se on tuettu, muuten englanti.
- Käännökset kattavat valikot, välilehdet, painikkeet, otsikot, ohjeet ja virheilmoitukset, jotka näkyvät ikkunoissa. Dynaamiset viestit (esim. "Yhdistetty: näyttö 2 …") ja palvelimen tapahtumaloki ovat yhä suomeksi, ja niitä voi kääntää seuraavaksi.

## 2.0.0 – 30.11.2026
- **Ohjelman nimi on nyt FarLink.** Aiempi nimi oli Paikallinen etäyhteys. Tiedostot ovat nyt `FarLink-<versio>.exe`, `FarLink-<versio>-asennus.exe` ja `FarLink-<versio>-lahdekoodi.zip`. Asennuskansio on `Program Files\FarLink\<versio>`, ja palomuurisääntö on nimeltään `FarLink <versio> (palvelin)`.
- Asetukset ovat kansiossa `%APPDATA%\FarLink`. Jos siirrät vanhat asetukset kansiosta `%APPDATA%\Etayhteys`, kopioi tiedostot uuteen kansioon ennen ensimmäistä käynnistystä.
- Asennusohjelma sulkee sekä uuden nimen että vanhan nimen (`Etayhteys.exe`) mukaiset ohjelmat ennen asennusta.
- Pelkkä nimenmuutos, ei muita toiminnallisia muutoksia.

## 1.7.1 – 30.11.2026
- Asennusohjelma sulkee ennen asennusta käynnissä olevat Paikallinen etäyhteys -ohjelmat, myös aiemmista versioista. Vanha palvelin ei enää jää taustalle varaamaan porttia tai ottamaan yhteyksiä. Jos ohjelma on käynnissä, asennus kysyy ensin, saako sen sulkea. Käynnissä olevat etäyhteydet katkeavat.

## 1.7.0 – 30.11.2026
- **Useita näyttöjä samaan aikaan.** Yhdistä → *Näytöt*: **Hae kohdekoneen näytöt** lukee kohdekoneen fyysiset näytöt. Valitse niistä haluamasi ja lisäksi halutessasi virtuaalinäyttö. Jokainen valittu näyttö avautuu omaan etäikkunaansa, ja ikkunat sijoittuvat eri näytöille vasemmalta oikealle.
- Kohdekoneen fyysinen näyttö välitetään sellaisenaan. Virtuaalinäyttö luodaan kohdekoneen näyttöjen oikealle puolelle.
- Palvelin hyväksyy enintään 4 samanaikaista istuntoa. Saman fyysisen näytön voi jakaa vain yhdelle yhteydelle, ja virtuaalinäyttö on kerrallaan vain yhdessä yhteydessä.
- Ääni ja leikepöytä välitetään vain ensimmäiseen yhteyteen, jottei ääni kuulu kahteen kertaan.
- Näyttöluettelo haetaan erillisellä kyselyllä (`query = "displays"`), ja se on yhteensopiva aiempien versioiden kanssa.
- Testattu: näyttöluettelo, fyysisen näytön istunto, saman näytön toisen yhteyden esto ja virtuaalinäyttö kohdekoneella. Samanaikaista useaa fyysistä ja virtuaalista istuntoa ei ole vielä testattu kahdella näytöllä.
- Tässä testikoneessa DXGI-kaappaus ei löytänyt näyttöä, joten kaappaus tehtiin GDI:llä. Toiminta on sama, mutta kuvanopeus voi olla pienempi.

## 1.6.2 – 30.11.2026
- Asennusohjelman lopetussivulla on valinta **Avaa Parsecin etusivu**, joka on oletuksena pois päältä.

## 1.6.1 – 30.11.2026
- Palvelin-välilehdellä puuttuvan virtuaalinäyttöajurin kohdalla on painike **Asenna ajuri**. Se näyttää asennusohjeet, avaa lataussivun ja tarkistaa ajurin uudelleen.
- Asennusohjelma näyttää ennen asennusta huomion: lähiverkkorajaus, virtuaalinäyttöajuri ja Parsec. Yhteys lähiverkon ulkopuolelta tehdään Parsecin kautta. Ohjelma ei kilpaile Parsecin kanssa eikä korvaa sitä.

## 1.6.0 – 30.11.2026
- **Ääni:** kohdekoneen äänilähtö toistetaan etäyhteyden ajan asiakaskoneella. Asetus on Yhdistä → *Ääni ja leikepöytä* (oletus päällä). Kohdekoneen omat kaiuttimet toistavat äänen edelleen. Viivettä ei ole vielä mitattu kahden koneen välillä.
- **Leikepöytä:** teksti synkronoituu molempiin suuntiin, enintään 8 Mt. Kuvat ja tiedostot eivät kulje leikepöydän kautta.
- Palvelin → Asetukset: **Salli äänen ja leikepöydän siirto** (oletus päällä). Kun se on pois päältä, palvelin ei lähetä ääntä eikä synkronoi leikepöytää.
- Protokolla: uudet viestityypit 5 (ääni, PCM 48 kHz, 16-bit, stereo) ja 6 (leikepöydän teksti). Ominaisuudet `audio` ja `clipboard` neuvotellaan hello/ready-viesteissä, joten vanhat versiot ohittavat ne. Python-versio ei tue näitä.
- Uusi riippuvuus: NAudio 2.2.1 (WASAPI-kaappaus ja toisto).

## 1.5.2 – 30.11.2026
- Salasanadialogi ja muut ikkunat mukautuvat ikkunan leveyteen. Aiemmin kapealla ikkunalla dialogi ylitti reunat ja Tallenna-painike leikkautui. Kentän pitkä vihjeteksti lyhenee kolmella pisteellä.

## 1.5.0 – 1.5.1 – 30.11.2026
- Yhteyssalasanan vähimmäispituus on 4 merkkiä (aiemmin 8). Alle 8 merkin salasanasta näytetään varoitus, ja sen voi silti hyväksyä. Sama muutos on Python-palvelimessa.
- Yhdistä → Näyttö: valinta **Virtuaalinäyttö** tai **Kohdekoneen näyttö**. Kohdekoneen oma näyttö välitetään sellaisenaan, eikä virtuaalinäyttöä luoda. Resoluutio ja taajuus ovat silloin kohdekoneen omat.
- Palvelin → Asetukset: **Salli kohdekoneen oman näytön jakaminen** (oletus päällä). Kun se on pois päältä, palvelin hylkää tämän tyyppiset yhteydet.
- **Tiedostonsiirto** molempiin suuntiin salatussa yhteydessä:
  - Etäikkunan painike *Lähetä tiedosto…* tai tiedoston pudottaminen etäikkunaan lähettää tiedoston kohdekoneelle.
  - Palvelin → Tiedostot: *Lähetä tiedosto asiakkaalle…* näkyy, kun istunto on käynnissä.
  - Vastaanotetut tiedostot tallentuvat kansioon `%APPDATA%\Etayhteys\Vastaanotetut`. Tiedosto nimetään vasta, kun koko ja tarkistussumma (SHA-256) täsmäävät. Olemassa olevaa tiedostoa ei korvata.
  - Tiedostonsiirto vaatii, että molemmat puolet ovat tätä versiota tai uudempaa. Python-versio ei tue sitä.

## 1.4.0 – 29.11.2026
- Rasti pienentää ohjelman tehtäväpalkin ilmoitusalueelle. Ohjelma ja palvelin jatkavat taustalla, ja ensimmäisellä kerralla näytetään ilmoitus.
- Ilmoitusalueen kuvake: napsautus avaa ikkunan. Oikean painikkeen lasityylisessä valikossa ovat Avaa ikkuna, Jaa tämä kone (kytkin) ja Sulje ohjelma. Kuvakkeen työkaluvihje näyttää tilan.
- Asetukset → Ikkunan sulkeminen → "Pienennä ilmoitusalueelle". Kun asetus on pois päältä, rasti sulkee ohjelman. Oletuksena asetus on päällä.
- Samaa versiota voi ajaa vain yhden kerrallaan: uusi käynnistys tuo käynnissä olevan ikkunan esiin. Eri versiot voivat olla käynnissä rinnakkain.
- Automaattinen käynnistys kirjautuessa (`--palvelin --pienennetty`) avaa ohjelman suoraan ilmoitusalueelle.
- Windowsin uloskirjautuminen ja sammutus sulkevat ohjelman normaalisti.

## 1.3.1 – 29.11.2026
- Aiemmat versiot -sivulla versioiden nimet näkyvät nyt oikein. Jos sama versio oli asennettu sekä käyttäjälle että kaikille, nimeen tuli Windowsin tarkenne kahteen kertaan.

## 1.3.0 – 29.11.2026
- Asennusohjelmassa on uusi sivu "Aiemmat versiot". Se näytetään vain, jos koneelle on asennettu muita versioita, myös 1.1.0:aa edeltänyt versioton asennus. Valitut versiot poistetaan asennuksen jälkeen. Oletuksena mitään ei poisteta, ja asetukset säilyvät.
- Hiljainen asennus: `/POISTAVANHAT=1` poistaa kaikki muut versiot.
- Ohjelmakoodi on sama kuin versiossa 1.2.0.

## 1.2.0 – 29.11.2026
- Ikkunat mitoitetaan Full HD -näytölle (pääikkuna 600 × 880 DIP) ja sovitetaan aina näytön työalueeseen sen näytön skaalauksen mukaan. Ennen 2160p-näytöllä 250 %:n skaalauksella ikkunan ylä- ja alareuna jäivät näkymättä.
- Uusi ikkuna avautuu sille näytölle, jolla hiiren osoitin on.
- Pääikkunan koko ja paikka muistetaan. Jos tallennettu näyttö puuttuu tai on pienempi, ikkuna siirretään ja pienennetään näkyviin.
- Kun ikkunan siirtää toiselle näytölle, se pienennetään tarvittaessa mahtumaan.
- Etänäkymä avautuu pääikkunan näytölle, mahtuu sen työalueeseen ja säilyttää kuvasuhteen.

## 1.1.0 – 29.11.2026
- Matalan viiveen kuvavirta: DXGI Desktop Duplication -kaappaus, vain muuttuneet ruutupalat ja kuittauksiin perustuva vuonhallinta.
- Laatu mukautuu yhteyden nopeuteen automaattisesti. Etänäkymässä näkyvät viive, kuvanopeus, kaistankäyttö ja laatu.
- Hiiren liike lähetetään 250 kertaa sekunnissa, ja viimeinen sijainti menee aina perille.
- HDR-näytöillä käytetään GDI-kaappausta (DXGI vääristäisi värit).
- Oletuskuvanopeus on 60 fps.
- Versiot omiksi tiedostoikseen ja rinnakkaisasennus. Ikkunan otsikossa näkyy versio.
- Yhteensopiva 1.0:n kanssa: palvelin käyttää vanhaa kuvavirtaa, jos asiakas ei tue ruutupaloja.

## 1.0.0 – 29.11.2026
- Ensimmäinen versio: virtuaalinäyttö (Parsec VDD), IP-sääntörajaus lähde → kohde, TLS 1.3 ja salasanan haaste–vastaus.
- GDI-kaappaus ja koko kuvan JPEG-virta.
- EQ16-lasityylinen käyttöliittymä.
- Rakennettu uudelleen 1.1.0:n jälkeen alkuperäisestä koodista: lisätty vain versiointi (versiokohtainen asennus ja versio otsikossa).
