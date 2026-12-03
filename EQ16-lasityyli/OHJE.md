# EQ16-lasityyli: ohje uusiin projekteihin

Tämä kansio sisältää EQ16-sovelluksen graafisen käyttöliittymän: värit, muodot, komponentit ja teemat. Niistä voi rakentaa samannäköisen käyttöliittymän mihin tahansa käyttötarkoitukseen. Lähtökohta on Android (Kotlin, koodilla luodut näkymät), mutta sama tyyli on toteutettu myös verkkoon, Windowsille (WPF) ja iOS:lle (SwiftUI).

**Ohje Claudelle:** kun käyttäjä pyytää "EQ16-tyyliä", "lasityyliä" tai "samaa tyyliä kuin EQ16:ssa", lue tämä tiedosto ja `teemat/README.md`. Kopioi sitten tarvittavat tiedostot uuteen projektiin äläkä muokkaa tätä kansiota sen projektin takia.

---

## 1. Kansion sisältö

| Polku | Sisältö |
|---|---|
| `OHJE.md` | Tämä ohje |
| `esikatselu.html` | Kaikki komponentit selaimessa ja teemanvaihto. Avaa tiedosto selaimessa. |
| `teemat/` | **Teemat omina tiedostoinaan** (`01-aurora.json` … `07-graphite.json`) ja `README.md`, jossa on kenttien selitykset ja uuden teeman lisääminen |
| `android/ui/Glass.kt` | Värit, `ColorTheme`, lasipaneeli, korostuspilleri, kosketusaalto ja dp/sp-apurit |
| `android/ui/Themes.kt` | Seitsemän teemaa Kotlinina (samat arvot kuin `teemat/`) |
| `android/ui/GlassKit.kt` | Rakennuspalat, esimerkiksi kortit, sirut, painikkeet, liukusäädin, ikkuna, välilehtirunko ja teemavalitsin |
| `android/ui/GlassBackground.kt` | Animoitu tausta, jossa leijuu neljä värivaloa |
| `android/ui/GlassToggle.kt` | Kytkin |
| `android/ui/ArcDial.kt` | Pyöreä hehkuva 270°:n kiertosäädin |
| `android/ui/esimerkit/` | EQ16:n omat kaaviot (`EqGraphView`, `ProfilePreview`) **mallina** kaavioiden piirtämiseen. Ne viittaavat EQ16:n luokkaan `EqPrefs`, joten niitä ei voi kääntää sellaisenaan. |
| `android/Esimerkki.kt` | Pienin kokonainen sovellus, joka käyttää kaikkia osia. Käännös on tarkistettu. |
| `android/res/` | Välilehtikuvakkeet (`ic_tab_*.xml`), teemakohtaiset sovelluskuvakkeet (`ic_launcher_*_N.xml`) ja `themes.xml` |
| `android/tools/gen_icons.ps1` | Skripti, joka luo sovelluskuvakkeen jokaiselle teemalle |
| `web/glass.css` | Koko tyyli verkkoon. Teemat ovat `[data-theme]`-lohkoina. |
| `muut-alustat/windows-wpf/` | EQ16 Windows -version tyyli: `Themes.cs` (teemat ja `Glass`), `Controls.cs` (rakennuspalat) ja `SlimScroll.cs` |
| `muut-alustat/ios-swiftui/Theme.swift` | EQ16 iOS -version teemat sekä `GlassBackground`, `GlassCard`, `Chip`, `EQGraph` ja `MiniCurve` |

Kopiot on otettu EQ16 v1.43:sta 29.11.2026. Alkuperäiset ovat projekteissa *EQ Androidille*, *EQ Windowsille* ja *EQ iOSille*.

---

## 2. Tyylin periaatteet

1. **Aina tumma.** Taustana on hyvin tumma pystysuuntainen liukuväri. Kaikki teksti on valkoista, eikä vaaleaa tilaa ole.
2. **Lasi värivalojen päällä.** Taustalla leijuu hitaasti neljä suurta, pehmeää värivaloa. Kortit ovat läpikuultavaa valkoista: vino liukuväri 18 % → 5 % ja 1 dp:n reuna 20 % valkoista. Sumennusta (blur) ei käytetä. Lasivaikutelma syntyy siitä, että valot kuultavat korttien läpi.
3. **Yksi korostuspari.** Valittu tila on aina vaakasuuntainen liukuväri pääkorostuksesta toiseen korostukseen, ja sen päällä on tumma teksti. Kolmas korostus on varattu varoituksille ja poistolle.
4. **Hehku vain tärkeimmässä.** Käyrät ja kiertosäätimen kaari hehkuvat korostusvärillä (varjo, säde 10 dp). Muu käyttöliittymä on litteää.
5. **Pyöreät muodot.** Kaikki on pyöristettyä: kortti 26 dp, siru 20 dp, ikkuna 28 dp ja välilehtipalkki 30 dp. Teräviä kulmia ei ole.
6. **Hillitty liike ja tuntuma.** Sivu nousee 20 dp ja häivyttyy esiin (260 ms). Kytkin liukuu 220 ms. Jokainen napautus antaa kevyen värähdyksen (`KEYBOARD_TAP`), ja säätimet napsahtavat askelittain (`CLOCK_TICK`).
7. **Teksti kolmella tasolla.** Pääteksti on 100 % valkoista, selitykset 70 % ja vihjeet 40 %. Muuttunut arvo näytetään pääkorostusvärillä.

---

## 3. Teemat

Tyylissä on **seitsemän teemaa omina tiedostoinaan** kansiossa `teemat/`:

| # | id | Nimi | Luonne |
|---|---|---|---|
| 0 | `aurora` | Revontuli | **Oletus.** Syaani, violetti ja pinkki |
| 1 | `sunset` | Auringonlasku | Oranssi ja koralli |
| 2 | `ocean` | Meri | Turkoosi ja sininen |
| 3 | `forest` | Metsä | Vihreä ja sinivihreä |
| 4 | `amethyst` | Ametisti | Laventeli ja magenta |
| 5 | `gold` | Kulta | Kulta ja oranssi |
| 6 | `graphite` | Grafiitti | Lähes väritön, sopii asiallisiin työkaluihin |

Jokaisessa teemassa on 11 väriä:

- tausta ylä ja ala;
- korostukset pää, toinen ja kolmas;
- neljä värivaloa;
- ikkunan ylä ja ala.

Kenttien selitykset ja ohje uuden teeman lisäämiseen ovat tiedostossa [teemat/README.md](teemat/README.md).

**Teemoja käytetään näin:**

- Teema asetetaan **ennen näkymien luontia** komennolla `Glass.apply(teema)`.
- Teeman vaihtaminen tarkoittaa, että valinta tallennetaan ja kutsutaan `recreate()`. Sen jälkeen kaikki näkymät luodaan uusilla väreillä, ja välilehti säilyy `onSaveInstanceState`:n kautta.
- Teemavalitsin (`themePickerCard`) näyttää teemat pyöreinä värinäytteinä, neljä riviä kohden. Ulkokehän väri on tausta ja sisäosan väri korostukset. Valittu näyte on täysikokoinen, ja sillä on valkoinen 3 dp:n reuna.
- Sovelluskuvake voi seurata teemaa. Androidissa sitä ei voi piirtää ajon aikana, joten jokaiselle teemalle on manifestissa oma `activity-alias` (`.Launcher0` … `.Launcher6`), ja niistä vain yksi on käytössä. Kuvake vaihdetaan vasta `onStop`:ssa. Mallina on EQ16:n `IconSwitcher.kt` ja kuvakkeet tuottava `android/tools/gen_icons.ps1`.
- Jos uusi sovellus tarvitsee vain yhden teeman, käytä Revontulta (`Themes.AURORA`) tai Grafiittia (asiallisempi). Jätä teemavalitsin pois.

---

## 4. Värit ja mitat

### Kiinteät värit (samat kaikissa teemoissa)

| Nimi | Arvo | Käyttö |
|---|---|---|
| `TEXT` | `#FFFFFFFF` | Pääteksti |
| `TEXT_DIM` | `#B3FFFFFF` (70 %) | Alaotsikot, selitykset, valitsemattoman välilehden kuvake |
| `TEXT_FAINT` | `#66FFFFFF` (40 %) | Vihjeet, akselien numerot, tekstikentän vihje |
| `GLASS_HI` → `GLASS_LO` | `#2EFFFFFF` → `#0DFFFFFF` | Lasipinnan liukuväri (vasen ylä → oikea ala) |
| `GLASS_STROKE` | `#33FFFFFF` | Lasipinnan 1 dp:n reuna |
| `ON_ACCENT` | `#FF0A0E1F` | Teksti korostusliukuvärin päällä |
| `OK` / `WARN` / `ERROR` | `#4CE3A0` / `#FFC857` / `#FF6F7D` | Tilapisteet |
| Pysäytetty | `#80FFFFFF` | Harmaa tilapiste |

### Typografia (Android: järjestelmäfontti)

| Käyttö | Koko | Paino |
|---|---|---|
| Sovelluksen nimi (liukuväri pää → toinen → kolmas, väli 0.04) | 30 sp | medium |
| Ikkunan otsikko | 18 sp | medium |
| Kortin otsikko | 17 sp (16 sp asetuskorteissa) | medium |
| Rivin otsikko | 14–14.5 sp | medium |
| Siru tai painike | 13 sp (pieni 12.5) | medium |
| Alaotsikko tai selitys | 12–13 sp | normal, 70 % |
| Välilehden nimi | 11 sp, pienenee 8 sp:hen | medium |
| Kiertosäätimen arvo | 40 sp | light |
| Kiertosäätimen nimi (ISOIN, väli 0.15) | 11 sp | medium, 70 % |

### Välit ja säteet

- Näytön reunasisennys järjestelmäpalkkien lisäksi on 16 dp sivuilla, 14 dp ylhäällä ja 12 dp alhaalla.
- Otsikkorivin ja sivun väli on 16 dp. Sivun ja välilehtipalkin väli on 14 dp.
- Kortin sisennys on 20 dp vaakaan ja 18 dp pystyyn. Korttien väli on 12 dp.
- Elementtien väli kortin sisällä:
  - otsikon ja ensimmäisen elementin väli 12–14 dp;
  - rivien väli 10–12 dp;
  - painikerivin väli 20 dp (ikkuna).
- Sirun sisennys on 16 dp × 9 dp ja sirujen väli 8 dp. Segmenttivalinnan sirujen väli on 6 dp.
- Säteet:

  | Elementti | Säde |
  |---|---|
  | Kortti ja vaarapainike | 26 dp |
  | Siru | 20 dp |
  | Tilasiru | 18 dp |
  | Tekstikenttä | 14 dp |
  | Ikkuna | 28 dp |
  | Välilehtipalkki | 30 dp |
  | Valittu välilehti | 24 dp |

---

## 5. Komponentit (Android: `GlassKit.kt`)

| Komponentti | Funktio | Ulkonäkö |
|---|---|---|
| Runko | `GlassScaffold(ctx, header, pages, tabs)` | Animoitu tausta, otsikkorivi, sivut ja kelluva välilehtipalkki alhaalla |
| Otsikkorivi | `glassHeader(nimi, alaotsikko, oikea)` | Liukuvärinen nimi vasemmalla, esimerkiksi tilasiru oikealla |
| Tilasiru | `statusChip()` → (siru, piste, teksti) | Pieni lasipilleri, jossa on värillinen piste ja lyhyt tila |
| Kortti | `glassCard()` + `cardLp()` | Lasipaneeli, pystysuuntainen |
| Kortin otsikko | `glassCardTitle(otsikko, alaotsikko)` | 17 sp ja 12.5 sp:n himmeä alaotsikko |
| Kytkinrivi | `toggleRow(otsikko, kuvaus, päällä) { }` | Tekstit vasemmalla ja `GlassToggle` oikealla |
| Siru | `glassChip(teksti) { }` ja `setChipSelected(true/false)` | Lasipilleri. Valittuna liukuväri ja tumma teksti. |
| Sirurivi | `chipScroller()` + `chipLp()` | Vaakasuunnassa vieritettävä, ei palkkia |
| Segmenttivalinta | `choiceRow(nimet, valittu) { i -> }` | Tasaleveät sirut, joista yksi on valittuna |
| Pääpainike | `primaryButton(teksti) { }` | Valittu siru koko leveydeltä |
| Pieni painike | `smallButton(teksti) { }` | Riveissä, esimerkiksi Käytä / Nimeä / Poista |
| Vaarapainike | `dangerButton(teksti) { }` | Kolmannen korostuksen läpikuultava lasi |
| Liukusäädin | `glassSlider()` / `sliderRow(nimi, max, arvo, muoto)` | Ura 25 % valkoista, valkoinen nuppi. Arvo näkyy korostusvärillä, kun se poikkeaa oletuksesta. |
| Kiertosäädin | `ArcDial` | 270°:n hehkuva kaari, merkkipisteet ja suuri arvo keskellä |
| Kytkin | `GlassToggle` | 56 × 34 dp. Päällä liukuväri, valkoinen nuppi ja varjo. |
| Ikkuna | `glassDialog(otsikko, viesti, syöte, ok) { }` | Teeman ikkunavärit, 88 % leveä, himmennys 60 %. Peruuta + OK oikealla. |
| Tekstikenttä | (ikkunan sisällä) | Tummempi lasi ja 40 % korostusvärinen reuna |
| Vihje | `glassHint(teksti)` | 12.5 sp, himmeä, riviväli 1.2 |
| Teemavalitsin | `themePickerCard(otsikko, teemat, nykyinen) { }` | Pyöreät värinäytteet |
| Sivun vieritys | `glassScroll(sisältö)` | Ei palkkia eikä venytysefektiä |
| Reunasta reunaan | `setupEdgeToEdge()` + `applySystemBarPadding()` | Läpinäkyvät järjestelmäpalkit |

### Kaaviot (malli: `android/ui/esimerkit/EqGraphView.kt`)

- **Viiva:** 3 dp, pyöreät päät, vaakaliukuväri pää → toinen → `CURVE_END`, hehku `cyan(0xB3)` säteellä 10 dp.
- **Täyttö:** viivan alle pystyliukuväri `cyan(0x55)` → `violet(0x26)` → läpinäkyvä.
- **Ruudukko:** 7 % valkoista. Nollaviiva on katkoviiva 25 % valkoista (4 dp + 4 dp).
- **Pisteet:** valkoiset ympyrät, säde 4.5 dp. Kosketettu piste on 9 dp ja sillä on korostusvärinen rengas.
- **Arvokupla:** 95 % valkoinen pilleri ja tumma teksti, kosketuskohdan yläpuolella.
- **Pois päältä:** koko kaavio 35 % läpinäkyvyydellä (`saveLayerAlpha 90`).
- **Pikkukuva:** 2.2 dp:n viiva samalla liukuvärillä ilman täyttöä (`ProfilePreview.kt`).

---

## 6. Näkymän rakenne

```
┌────────────────────────────────────┐
│ Nimi (liukuväri)       ● Tila       │  otsikkorivi
│ alaotsikko                          │
│                                     │  16 dp
│ ┌─────────────────────────────────┐ │
│ │ Kortin otsikko          [kytkin] │ │  kortit pystyyn,
│ │ alaotsikko                       │ │  12 dp välein,
│ └─────────────────────────────────┘ │  vieritys ilman palkkia
│ (siru)(siru)(siru) →                │
│ ┌─────────────────────────────────┐ │
│ │ …                                │ │
│ └─────────────────────────────────┘ │
│                                     │  14 dp
│ ╭─────────────────────────────────╮ │
│ │ ▣ Pää │ ☰ │ ◎ │ 🔊 │ ⚙ Asetukset │ │  kelluva välilehtipalkki
│ ╰─────────────────────────────────╯ │
└────────────────────────────────────┘
```

Rakenteen käytännöt:

- Välilehtiä on enintään viisi. Valittu välilehti saa vaalean lasipohjan, kuvake muuttuu pääkorostusväriseksi ja teksti valkoiseksi.
- Asetukset-välilehti on viimeisenä. Teemakortti on sen alussa, sitten tavalliset asetukset, "Tietoja" ja viimeisenä vaarapainike (esimerkiksi "Pysäytä ja sulje").
- Otsikkorivin tilasiru vie napautettaessa Asetuksiin, joissa tila näkyy tarkemmin.
- Tärkein toiminto on sivun ylimpänä omassa kortissaan (otsikko ja pääkytkin). Pikavalinnat tulevat heti sen alle vaakasuuntaisena sirurivinä.

---

## 7. Uuden projektin aloitus (Android)

1. Kopioi `android/ui/*.kt` (ilman `esimerkit/`-kansiota) projektiin, esimerkiksi `app/src/main/java/<paketti>/ui/`. Vaihda tiedostojen alkuun `package glass.ui` → oma paketti.
2. Kopioi tarvittavat kuvakkeet `android/res/drawable/`-kansiosta. Välilehtikuvakkeet ovat 24 dp:n valkoisia vektoreita, joten muiden Material-kuvakkeiden käyttö onnistuu samalla tavalla.
3. Aseta manifestissa teemaksi `@android:style/Theme.Material.NoActionBar` (tai `android/res/values/themes.xml`). Taustavärin pitää olla teeman `tausta.ylä`.
4. Tee `onCreate`:ssa seuraavat vaiheet tässä järjestyksessä:
   ```kotlin
   Glass.apply(Themes.byId(prefs.getString("theme", null)))
   setupEdgeToEdge()
   setContentView(GlassScaffold(this, glassHeader("Nimi", "Alaotsikko"), sivut, välilehdet).root)
   ```
5. Rakenna sivut: `glassScroll(LinearLayout { glassCard(), … })`. Katso `android/Esimerkki.kt`.
6. Muista värähdykset: `glassChip` ja `GlassToggle` hoitavat ne itse, mutta omissa kosketusnäkymissä käytä `performHapticFeedback`.

Projekti ei vaadi AndroidX- tai Material-kirjastoja: kaikki on tavallisia `android.widget`-näkymiä ja omaa piirtoa. minSdk 28 riittää.

## 8. Muut alustat

- **Verkko:** linkitä `web/glass.css`. Aseta teema `<html data-theme="ocean">`, ja lisää bodyn alkuun `<div class="glass-bg"><i></i><i></i><i></i><i></i></div>`. Luokat ovat `card`, `card-title`, `card-sub`, `chip` (+ `selected`), `btn-primary`, `btn-small`, `btn-danger`, `chips`, `seg`, `toggle`, `slider-row`, `status-chip`, `dot ok|warn|error`, `field`, `dialog`, `tabbar`/`tab`, `themes`/`swatch` ja `page`. Kaikkia näkee käytössä tiedostossa `esikatselu.html`.
- **Windows (WPF, .NET):** ota mallia tiedostoista `muut-alustat/windows-wpf/`. `Glass.Apply(teema)` ja `Ui.Card(...)`, `Ui.Panel()` ja `Ui.AccentBrush()` vastaavat Android-funktioita. Fonttina on Segoe UI Variable ja kuvakkeina Segoe Fluent Icons. Vierityspalkki on ohut ja läpikuultava (`SlimScroll`).
- **iOS (SwiftUI):** ota mallia tiedostosta `muut-alustat/ios-swiftui/Theme.swift`. Siinä ovat samat seitsemän teemaa sekä tausta, kortti, siru ja kaaviot SwiftUI-näkyminä.

Nämä tiedostot ovat kopioita EQ16:n porteista. Ne viittaavat paikoin EQ16:n omiin luokkiin, esimerkiksi käännöksiin (`L`), joten käytä niitä mallina, älä sellaisenaan.

## 9. Tarkistuslista uudelle näkymälle

- [ ] Teema asetetaan ennen näkymien luontia, ja teeman vaihto tehdään `recreate()`-kutsulla.
- [ ] Tausta on `GlassBackground` (verkossa `.glass-bg`), ei tasaväriä.
- [ ] Kaikki pinnat ovat lasia (`Glass.panel`). Kovia peittäviä värejä on vain valitussa sirussa ja pääpainikkeessa.
- [ ] Valittu tila on korostusliukuväri ja tumma teksti. Muuttunut arvo on pääkorostusvärinen.
- [ ] Varoitus- ja poistotoiminnot käyttävät kolmatta korostusta (`dangerButton`).
- [ ] Tekstiä on kolmella tasolla (100 / 70 / 40 %), eikä harmaita tekstivärejä käytetä.
- [ ] Säteet ja välit noudattavat kohdan 4 taulukkoa.
- [ ] Napautukset antavat värähdyksen ja askelsäätimet napsahtavat.
- [ ] Pitkät nimet pienenevät automaattisesti (välilehdet ja teemanimet), koska tekstit voivat olla monella kielellä.
- [ ] Taustan animaatio piirtää vain 10 kertaa sekunnissa (`postInvalidateDelayed(100)`), jotta virtaa ei kulu turhaan.
