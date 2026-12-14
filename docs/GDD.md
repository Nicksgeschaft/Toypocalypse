# Toypocalypse – Game Design (Kurzfassung)

Volles Dokument: https://claude.ai/artifact/DLfBvo1JBkKYBJvBs1vV9p

## Kern
- 1–4 Spieler, Koop, Top-down, Waffen feuern automatisch
- Run: 15:00 überleben, dann Boss; Wut nach 5 min
- Level-up: Spiel pausiert, 3 Karten (Waffe/Passiv), 30 s
- 5 Waffenplätze, Stufe 1–5, Evolution = Stufe 5 + passendes Passiv + Bonus-Karte
- Passive: 3 Plätze (bis 6), Stufe 1–5
- Gold bleibt nach jedem Run, dauerhafte Upgrades im Menü

## Setting
Spielzeuge gegen Glitch-Monster aus Konsole, Handy und TV.
Level: Kinderzimmer, Garten, Dachboden, Wohnzimmer.

## Koop-Extras
- Effekt-Kombos zwischen Spielern (Nass + Geladen = Kurzschluss usw.)
- Team-Leiste "Spielkiste" mit Team-Ultimate
- Geist-Modus statt Herumsitzen nach dem Tod
- Karten an Mitspieler verschenken
- Koop-Waffen: Dosentelefon, Staffelstab, Picknickdecke
- Augmente per Team-Abstimmung bei 5:00 und 10:00

## Technik
- Unity 6 URP, Netcode for GameObjects + Relay + Lobby
- Horde in Arrays (Jobs/Burst), GPU-Instancing, Snapshots an Clients
- Alle Werte als ScriptableObjects
