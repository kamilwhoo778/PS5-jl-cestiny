# PS5 jl češtiny

Český preklad z PC do hier na PS5 s jailbreakom (firmvér 14.42).
Iba na osobné použitie.

| Hra | Verzia | Návod |
|---|---|---|
| Batman: Arkham Knight | PS4, CUSA00135 | [NAVOD-BATMAN.md](NAVOD-BATMAN.md) |
| It Takes Two | PS5, PPSA02343 (aj PS4, CUSA16746) | [NAVOD-IT-TAKES-TWO.md](NAVOD-IT-TAKES-TWO.md) |

## Ako to funguje

1. Stiahni `PS5-jl-cestiny-win-x64.zip` z [Releases](../../releases/latest) a rozbaľ ho.
2. Spusti `BATMAN.bat` alebo `IT-TAKES-TWO.bat`.
3. Nástroj si sám stiahne český preklad z lokalizace.net a prerobí ho pre konzolu.
4. Ďalej pokračuj podľa návodu pre danú hru.

V tomto repe nie sú žiadne súbory hier ani prekladov, iba nástroj.
Preklad sa sťahuje zakaždým z lokalizace.net, na tvojom vlastnom PC.

| Hra | Čo nástroj urobí | Dump treba? |
|---|---|---|
| Batman | vloží text do 1 722 súborov hry, menu, písmo, titulky videí, postaví PKG | áno |
| It Takes Two | zabalí český text do jedného `.pak` + mód pre PS5Mods Manager | nie |

## Voľby

```
PS5Cestiny.exe ittakestwo [--out <priečinok>]
PS5Cestiny.exe batman <dump> [--out <priečinok>] [--cz <zip>] [--no-pkg]
                             [--allow-mismatch] [--decompress-args "..."] [--fontlib "<cesta>"]
PS5Cestiny.exe --selftest
```

Pri Batmanovi sa riadky vkladajú iba vtedy, keď ich počet presne sedí s PS4 verziou.
Inak súbor ostane po anglicky a `report.txt` to vypíše.

## Zdroje a licencie

- Preklady: [Lokalizace.net](https://lokalizace.net), licencia „osobné použitie“.
  Batman: tím Lokalizace.Net. It Takes Two: tím COTT. Nešíriť ďalej.
- Postup importu Batmana je prevzatý z ich inštalátora a prepísaný do C#.
  `decompress.exe` (Gildor) je súčasťou ich inštalátora.
- [cicdec](https://github.com/Bioruebe/cicdec) (BSD-3) rozbalí inštalátor It Takes Two.
- PKG: [LibOrbisPkg](https://github.com/maxton/LibOrbisPkg), LGPL-3.0.
