# Návod: Batman: Arkham Knight po česky na PS5

Krok za krokom od dumpu až po hranie. Platí pre európsku PS4 verziu
**CUSA00135** na PS5 s jailbreakom (firmvér 14.42).

## A. Na PS5: dump hry

1. Batmana nainštaluj aj s posledným updatom. Hru spusti raz, aby sa update naozaj nahral.
2. Spusti jailbreak pre 14.42 ako zvyčajne.
3. Načítaj HEN (etaHEN alebo nexHEN) a **kstuff-ng 1.06 alebo novší**. Bez kstuff-ng
   nepôjde neskôr inštalácia PKG.
4. Otvor ItemzFlow. Vyber Batmana a daj **Dump**. Ak sa dá vybrať, zapni hru aj update
   spolu (merged). Dump ulož na USB disk.
5. Počkaj, kým dump skončí. Hra má okolo 45 GB.

## B. Na PC: čeština

6. USB disk pripoj k PC. Priečinok s dumpom skopíruj napríklad sem:
   `E:\cz-ps5\batman\hra\CUSA00135`
7. Stiahni `PS5-jl-cestiny-win-x64.zip` z [Releases](../../releases/latest) a rozbaľ ho,
   napríklad do `E:\cz-ps5\PS5-jl-cestiny`.
8. Myšou pretiahni priečinok `CUSA00135` na súbor `BATMAN.bat`.
   Na Macu stiahni ZIP pre Mac, urob raz krok z časti [Mac](README.md#mac),
   dvakrát klikni na `BATMAN.command`, do okna pretiahni priečinok `CUSA00135`
   a stlač Enter.
9. Otvorí sa čierne okno. Nástroj:
   - stiahne češtinu z lokalizace.net,
   - vloží text do 1 722 súborov hry,
   - postaví PKG. To môže trvať aj hodinu.
10. Keď sa zobrazí „Hotovo. Stlač Enter“, otvor `CUSA00135-CZ\report.txt`
    (je vedľa dumpu).
11. V reporte nájdi riadok `Vložené: …`. Ak je tam 0 alebo PKG chýba, pošli
    `report.txt` a skončíme tu.
12. PKG nájdeš v priečinku `CUSA00135-CZ\pkg\`. Volá sa napríklad
    `EP1018-CUSA00135_00-….pkg`.

Na disku treba okrem dumpu ešte asi 50 GB voľného miesta.

## C. Na PS5: inštalácia

13. PKG skopíruj do koreňa USB disku. Disk musí byť **exFAT**, lebo FAT32 neunesie
    súbor väčší ako 4 GB.
14. Zálohuj si uložené pozície na USB alebo do cloudu: Nastavenia → Uložené dáta.
15. Pôvodného Batmana odinštaluj. Uložené pozície ostanú.
16. Spusti jailbreak, HEN a kstuff-ng.
17. Nainštaluj PKG z USB. Použi Package Installer v etaHEN Toolbox (Debug Settings)
    alebo inštaláciu PKG v ItemzFlow.
18. Počkaj, kým sa inštalácia dokončí.

## D. Hranie

19. Spusti Batmana.
20. V nastaveniach hry zapni titulky.
21. Čeština nahrádza angličtinu. PS5 v slovenčine alebo češtine je v poriadku,
    lebo vtedy hra beží po anglicky. Ak máš PS5 v inom jazyku, napríklad v nemčine,
    prepni ju na angličtinu.
22. Po každom reštarte PS5 znova spusti jailbreak, HEN a kstuff-ng. Inak sa hra
    z PKG nespustí.

## Bez PKG (hra spúšťaná priamo z dumpu)

Ak spúšťaš hru priamo z priečinka s dumpom, PKG netreba:

1. Pretiahni dump na `BATMAN.bat` alebo spusti `PS5Cestiny.exe batman "<dump>" --no-pkg`.
2. Obsah priečinka `CUSA00135-CZ\subory\` skopíruj cez dump a prepíš súbory.

## Keď niečo nesedí

| Čo vidíš | Čo urobiť |
|---|---|
| `Vložené: 0` v reporte | pošli `report.txt` |
| menu je po anglicky | pošli `report.txt` (časť „Menu“) |
| chýbajú písmená ř, ě, ů | pošli `report.txt` (časť „písmo“) |
| hra spadne pri štarte | vráť pôvodnú hru a pošli `report.txt` |

DLC (Harley Quinn, Batgirl a ďalšie príbehy) ostanú po anglicky.
