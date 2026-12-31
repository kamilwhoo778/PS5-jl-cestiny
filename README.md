# BatmanCZ: čeština do Batman: Arkham Knight pre PS4 (CUSA00135)

Nástroj vezme dump tvojej hry a vloží do neho český preklad od tímu
[Lokalizace.net](https://lokalizace.net/localizations/batman-akham-knight).
Na konci postaví balík PKG, ktorý nainštaluješ na PS5 s jailbreakom.

Dump ostáva u teba na disku. Na GitHub nejde nič z hry ani z prekladu.
Preklad si nástroj stiahne sám z lokalizace.net. Je len na osobné použitie.

## Postup

Celý návod krok za krokom až po hranie: [NAVOD.md](NAVOD.md).

Skrátene:

1. Dumpni Batmana z konzoly aj s posledným updatom (napr. ItemzFlow).
2. Dump skopíruj na PC. Na disku treba ešte raz toľko miesta (asi 50 GB).
3. Stiahni `BatmanCZ-win-x64.zip` z [Releases](../../releases/latest) a rozbaľ ho.
4. Pretiahni priečinok s dumpom na `SPUSTI.bat`.
5. Počkaj. PKG trvá dlho.
6. Výsledok je vedľa dumpu v priečinku `<dump>-CZ`:
   - `pkg\*.pkg` je hra s češtinou,
   - `subory\` sú len zmenené súbory,
   - `report.txt` hovorí, čo sa podarilo.
7. Pôvodnú hru na PS5 odinštaluj (uložené pozície ostanú) a nainštaluj nový PKG
   (etaHEN + kstuff-ng).

Ak spúšťaš hru priamo z priečinka s dumpom, PKG netreba.
Spusti s `--no-pkg` a obsah `subory\` skopíruj cez dump.

Ak niečo nevyjde, pošli `report.txt`.

## Čo sa mení

| Časť | Súbory |
|---|---|
| titulky v rozhovoroch | `.upk` v priečinku Cooked |
| menu a texty | `Localization/INT/*.int` |
| písmo s č, ř, ě, ů | `fonts_en.gfx` + `GFxFonts.int` |
| titulky vo videách | 4 súbory `.usm` |

Riadky sa vkladajú iba vtedy, keď ich počet presne sedí s PS4 verziou.
Inak súbor ostane po anglicky a report to vypíše.

## Voľby

```
BatmanCZ.exe <dump> [--out <priečinok>] [--cz <zip>] [--no-pkg]
                    [--allow-mismatch] [--decompress-args "..."] [--fontlib "<cesta>"]
```

## Zdroje

- Preklad: Lokalizace.net (licencia: osobné použitie, nešíriť ďalej).
- Postup importu je prevzatý z ich inštalátora a prepísaný do C#.
- `decompress.exe` (Gildor) je súčasťou ich inštalátora.
- PKG: [LibOrbisPkg](https://github.com/maxton/LibOrbisPkg), LGPL-3.0.
