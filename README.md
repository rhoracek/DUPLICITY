<p align="center">
  <img src="docs/icon.png" width="96" alt="Ikona aplikace Duplicity">
</p>

<h1 align="center">Duplicity</h1>

<p align="center">
  <b>Hledání duplicitních souborů ve Windows 10 a 11 – na místních discích, síťových discích i na NAS.</b><br>
  Porovnává velikost i obsah souborů, starší kopie umí smazat nebo přejmenovat.
</p>

<p align="center">
  <a href="https://github.com/rhoracek/DUPLICITY/raw/main/Duplicity.exe"><b>⬇ Stáhnout Duplicity.exe</b></a>
  &nbsp;·&nbsp; 77 kB &nbsp;·&nbsp; bez instalace &nbsp;·&nbsp; česky
</p>

---

## Obsah
- [Funkce](#funkce)
- [Požadavky](#požadavky)
- [Instalace a spuštění](#instalace-a-spuštění)
- [Jak aplikaci používat](#jak-aplikaci-používat)
- [Jak se pozná duplicita](#jak-se-pozná-duplicita)
- [Bezpečnost vašich souborů](#bezpečnost-vašich-souborů)
- [Spuštění z příkazové řádky](#spuštění-z-příkazové-řádky)
- [Časté otázky](#časté-otázky)
- [Sestavení ze zdrojových kódů](#sestavení-ze-zdrojových-kódů)
- [Struktura projektu](#struktura-projektu)

## Funkce

| | |
|---|---|
| **Místní i síťová umístění** | Místní disky, USB disky, namapované síťové disky (`Z:\`) i síťové cesty `\\server\sdílení`. |
| **Přihlášení k NAS** | Pokud sdílená složka vyžaduje heslo, přihlásíte se přímo v aplikaci jiným účtem. |
| **Porovnání obsahu** | Duplicitou je jen soubor se stejnou velikostí **a** stejným obsahem (SHA-256). Na názvu nezáleží. |
| **Volitelně i datum** | Můžete vyžadovat i shodné datum změny. |
| **Ochrana systému** | Složky Windows, Program Files, ProgramData a AppData se ve výchozím stavu přeskakují. Před smazáním souborů z nich aplikace zvlášť varuje. |
| **Rychlé i přes síť** | Celý obsah se čte jen u souborů, které mají stejnou velikost i stejný začátek. |
| **Smazat starší kopie** | Místní soubory jdou do Koše. V každé skupině zůstane nejnovější soubor. |
| **Přejmenovat starší kopie** | K názvu se přidá číslo duplicity: `foto.jpg` → `foto (duplicita 1).jpg`. |
| **Ruční výběr** | Zaškrtávání, hromadné označení starších kopií nebo celé složky, mezerník pro vybrané řádky. |
| **Export do CSV** | Seznam duplicit pro Excel (oddělovač středník, české znaky). |
| **Bez instalace** | Jediný soubor `.exe`, nic nezapisuje do registru. |

## Požadavky

- Windows 10 nebo Windows 11
- .NET Framework 4.8. Je součástí Windows 11 i aktuálních Windows 10, takže obvykle není potřeba nic instalovat. Starší Windows 10 ho doinstalují přes Windows Update.

## Instalace a spuštění

1. Stáhněte [**Duplicity.exe**](https://github.com/rhoracek/DUPLICITY/raw/main/Duplicity.exe).
2. Uložte ho kamkoli, například na Plochu nebo do `C:\Programy\Duplicity`.
3. Spusťte ho dvojklikem.

> [!NOTE]
> Aplikace není digitálně podepsaná, takže ji Windows SmartScreen může při prvním spuštění zastavit.
> Klikněte na **Další informace** a pak na **Přesto spustit**.

> [!TIP]
> Aplikaci spouštějte **bez práv správce**. Při spuštění jako správce Windows skryje namapované
> síťové disky (`Z:\` apod.). V tom případě použijte síťovou cestu `\\server\sdílení`.

## Jak aplikaci používat

Okno je rozdělené do tří kroků.

### 1 · Kde hledat

| Tlačítko | Co dělá |
|---|---|
| **+ Složka…** | Otevře výběr složek Windows. Můžete vybrat víc složek najednou, i ze sítě (položka *Síť*). |
| **+ Síťová cesta…** | Zadáte cestu, např. `\\NAS\Fotky` nebo `\\192.168.1.10\sdileni\Dokumenty`. Pokud NAS chce heslo, zaškrtněte **Přihlásit se jiným účtem**. |
| **+ Všechny disky** | Přidá všechny připojené místní, výměnné a namapované síťové disky. |
| **Odebrat** | Odebere vybrané položky (funguje i klávesa Delete). |

Složky můžete do seznamu také přetáhnout z Průzkumníka.

### 2 · Jak porovnávat

- **Stejná velikost** a **stejný obsah** se porovnávají vždy.
- **Stejné datum změny** je volitelné:
  - *vypnuto (doporučeno)* – najdou se i kopie s jiným datem, takže lze určit, která je starší,
  - *zapnuto* – duplicitou je jen soubor se shodným datem (s tolerancí 2 s kvůli FAT a NAS).
- **Ignorovat soubory menší než** – ve výchozím stavu 1 kB, aby výsledky nezahltily drobné soubory.
- **Přeskočit systémové složky** – ve výchozím stavu zapnuto. Vynechá `Windows`, `Program Files`, `Program Files (x86)`, `ProgramData` a další systémové složky v kořeni disku a složku `AppData` kdekoli. Duplicity v nich jsou záměrné a jejich smazání může poškodit programy nebo Windows.
- **Vynechat soubory** – masky oddělené středníkem, ve výchozím stavu `Thumbs.db; desktop.ini; *.tmp; ~$*`.

Klikněte na **Hledat duplicity**. Průběh je vidět dole ve stavovém řádku a hledání můžete kdykoli zastavit.

### 3 · Výsledky

Po dokončení hledání aplikace nabídne, co se staršími kopiemi udělat:

| Volba | Výsledek |
|---|---|
| **Smazat starší kopie** | Místní soubory jdou do Koše, soubory na síti se smažou trvale. |
| **Přejmenovat starší kopie** | K názvu se přidá číslo duplicity. Nic se nesmaže. |
| **Nejdřív si výsledky prohlédnu** | Nic se nezmění. Starší kopie zůstanou v seznamu označené. |

V seznamu jsou soubory seskupené. Skupiny jsou seřazené podle toho, kolik místa zbytečně zabírají,
a v každé skupině jsou soubory od nejstaršího po nejnovější. Ve sloupci **Stav** je vidět,
který soubor je *Nejnovější – ponechat*, který je *Starší kopie* a který už byl *Přejmenován*.

Ovládání seznamu:

- **Označit:** *Starší kopie* · *Vše ve složce vybraného* · *Nic*
- **Označené:** *Smazat…* · *Přejmenovat – přidat číslo…*
- **Mezerník** označí nebo odznačí všechny vybrané řádky
- **Dvojklik** otevře umístění souboru v Průzkumníku
- **Pravé tlačítko:** Otevřít soubor · Otevřít umístění · Kopírovat cestu
- **Export CSV…** uloží seznam pro Excel
- **Nepřístupné (N)** zobrazí složky a soubory, které nešlo přečíst (například kvůli chybějícím oprávněním)

Horní karty průběžně ukazují počet skupin, počet starších kopií, kolik místa lze uvolnit a kolik souborů je označeno.

## Jak se pozná duplicita

Porovnání probíhá ve třech krocích. Každý krok vyřadí soubory, které duplicitou být nemohou,
a další krok se tak týká jen menšího počtu souborů:

```
 všechny soubory
      │  1. stejná velikost (a volitelně datum)     – čte se jen výpis složky, ne obsah
      ▼
 kandidáti
      │  2. SHA-256 prvních 64 kB                    – vyřadí většinu falešných shod
      ▼
 silní kandidáti
      │  3. SHA-256 celého souboru                   – jistota, že obsah je shodný
      ▼
 skupiny duplicit
```

Díky tomu je hledání rychlé i na pomalé síti: celý obsah se čte jen u souborů, které jsou
velmi pravděpodobně shodné.

Při procházení se přeskakují:

- koše a systémové složky: `$RECYCLE.BIN`, `System Volume Information`, Synology `#recycle`, `#snapshot` a `@eaDir`, QNAP `@Recycle` a `@Recently-Snapshot`,
- symbolické odkazy a junctiony, aby se hledání nezacyklilo,
- složky, které se v seznamu překrývají (například `D:\` a `D:\Foto`). Ty se projdou jen jednou.

## Bezpečnost vašich souborů

- **Bez potvrzení se nic nesmaže ani nepřejmenuje.**
- **Systémové složky jsou chráněné.** Ve výchozím stavu se vůbec neprohledávají. Pokud jsou mezi označenými soubory i soubory ze systémových složek, aplikace nabídne jejich odznačení.
- **V každé skupině vždy zůstane alespoň jedna kopie.** Pokud jsou ve skupině označené všechny soubory, aplikace akci odmítne.
- **Místní soubory jdou do Koše**, odkud je lze obnovit.
- **Soubory na síťových discích se mažou trvale**, protože síťová sdílení Koš Windows nemají. Aplikace na to před smazáním zvlášť upozorní. Některé NAS (například Synology) mají vlastní koš `#recycle`, pokud je zapnutý.
- **Přejmenování nikdy nepřepíše existující soubor.** Pokud už `foto (duplicita 1).jpg` existuje, použije se další volné číslo.
- Heslo pro přihlášení k NAS se nikam neukládá. Připojení platí do odhlášení z Windows.

## Spuštění z příkazové řádky

Aplikaci lze otevřít s předvybranými složkami a nechat ji rovnou hledat:

```bat
Duplicity.exe "D:\Foto" "\\NAS\Fotky" /scan
```

| Parametr | Význam |
|---|---|
| `"cesta"` | Složka, která se přidá do seznamu. Parametr lze zadat vícekrát. |
| `/scan` | Spustí hledání hned po otevření okna. |

Takto si můžete udělat zástupce na ploše pro složky, které kontrolujete pravidelně.

## Časté otázky

**Najde aplikace i stejné fotky s jiným názvem?**
Ano. Porovnává se obsah, ne název.

**Najde i podobné fotky (jiné rozlišení, oříznutí)?**
Ne. Hledají se jen soubory, které jsou bajt po bajtu shodné.

**Proč nevidím svůj síťový disk `Z:\`?**
Aplikace je nejspíš spuštěná jako správce. Spusťte ji normálně, nebo přidejte cestu `\\server\sdílení`.

**Hledání na NAS trvá dlouho.**
Nejvíc času zabere čtení obsahu velkých souborů po síti. Pomůže zvýšit hodnotu *Ignorovat soubory menší než*,
nebo hledat jen v konkrétních složkách.

**Které soubory se považují za „starší“?**
Rozhoduje datum poslední změny. Nejnovější soubor ve skupině se vždy ponechá.

**Můžu smazání vrátit?**
U místních souborů ano, najdete je v Koši. U souborů na síti jen tehdy, pokud má NAS zapnutý vlastní koš.

## Sestavení ze zdrojových kódů

Není potřeba Visual Studio ani .NET SDK. Stačí kompilátor C#, který je součástí Windows.

```bat
git clone https://github.com/rhoracek/DUPLICITY.git
cd DUPLICITY
build.cmd
```

Výsledkem je `Duplicity.exe` ve složce repozitáře. Ikonu lze znovu vygenerovat skriptem:

```bat
powershell -ExecutionPolicy Bypass -File src\make-icon.ps1
```

Technické poznámky:
- C# 5, WinForms, .NET Framework 4.8 (`csc.exe` z `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`)
- Hledání běží ve vlákně na pozadí, takže okno během něj reaguje.
- Manifest aplikace zapíná podporu vysokého DPI a dlouhých cest (delších než 260 znaků) a vynucuje spuštění bez práv správce (`asInvoker`).
- K mazání do Koše se používá `Microsoft.VisualBasic.FileIO.FileSystem`, k přihlášení k NAS funkce `WNetAddConnection2`.
- Výběr složek používá moderní dialog Windows (`IFileOpenDialog`). Pokud není k dispozici, použije se klasický `FolderBrowserDialog`.

## Struktura projektu

```
DUPLICITY/
├── Duplicity.exe        zkompilovaná aplikace
├── build.cmd            sestavení ze zdrojů
├── docs/icon.png        ikona pro README
└── src/
    ├── Core.cs          hledání duplicit, hashování, mazání, přejmenování, export CSV, přihlášení k NAS
    ├── MainForm.cs      hlavní okno (kroky 1–3, seznam výsledků, akce)
    ├── Dialogs.cs       nabídka po hledání, dialog síťové cesty, výběr složek, vstupní bod
    ├── app.manifest     DPI, dlouhé cesty, spuštění bez práv správce
    ├── app.ico          ikona aplikace
    └── make-icon.ps1    generátor ikony
```
