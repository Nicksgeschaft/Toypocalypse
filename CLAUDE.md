# Toypocalypse

Koop-Bullet-Heaven für 1–4 Spieler, Unity 6 (6000.4.x) mit URP, PC/Windows.
Das Design steht in [docs/GDD.md](docs/GDD.md), die Meilensteine in [README.md](README.md).
Das GDD ist die Quelle für Inhalt, Zahlen und Technikentscheidungen. Weicht eine Aufgabe davon ab, vorher nachfragen statt still abzuweichen.

## Arbeitsregeln

- **Erst planen, dann umsetzen.** Vor jeder Umsetzung steht ein Plan (Ziel, betroffene Module, Datenmodell, Schnittstellen, Reihenfolge), den Nick freigibt. Kein Code ohne freigegebenen Plan; kleine Korrekturen an bereits Freigegebenem sind ausgenommen.
- **Nicht testen, außer Nick bittet darum.** Keine EditMode- oder PlayMode-Tests starten, kein Unity im Batchmode, kein Play-Mode, keine Test-Runner. Tests schreiben ist nur auf Wunsch dran.
- **Nicht bauen, außer Nick bittet darum.** Kein Player-Build, kein `dotnet build`/`msbuild`, kein Unity-Batchmode zum Kompilieren.
- Ohne Test und Build gilt: Code sorgfältig lesen und im Abschlussbericht klar sagen, dass er ungetestet und ungebaut ist.
- Die Sprache mit Nick ist Deutsch.

## Qualitätsanspruch

Das Projekt wird skalierbar und im AAA-Stil gebaut: Systeme, die auf vollen Umfang ausgelegt sind (4 Level, 8 Figuren, 23 Waffen, 4 Spieler, 550 aktive Gegner mit Spitzen bis 1000 bei 60 FPS), nicht Prototyp-Code, der später neu geschrieben werden muss.

- Lösungen zuerst für den Endausbau entwerfen, dann in Meilenstein-Größe umsetzen. Keine Abkürzung, die Koop, Horde oder Datenmodell später blockiert.
- Koop wird von Anfang an mitgedacht. Jedes Gameplay-System muss host-autoritativ funktionieren, auch wenn es zuerst solo läuft.
- Neuer Inhalt (Waffe, Passiv, Augment, Figur, Gegner, Welle, Level) entsteht durch neue Daten, nicht durch neuen Sonderfall-Code.

## Architektur (aus dem GDD, verbindlich)

- **Daten:** Alle Inhalte und Balancing-Werte liegen als ScriptableObjects in `Assets/_Project/Data`. Keine Werte im Code, keine Magic Numbers.
- **Netzwerk:** Netcode for GameObjects 2 mit Multiplayer Services (Sessions: Lobby und Relay). Host ist autoritativ, kein eigener Server, kein lokaler Koop. Client-Vorhersage für die eigene Bewegung. Das Spiel ist immer online: Auch Solo läuft als Session mit einem Spieler, es gibt keinen Offline-Modus und damit nur einen Codepfad.
- **Horde:** Kein GameObject pro Gegner. Der Host simuliert Gegner in Arrays mit Jobs und Burst; Clients bekommen kompakte Snapshots und interpolieren.
- **Wegfindung:** Flowfield (Kostenkarte von den Spielern nach außen), kein A* pro Gegner. Bewegung Zelle für Zelle.
- **Rendering der Horde:** `Graphics.RenderMeshInstanced` mit Vertex-Animation-Texturen, kein Animator.
- **Projektile:** ebenfalls in Arrays. Über RPCs laufen nur Spieler-Eingaben, Level-up-Wahlen und Ereignisse.
- **Buffs:** Normale Gegner tragen keine, Elites teilen einen pro Gruppe, nur Bosse und Mini-Bosse haben eigene.
- **Determinismus light:** Spawn-Wellen über gemeinsamen Seed.
- **Einheiten:** 100 Swarm-Einheiten = 1 m in Unity. Werte aus dem GDD beim Eintragen umrechnen.
- **Stapelung:** Flache Werte (Leben aus Passiven, Rüstung, Abklingtempo, Krit-Chance, Regeneration, Projektilanzahl) addieren sich. Prozente aus derselben Quelle addieren sich, verschiedene Quellen (Run-Passive, Meta, Augmente, Figuren-Passiv) multiplizieren sich.
- **Formeln:** Schaden nach Rüstung = Schaden × 100 / (100 + Rüstung), Reduktion höchstens 75 %. Abklingzeit = Basis × 100 / (100 + Abklingtempo).

## Code-Standards

- Simulation und Darstellung sind getrennt. Gameplay-Logik kennt weder UI noch VFX; diese hören auf Events oder lesen Zustand.
- Ein Assembly Definition pro Ordner unter `Scripts/`. Abhängigkeiten zeigen in eine Richtung, keine Zyklen; `Core` hängt von keinem anderen Modul ab.
- Namespace `Toypocalypse.<Modul>`, passend zum Ordner.
- Keine Allokationen in Hot Paths (Update, Jobs, Snapshot-Code). Pooling für alles, was oft entsteht und verschwindet.
- Kein `FindObjectOfType`, kein `GameObject.Find`, keine statischen Singletons als Abkürzung. Abhängigkeiten werden übergeben oder über klar benannte Service-Zugänge geholt.
- Code und alle Spieltexte sind Englisch; das Spiel erscheint nur auf Englisch. Die deutschen Namen im GDD (z. B. „Erbsenpistole“) sind Arbeitstitel; der englische Name steht im GDD-Abschnitt „Englische Namen“ (z. B. „Pea Shooter“) und gilt für Code, Dateinamen und Daten. Anzeigenamen stehen in den Daten, nicht im Code.
- Performance und Bandbreite werden gemessen, nicht geschätzt: Frame-Zeit pro Waffe loggbar halten, Partikel-Budget pro Waffe einhalten.
- Lesbarkeit im Chaos ist eine Systemregel: Mitspieler-Effekte halbtransparent (Standard 40 %), Boss-Warnungen immer über allen Spieler-Effekten.

## Struktur

```
Assets/_Project/
  Scenes/    Boot, Lobby, Level
  Scripts/
    Core/      Run-Timer, Spielzustand, Events
    Player/    Bewegung, Stats, Fähigkeiten
    Weapons/   Waffenlogik, Evolutionen
    Enemies/   Horde-Simulation (Jobs/Burst), Spawner
    Coop/      Kombos, Geist-Modus, Pings
    Net/       Netcode, Lobby, Snapshots
    UI/        HUD, Level-up, Menüs
    Meta/      Gold, Upgrades, Ziele, Speicherstand
    Game/      Composition Root, Boot, Run-Ablauf, Setup-Tool
    DevTools/  Cheat-Menü, Debug-Overlays (nur Editor/Development)
  Data/      ScriptableObjects
  Input/     Input-Actions-Asset
  Settings/  URP- und Render-Einstellungen
  Art/       eigene Modelle, Texturen, VFX
  Audio/
docs/        GDD, Architektur.md (Architektur und Meilenstein-Pläne)
```

Eigener Code und eigene Assets liegen nur unter `Assets/_Project`. Modelle, Texturen und Audio laufen über Git LFS.

## Inhaltliche Grenze

Das Gameplay orientiert sich an den Mechaniken von LoL Swarm, alles andere ist eigen. Keine Namen, Figuren, Grafiken, Sounds, Texte oder Level aus League of Legends übernehmen, auch nicht als Platzhalter.
