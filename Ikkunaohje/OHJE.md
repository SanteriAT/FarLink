# Lasityylinen WPF-ikkuna FolderLinkin mitoilla

Tämä ohje kertoo, miten Windows-sovellukseen (WPF, .NET) tehdään täsmälleen samannäköinen ikkuna kuin FolderLinkissä. Painopiste on **väleissä**, eli siinä, miten kaukana tekstit ja elementit ovat ikkunan reunasta ja toisistaan. Juuri niissä toteutukset yleensä eroavat.

**Ohje Claudelle:** kun käyttäjä pyytää toiseen projektiin "samannäköistä ikkunaa kuin FolderLinkissä", lue tämä tiedosto kokonaan. Kopioi `koodi/`-kansion tiedostot projektiin ja rakenna ikkuna `GlassWindow`-pohjan päälle. Älä kirjoita mittoja uudelleen käsin. Vertaa lopuksi kuvakaappausta kuviin `viite-*.png` (kohta 8).

Värit, teemat ja tyylin periaatteet ovat EQ16-lasityylin ohjeessa (`../EQ16-lasityyli/OHJE.md`). Tämä ohje täydentää sitä Windows-ikkunan mitoilla.

---

## 1. Kansion sisältö

| Polku | Sisältö |
|---|---|
| `OHJE.md` | Tämä ohje |
| `viite-paaikkuna.png`, `viite-dialogi.png`, `viite-asetukset.png` | Kuvakaappaukset oikeasta lopputuloksesta (250 % näytön skaalaus, 1 DIP = 2,5 px) |
| `koodi/Themes.cs` | Seitsemän teemaa ja `Glass`-värit |
| `koodi/Controls.cs` | Rakennuspalat: `Ui`-apurit, `Chip`, `Toggle`, `ProgressLine`, `GlassBackground`, `StatusChip` |
| `koodi/Shell.cs` | Ikkunarunko: oma otsikkorivi, tumma reuna, pyöreät kulmat, ikkunapainikkeet, sovelluksen nimi |
| `koodi/SlimScroll.cs` | Ohut läpikuultava vierityspalkki |
| `koodi/GlassWindow.cs` | **Valmis pääikkunan pohja**: otsikkorivi, sivu, välilehtipalkki ja dialogi oikeilla mitoilla |
| `koodi/Esimerkki.cs` | Esimerkkisovellus, jossa kaikki rakennuspalat ovat käytössä. Siitä on otettu viitekuvat. |
| `koodi/GlobalUsings.cs` | Tarvitaan vain, jos projektissa ei ole `ImplicitUsings`-asetusta |

Koodi on FolderLink 0.2.0:n käyttöliittymä (`../FolderLink/UI/`), ja nimiavaruudeksi on vaihdettu `Lasi.UI`. Käännös on tarkistettu .NET 11:llä.

---

## 2. Nopein tapa

1. Kopioi `koodi/*.cs` projektiin. Vaihda tarvittaessa nimiavaruus `Lasi.UI` → oma.
2. Projektitiedostoon tarvitaan `<UseWPF>true</UseWPF>` ja `<TargetFramework>net8.0-windows</TargetFramework>` tai uudempi. `OpenFolderDialog` vaatii .NET 8:n.
3. Lisää manifestiin `PerMonitorV2`-DPI (ks. FolderLinkin `app.manifest`).
4. Aseta ennen ikkunan luontia teema ja kuvake:
   ```csharp
   Glass.Apply(asetukset.Teema);   // 0 = Revontuli
   Shell.AppIcon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/App.ico"));
   ```
5. Peri pääikkuna `GlassWindow`-luokasta ja toteuta sivut:
   ```csharp
   public sealed class Paaikkuna : GlassWindow
   {
       public Paaikkuna() : base("Sovellus", "Alaotsikko", (Ui.GSync, "Etusivu"), (Ui.GSettings, "Asetukset")) { }

       protected override UIElement BuildPage(int i)
       {
           var page = Page();                       // 900 leveä, keskitetty, tila vierityspalkille
           page.Children.Add(Ui.Card(Ui.Title("Otsikko", "Selitys")));
           return page;
       }
   }
   ```
6. Kaikki sisältö tehdään apureilla: `Ui.Card`, `Ui.Title`, `Ui.ToggleRow`, `Ui.Chip`, `Ui.Primary`, `Ui.Danger`, `Ui.Field`, `SectionHeading`, `Separator`, `OpenDialog`. Mallit ovat tiedostossa `Esimerkki.cs`.

Jos toisessa projektissa on jo oma ikkunatoteutus, korjaa se kohtien 3–6 mittojen mukaiseksi ja käy läpi kohdan 7 sudenkuopat.

---

## 3. Ikkunan perusasetukset

Nämä ratkaisevat, näyttääkö ikkuna "omalta" vai Windowsin oletusikkunalta, jonka päälle on maalattu.

| Asetus | Arvo | Miksi |
|---|---|---|
| Koko | 1040 × 780, vähintään 760 × 580 | Kortit ja välilehtipalkki mahtuvat ilman vieritystä |
| `WindowChrome.CaptionHeight` | 70 | Koko otsikkorivi (nimi + alaotsikko) on vedettävä alue |
| `ResizeBorderThickness` | 6 | Reunasta voi muuttaa kokoa |
| `GlassFrameThickness` / `CornerRadius` | 0 / 0 | Ei Windowsin omaa kehystä. Kulmat pyöristää DWM. |
| `UseAeroCaptionButtons` | false | Omat ikkunapainikkeet |
| DWM 20 (tumma tila) | 1 | Tumma järjestelmäreuna ja varjo |
| DWM 33 (kulmat) | 2 = pyöreä | Windows 11 -kulmat |
| DWM 34 (reunan väri) | `0xFFFFFFFE` (ei väriä) | Ei vaaleaa tai korostusväristä 1 px:n reunaa |
| `UseLayoutRounding` | true | Viivat ja reunat osuvat pikseleihin eivätkä sumene |
| `TextFormattingMode` | Ideal | Tekstin leveys pysyy samana kaikilla skaalauksilla |
| Taustaväri ennen piirtoa | teeman `BgTop` | Ei valkoista välähdystä avattaessa |
| Suurennettuna | juuren marginaali 7 | WindowChrome työntää suurennetun ikkunan reunat näytön ulkopuolelle |

Kaikki nämä tekee `Shell.Prepare(ikkuna, 70)` ja `Shell.Root(...)`.

Otsikkorivin alueella (ylimmät 70 px) jokainen napsautettava elementti tarvitsee `WindowChrome.IsHitTestVisibleInChrome = true`, muuten napsautus vain raahaa ikkunaa. Apurina on `.Clickable()`.

---

## 4. Ikkunan välit

Kaikki luvut ovat WPF:n laiteriippumattomia yksiköitä (DIP). Viitekuvat on otettu 250 %:n skaalauksella, joten niissä 1 DIP = 2,5 näytön pikseliä.

```
 ← 30 →                                                         ← 20 →
┌──────────────────────────────────────────────────────────────────────┐
│ ↑16+6                                                  ↑10   ─ ▢ ✕  │← 12
│ Sovellus (30, gradientti)                   ● Valmis ←14→            │
│ Alaotsikko (13, 70 %)                                                │
│                       ↕ 20                                           │
│ ┌──────────────────────────────────────────────────────────┐ ←12→ ┃ │  ┃ = vierityspalkki 6
│ │ ↕18  ← 22 → Kortin otsikko (17)              [kytkin] ←22→│      ┃ │
│ │            Selitys (12.5, 70 %)  ↕3                       │        │
│ │            ↕16                                            │        │
│ │            [ ═══════ Pääpainike (14) ═══════ ]            │        │
│ │ ↕18                                                       │        │
│ └──────────────────────────────────────────────────────────┘        │
│   ↕6  ← 8 → Osion otsikko (14, 70 %)              (+ Lisää)          │
│   ↕12                                                                │
│ ┌──────────────────────────────────────────────────────────┐        │
│ │ …                                                         │        │
│ └──────────────────────────────────────────────────────────┘  ↕12   │
│                       ↕ 14                                           │
│              ╭──────────────────────────────────────╮                │
│              │ (▣ Etusivu)  ◷ Historia  ⚙ Asetukset │  välilehdet   │
│              ╰──────────────────────────────────────╯                │
│                       ↕ 16                                           │
└──────────────────────────────────────────────────────────────────────┘
```

| Kohta | Mitta | Koodissa |
|---|---|---|
| Ikkunan sisennys | vasen **30**, ylä **16**, oikea **20**, ala **16** | `GlassWindow.WindowPadding` |
| Sovelluksen nimi ylhäältä | 16 + 6 = **22** | `AppTitle(...).M(0, 6, 0, 0)` |
| Ikkunapainikkeet | **10** yläreunasta, **12** oikeasta reunasta | `caption.Margin = (0, -6, -8, 0)` |
| Tilasiru | 6 ylhäältä otsikkorivin sisällä, **14** ikkunapainikkeisiin | `Status.Margin = (0, 6, 14, 0)` |
| Otsikkorivi → sivu | **20** | `PageMargin.Top` |
| Sivu → välilehtipalkki | **14** | `PageMargin.Bottom` |
| Välilehtipalkki → alareuna | **16** | `WindowPadding.Bottom` |
| Sivun leveys | enintään **900**, keskitetty | `PageMaxWidth` |
| Kortin oikea reuna | 20 + 12 = **32** ikkunan reunasta. Vierityspalkki (6) on tässä välissä eikä peitä kortteja. | `PageInner.Right = 12` |
| Sivun alavara | **8** (viimeinen kortti ei osu reunaan) | `PageInner.Bottom` |

**Kohdistus vasempaan reunaan** (tämä on se, mikä saa ikkunan näyttämään siistiltä):

| Elementti | Etäisyys ikkunan vasemmasta reunasta |
|---|---|
| Sovelluksen nimi, korttien reuna | **30** |
| Osion otsikko korttien välissä | **38** (30 + 8): hieman sisennetty, ei kortin tekstin linjassa |
| Kortin sisällä oleva teksti | **53** (30 + 1 reuna + 22 sisennys) |
| Dialogin teksti | dialogin reunasta 1 + 28 |

---

## 5. Kortit ja sisältö

### Kortti

| Ominaisuus | Arvo |
|---|---|
| Säde | **26** |
| Sisennys | **22** vaakaan, **18** pystyyn |
| Korttien väli | **12** (`Margin.Bottom`) |
| Pinta | vino liukuväri, valkoinen 18 % → 5 % (`0x2E` → `0x0D`) |
| Reuna | 1 px, valkoinen 20 % (`0x33`) |

### Pystysuuntaiset välit kortin sisällä

| Mistä → mihin | Väli |
|---|---|
| Otsikko → alaotsikko | **3** |
| Otsikkorivi → seuraava sisältö (tietorivit, kytkinryhmä) | **16** |
| Otsikkorivi → pääpainike | **16** |
| Tietorivi → tietorivi | **5** |
| Tietorivit → tilarivi | **14** |
| Tilarivi → edistymispalkki | **10** |
| Sisältö → painikerivi | **16** |
| Erotinviiva | 1 px, valkoinen 9 % (`0x17`), **14** yllä ja alla |
| Vihjeteksti otsikon alla | **12** (seuraava vihje 8) |

### Vaakasuuntaiset välit

| Kohta | Väli |
|---|---|
| Teksti → oikealla oleva kytkin tai painike | **16** (`Ui.Split`) |
| Painikkeet rivissä | **8** |
| Kenttä → "Selaa…"-painike | **8** |
| Tilapiste → teksti | **9** (tilasirussa 8) |
| Kuvake → teksti painikkeessa | **8** |
| Kuvake → teksti välilehdessä | **9** |
| Kuvakeruutu (42 × 42, säde 15) → otsikko | **14** |
| Tietorivin otsikkosarake ("Lähde", "Kohde") | **64** leveä |

### Typografia

| Käyttö | Fontti | Koko | Paino | Väri |
|---|---|---|---|---|
| Sovelluksen nimi | Segoe UI Variable **Display** | 30 | SemiBold | liukuväri pää → toinen (55 %) → kolmas korostus |
| Alaotsikko nimen alla | Segoe UI Variable Text | 13 | normaali | 70 % |
| Dialogin otsikko | Text | 18 | SemiBold | 100 % |
| Kortin otsikko | Text | 17 | SemiBold | 100 % |
| Rivin otsikko (kytkinrivi, historia) | Text | 14.5 | SemiBold | 100 % |
| Osion otsikko | Text | 14 | SemiBold | 70 % |
| Pääpainike / vaarapainike | Text | 14 / 14.5 | SemiBold | tumma `#0A0E1F` / 100 % |
| Siru, välilehti | Text | 13 | SemiBold | 100 % / 70 % |
| Tekstikenttä, polku | Text | 13.5 / 13 | normaali | 100 % / 70 % |
| Selitys, tila, vihje | Text | 12.5 | normaali | 70 %, vihjeessä riviväli 18 |
| Kentän otsikko | Text | 12.5 | SemiBold | 70 % |
| Pieni nimike, aikaleima | Text | 12 | SemiBold / normaali | 40 % |
| Kuvakkeet | Segoe Fluent Icons | 13–15 (ikkunapainikkeet 10.5) | | |

Harmaita värejä ei käytetä. Kaikki teksti on valkoista 100, 70 tai 40 %:n peittävyydellä.

---

## 6. Komponenttien mitat

| Komponentti | Mitat |
|---|---|
| Siru / painike | säde **20**, sisennys **16 × 9**, reuna 1 px |
| Pääpainike | koko leveys, sisennys **16 × 12**, korostusliukuväri (85 %), tumma teksti |
| Vaarapainike | säde **26**, sisennys **16 × 15**, kolmas korostus 25 % → 10 %, reuna 40 % |
| Kytkin | **56 × 34**, nuppi 26, sisennys 4, liuku 220 ms |
| Tekstikenttä | säde **14**, sisennys **12 × 9**, tausta musta 25 %, reuna pääkorostus 40 % (fokuksessa 80 %) |
| Tilasiru | säde **18**, sisennys **14 × 7**, piste 8 |
| Ikkunapainike | **44 × 34**, säde 12, väli 2; hover 12 % valkoista, sulje: kolmas korostus 55 % |
| Välilehtipalkki | säde **30**, sisennys **6**, keskitetty |
| Välilehti | säde **24**, sisennys **22 × 10**, väli 4; valittuna lasi 25 % → 13 % ja reuna 15 %, kuvake pääkorostus |
| Edistymispalkki | korkeus 5, ura 12 % valkoista |
| Vierityspalkki | leveys 6, peukalo 25 % valkoista, säde 3, ei uraa |
| Dialogi | himmennys musta **60 %**, säde **28**, sisennys **28 / 24 / 28 / 22**, enintään **620** leveä, vähintään **40** ikkunan reunoista |
| Dialogin sisältö | otsikko → sisältö **16**, kentän otsikko → kenttä **6**, kenttä → seuraava otsikko **14**, sisältö → painikkeet **22**, painikkeet oikealla 8 välein ja vähintään 96 leveitä |

### Liike

| Mikä | Miten |
|---|---|
| Sivun vaihto | nousee 20 ja häivyttyy esiin, 260 ms, CubicEase Out |
| Dialogi | himmennys 160 ms, paneeli nousee 14, 220 ms |
| Tausta | 4 värivaloa, piirto 10 kertaa sekunnissa, pysähtyy kun ikkuna on pienennetty |

---

## 7. Sudenkuopat (miksi toinen toteutus näyttää huonommalta)

1. **Sisennykset kortin sisällä, ei ikkunassa.** Jos teksti on liian lähellä reunaa, syy on yleensä se, että kortille on annettu vain `Margin` eikä `Padding` (22 × 18).
2. **Eri välit eri paikoissa.** Käytä vain tämän ohjeen lukuja: 3, 5, 6, 8, 12, 14, 16, 18, 20, 22. Älä keksi uusia, kuten 10, 15 tai 25, ellei taulukko niin sano.
3. **Vierityspalkki peittää kortit.** Sivulla pitää olla 12:n oikea marginaali (`PageInner`), ja palkin pitää olla `SlimScroll` (6 px). Windowsin oletuspalkki on 17 px leveä ja vaalea.
4. **Sivu venyy leveäksi.** Ilman `MaxWidth = 900` kortit venyvät suurennetussa ikkunassa koko näytön levyisiksi, ja rivit ovat liian pitkiä lukea.
5. **Kaikki tekstit samaa kokoa.** Hierarkia syntyy koosta *ja* peittävyydestä: otsikko 17/100 %, selitys 12.5/70 %, nimike 12/40 %.
6. **Väärä fontti.** Pelkkä "Segoe UI" on leveämpi ja vanhempi. Käytä "Segoe UI Variable Text" ja nimessä "Segoe UI Variable Display".
7. **Sumeat reunat.** Ilman `UseLayoutRounding = true` 1 px:n lasireunat näyttävät murtolukuskaalauksella (125 %, 150 %) sumeilta tai paksuilta.
8. **Windowsin kehys näkyy.** Jos ikkunassa näkyy vaalea yläreuna tai korostusvärinen kehys, DWM-määritykset 20, 33 ja 34 puuttuvat, tai `GlassFrameThickness` ei ole 0.
9. **Suurennettu ikkuna leikkautuu.** WindowChromen kanssa suurennetun ikkunan sisältö menee 7 px näytön ulkopuolelle, joten juureen tarvitaan marginaali 7 suurennettuna.
10. **Napsautukset eivät toimi ylhäällä.** Otsikkorivin elementit tarvitsevat `IsHitTestVisibleInChrome`-asetuksen (`.Clickable()`).
11. **Elementit eivät ole linjassa.** Kytkimet ja painikkeet keskitetään pystysuunnassa tekstiryhmään (`Ui.Split` tekee sen). Painikerivit alkavat kortin sisennyksestä eivätkä ole keskitettyjä.
12. **Dialogi omana ikkunanaan.** Käytä ikkunan sisäistä dialogikerrosta (`OpenDialog`), älä Windowsin `MessageBox`:ia tai uutta `Window`-ikkunaa.

---

## 8. Tarkistus

1. Käynnistä sovellus ja ota kuvakaappaus samalla ikkunan koolla (1040 × 780 DIP).
2. Vertaa kuvaan `viite-paaikkuna.png`. Kuvat on otettu 250 %:n skaalauksella, joten 30 DIP = 75 px. Tarkista erityisesti:
   - [ ] nimi ja kortit alkavat samasta vasemmasta linjasta (30);
   - [ ] kortin teksti on 22 kortin reunasta, ja yläsisennys on 18;
   - [ ] korttien väli on 12 ja otsikkorivin ja ensimmäisen kortin väli 20;
   - [ ] osion otsikko on hieman sisennetty (38) ja sen oikean reunan painike on korttien oikeassa linjassa;
   - [ ] välilehtipalkki on keskellä, 14 sivun alapuolella ja 16 ikkunan alareunasta;
   - [ ] ikkunapainikkeet ovat 10 ylhäältä ja 12 oikealta, eikä Windowsin omaa otsikkoriviä tai reunaa näy;
   - [ ] vierityspalkki on ohut eikä koske kortteihin.
3. Avaa dialogi ja vertaa kuvaan `viite-dialogi.png`. Vertaa asetussivua kuvaan `viite-asetukset.png`.
4. Kokeile suurennusta. Sivun pitää pysyä 900:n levyisenä keskellä, eikä reunoja saa leikkautua.
5. Kokeile skaalauksia 100 % ja 150 %. Välien pitää pysyä suhteessa samoina, eivätkä reunat saa sumentua.
