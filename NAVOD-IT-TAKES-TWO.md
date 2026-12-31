# Návod: It Takes Two po česky na PS5

Krok za krokom až po hranie. Platí pre európsku verziu na PS5 s jailbreakom
(firmvér 14.42): PS5 verzia **PPSA02343** aj PS4 verzia **CUSA16746**.

Český preklad od tímu COTT ([lokalizace.net](https://lokalizace.net/localizations/it-takes-two))
mení iba texty. Písmo hra už má. Dump hry preto netreba.

## A. Na PC: čeština

1. Stiahni `PS5-jl-cestiny-win-x64.zip` z [Releases](../../releases/latest) a rozbaľ ho,
   napríklad do `E:\cz-ps5\PS5-jl-cestiny`.
2. Dvakrát klikni na `IT-TAKES-TWO.bat`.
   Na Macu stiahni ZIP pre Mac, urob raz krok z časti [Mac](README.md#mac)
   a dvakrát klikni na `IT-TAKES-TWO.command`.
3. Nástroj stiahne češtinu z lokalizace.net a pripraví súbory. Trvá to pár sekúnd.
4. Keď sa zobrazí „Hotovo. Stlač Enter“, otvor priečinok `It Takes Two CZ`
   (je vedľa `IT-TAKES-TWO.bat`). V ňom je:

| Priečinok | Na čo |
|---|---|
| `mods\` | PS5 verzia cez PS5Mods Manager (najjednoduchšie) |
| `PS5\` | PS5 verzia, súbor vložíš ručne |
| `PS4\` | PS4 verzia, súbor vložíš ručne |

## B. PS5 verzia cez PS5Mods Manager (odporúčané)

5. Priečinok `mods` skopíruj do koreňa USB disku. Vznikne `USB:\mods\It Takes Two CZ\`.
6. USB disk pripoj k PS5.
7. Spusti jailbreak, HEN (etaHEN alebo nexHEN) a kstuff-ng.
8. Pošli na PS5 `PS5Mods-Manager.elf` z
   [PS5Mods Manager](https://github.com/BRGZ3/PS5Mods-manager) cez svoj ELF loader.
9. Počkaj na hlášku, že dashboard je pripravený.
10. V prehliadači na PS5 otvor `http://127.0.0.1:12990/ps5mods-manager/`.
11. Vľavo vyber It Takes Two. Vpravo vyber „It Takes Two - čeština“.
12. Stlač **Check**, skontroluj zoznam súborov, potom **Install**.
13. Počkaj na koniec overenia. Tlačidlo **Restore** neskôr vráti pôvodný stav.

## C. Ručne (ak PS5Mods Manager nejde)

PS5 verzia (PPSA02343), hra spúšťaná z dumpu:

1. Súbor `PS5\Nuts\Content\Paks\pakchunk0-PS5_P.pak` skopíruj do dumpu,
   do priečinka, kde sú ostatné `.pak` súbory hry (zvyčajne `Nuts\Content\Paks`).
2. Hru spusti ako vždy.

PS4 verzia (CUSA16746):

1. Dumpni hru aj update.
2. Súbor `PS4\Nuts\Content\Paks\pakchunk0-PS4_P.pak` skopíruj k ostatným `.pak`
   súborom hry.
3. Dump zabaľ ako fPKG a nainštaluj (etaHEN + kstuff-ng).

## D. Hranie

14. Spusti It Takes Two.
15. Čeština nahrádza angličtinu. V hre (alebo na PS5) nastav angličtinu.
16. Po každom reštarte PS5 znova spusti jailbreak a HEN.

## Keď niečo nesedí

| Čo vidíš | Čo urobiť |
|---|---|
| texty sú po anglicky | pošli názvy súborov z priečinka `Paks` v dumpe |
| niektoré texty sú po anglicky | to sú texty len pre konzolu, napríklad tlačidlá ovládača |
| PS5Mods Manager hru nevidí | použi ručný postup (časť C) |
