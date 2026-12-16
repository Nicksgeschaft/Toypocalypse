# Toypocalypse

Koop-Bullet-Heaven für 1–4 Spieler in Unity 6 (URP).
Spielzeuge verteidigen das Kinderzimmer gegen Glitch-Monster aus Videospielen.
Figuren-Entwürfe: Rivet, Knuckle, Bathy, Clatterjaw, Jack Zero, Crash, Maribel, Gale.
Gameplay nach dem Vorbild von LoL Swarm, mit eigenem Setting, eigenen Assets und mehr Koop.

## Design

Game Design Document: https://claude.ai/artifact/DLfBvo1JBkKYBJvBs1vV9p
Kurzfassung: [docs/GDD.md](docs/GDD.md)

## Setup

1. Repo klonen, Git LFS installieren (`git lfs install`)
2. Ordner in Unity Hub als Projekt öffnen (Unity 6, URP-Vorlage)
3. Pakete: Netcode for GameObjects, Unity Transport, Relay, Lobby, Burst, Collections, Input System

## Struktur

```
Assets/_Project/
  Scenes/    Boot, Lobby, Level
  Scripts/   Core, Player, Weapons, Enemies, Coop, Net, UI, Meta
  Data/      ScriptableObjects (Waffen, Passive, Augmente, Figuren, Gegner, Wellen)
  Art/       eigene Modelle, Texturen, VFX
  Audio/
docs/        Design-Notizen
```

## Roadmap

- [x] M0 Fundament: Repo, GDD, Unity-Projekt
- [x] M1 Solo-Prototyp: Bewegung, 2 Waffen, Horde, EP, Level-up, HUD
- [ ] M2 Netzwerk-Prototyp: Lobby, 2–4 Spieler, Wiederbeleben
- [ ] M3 Vertical Slice Kinderzimmer
- [ ] M4 Koop-Ausbau: Kombos, Geschenke, Koop-Waffen
- [ ] M5 Inhalt: 4 Level, 8 Figuren, 23 Waffen
- [ ] M6 Polish und Release auf itch.io
