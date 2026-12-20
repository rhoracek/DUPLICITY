# Duplicity – hledání duplicitních souborů (Windows 10/11)

Samostatná aplikace **Duplicity.exe** (73 kB). Nic se neinstaluje, stačí .NET Framework 4.8,
který je součástí Windows 10 a 11.

## Spuštění
Zkopírujte `Duplicity.exe` kamkoli do Windows (např. na Plochu) a spusťte ho dvojklikem.
Spouštějte ji **bez práv správce**, jinak Windows skryje namapované síťové disky (Z:\).

## Postup
**1 Kde hledat**
- **+ Složka…**: výběr jedné nebo více složek, včetně položky *Síť*.
- **+ Síťová cesta…**: `\\NAS\Fotky`, `\\192.168.1.10\sdileni`. Pokud NAS chce heslo,
  zaškrtněte přihlášení jiným účtem.
- **+ Všechny disky**: přidá místní disky, výměnné disky a namapované síťové disky.
- Složky můžete do seznamu i přetáhnout z Průzkumníka.

**2 Jak porovnávat**
- Vždy se porovnává **velikost** a **obsah** (kontrolní součet SHA-256). Dva soubory se stejným
  názvem a velikostí, ale jiným obsahem, se tedy za duplicitu nepovažují.
- **Stejné datum změny** je volitelné. Ve výchozím stavu je vypnuté, aby se našly i kopie
  s jiným datem a dalo se určit, která kopie je starší.
- Kvůli rychlosti v síti se celý obsah souboru čte jen u kandidátů, kteří mají stejnou velikost
  i stejný začátek.

**3 Výsledky**
- Po dokončení hledání se zobrazí nabídka: **Smazat starší kopie**, **Přejmenovat starší kopie**
  nebo **Nejdřív si výsledky prohlédnu**. Nejnovější soubor v každé skupině vždy zůstane beze změny.
- Při přejmenování se k názvu přidá číslo duplicity: `foto.jpg` → `foto (duplicita 1).jpg`.
- Při mazání jdou místní soubory do Koše. **Soubory na síti se smažou trvale**, protože síťová
  sdílení Koš nemají. Aplikace na to před smazáním upozorní.
- Výběr můžete upravit ručně: zaškrtávátka, mezerník pro vybrané řádky, tlačítka
  *Starší kopie / Vše ve složce vybraného / Nic*. Aplikace nedovolí smazat všechny kopie ve skupině.
- Dvojklikem na řádek otevřete umístění souboru. Pravé tlačítko nabídne otevření souboru
  a kopírování cesty. **Export CSV** se otevře v Excelu.
- Koše a systémové složky (`$RECYCLE.BIN`, Synology `#recycle` a `@eaDir`, QNAP `@Recycle`)
  se přeskakují. Nepřístupné složky najdete pod tlačítkem **Nepřístupné**.

## Otevření s předvybranými složkami
```
Duplicity.exe "D:\Foto" "\\NAS\Fotky" /scan
```
Parametr `/scan` spustí hledání hned po otevření.

## Nové sestavení ze zdrojů
Spusťte `build.cmd`. Použije kompilátor C#, který je součástí Windows.
Zdrojové soubory jsou ve složce `src` a ikona se generuje skriptem `src\make-icon.ps1`.
