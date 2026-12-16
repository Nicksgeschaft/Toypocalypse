# Toypocalypse – Architektur und Plan M0/M1

Stand 14.12.2026 · CipDudes · Status: **freigegeben am 14.12.2026**; M0 umgesetzt, Windows-Build und Kurztest am 14.12.2026 bestanden

Dieses Dokument legt fest, wie Toypocalypse technisch gebaut wird, und plant die ersten beiden Meilensteine im Detail. Grundlage ist das [GDD](GDD.md). Alle Systeme sind auf den Endausbau ausgelegt (4 Spieler, 550 aktive Gegner, Spitzen bis 1000, 60 FPS), werden aber in Meilenstein-Größe umgesetzt.

## 1. Leitprinzipien

1. **Ein Codepfad.** Auch solo läuft das Spiel als Netzwerk-Session mit einem Host. Es gibt keinen Solo-Sonderweg, der in M2 umgebaut werden müsste.
2. **Host simuliert, alle stellen dar.** Gameplay-Entscheidungen (Schaden, Tod, EP, Level-up, Spawns) trifft nur der Host. Clients bekommen Zustand und Ereignisse und stellen sie dar.
3. **Simulation kennt keine Darstellung.** Simulationscode greift nie auf Renderer, UI, VFX oder Audio zu. Die Darstellung liest Zustand oder hört auf Ereignisse.
4. **Massen in Arrays, Einzelne als Objekte.** Gegner, Geschosse, EP-Kugeln und Bodenzonen leben in Arrays mit Jobs und Burst. Spieler, Bosse, Megastrukturen und Kisten sind GameObjects mit NetworkObject.
5. **Inhalt ist Daten.** Jede Figur, Waffe, Passiv, Augment, Gegner, Welle und jedes Level ist ein ScriptableObject. Code liefert Verhaltensbausteine, Daten wählen und parametrisieren sie.
6. **Messen statt schätzen.** Profiler-Marker pro Waffe und pro Simulationsschritt, Zähler für aktive Gegner und Bandbreite sind von Anfang an eingebaut.

## 2. Module und Abhängigkeiten

Ein Assembly Definition pro Modul, Namespace `Toypocalypse.<Modul>`. Abhängigkeiten zeigen nur nach unten.

```
               DevTools  (nur Editor und Development-Builds)
                   │
                 Game  (Composition Root: Boot, Run-Aufbau, Szenenwechsel)
                   │
   ┌───────┬───────┼────────┐
   UI     Coop   Meta     (Editor-Assemblies je Modul)
   │       │       │
   └───┬───┴───────┘
       Player
         │
       Weapons
         │
       Enemies
         │
        Net
         │
        Core
```

| Modul | Inhalt | Hängt ab von |
| --- | --- | --- |
| Core | IDs, Content-Basis und -Datenbank, Stat-System, Kampfformeln, Einheiten, Zufall mit Seed, Run-Uhr, Ereignis-Kanäle, Profiler-Marker | Unity.Mathematics, Unity.Collections, Unity.Burst |
| Net | Session-Aufbau (lokal in M1, Unity Services ab M2), Tick-Konfiguration, Snapshot-Serialisierung, Nachrichten-Kanäle, Bandbreiten-Zähler | Core, Netcode for GameObjects |
| Enemies | Horde-Simulation, Flowfield, Spatial Hash, Spawner, Wellen, Gegner-Definitionen, Horde-Replikation, Instanced Rendering | Core, Net |
| Weapons | Waffen-Definitionen, Verhaltensbausteine, Geschoss-Simulation, Bodenzonen, Evolutionen, Treffer-Ereignisse | Core, Net, Enemies |
| Player | Figur, Bewegung, Kamera, Eingabe, Stats, Leben, Loadout, Fähigkeiten, EP und Level-up-Logik | Core, Net, Weapons, Enemies |
| Coop | Kombos, Wiederbeleben, Geist-Modus, Pings, Geschenke (ab M2/M4) | Core, Net, Player, Enemies |
| Meta | Gold, Upgrades, Ziele, Freischaltungen, Speicherstand (ab M3) | Core |
| UI | HUD, Level-up-Bildschirm, Menüs | Core, Player, Weapons, Meta |
| DevTools | Cheat-Menü, Debug-Overlays; nur im Editor und in Development-Builds | alle Gameplay-Module und Game |
| Game | Composition Root: baut Dienste auf und verdrahtet sie, Run-Zustandsmaschine, Szenenfluss | alle |

Neu gegenüber der Ordnerstruktur im GDD sind **Game** (die einzige Stelle, an der Module zusammengesteckt werden) und **DevTools**. Das ersetzt statische Singletons: Dienste werden im Game-Modul erzeugt und an die Systeme übergeben.

Innerhalb eines Moduls trennen Unterordner `Simulation/` (nur Host) und `Presentation/` (alle). Simulation referenziert Presentation nie.

## 3. Tick-Modell

| Takt | Startwert | Was läuft |
| --- | --- | --- |
| Simulations-Tick (Host) | 30 Hz | Horde, Geschosse, Zonen, Schaden, EP, Spawns, Run-Uhr |
| Flowfield-Neuberechnung | 10 Hz | Kostenkarte von den Spielern nach außen |
| Horde-Snapshot an Clients | 15 Hz | Gegnerpositionen mit Interessenbereich |
| Darstellung | Bildrate | Interpolation zwischen den letzten zwei Zuständen, auch auf dem Host |
| Eigene Spielerbewegung | Bildrate | lokal beim Besitzer, siehe Abschnitt 6 |

Die Netcode-Tickrate wird auf 30 Hz gesetzt, damit Simulation und Netzwerk im selben Takt laufen. Pause (Level-up) hält den Simulations-Tick an; Netzwerk und UI laufen weiter.

## 4. Daten

**Content-Basis.** Jede Definition erbt von `ContentDefinition` mit stabiler `ContentId` (Text-ID wie `weapon.pea_shooter`, zur Laufzeit als Hash). Über das Netz wird nur die ID geschickt. Eine `ContentDatabase` (ScriptableObject) listet alle Definitionen und wird beim Start geladen.

**Einheiten.** Werte werden in den Definitionen so eingetragen, wie sie im GDD stehen (Swarm-Einheiten, Sekunden). Beim Laden werden sie einmal in Laufzeit-Structs in Metern umgerechnet (100 Einheiten = 1 m). So lassen sich Daten direkt mit GDD und Wiki vergleichen.

**Definitionstypen**

| Definition | Inhalt |
| --- | --- |
| CharacterDefinition | Grundwerte, Signaturwaffe, Passiv, E, R, Koop-Zusatz, Modell-Referenz |
| WeaponDefinition | Verhaltensbaustein, Werte je Stufe 1–5, Evolution, nötiges Passiv, Startpool-Flag |
| PassiveDefinition | Stat und Wert je Stufe |
| AugmentDefinition | Stat-Modifikatoren und optionaler Effekt-Baustein |
| EnemyDefinition | Rolle, Leben, Schaden, Intervall, Tempo, Radius, Darstellung |
| WaveTable | Zeitabschnitte mit Zielanzahl, Mischung, Gegnerstufe, Ereignissen |
| LevelDefinition | Szene, gebackenes Hindernisraster, Größe, Spawn-Parameter, Gegnerliste |
| DifficultyDefinition | Multiplikatoren aus dem GDD |
| BalanceConfig | globale Werte: EP-Kurve, Spielerzahl-Faktoren, Level-up-Zeit, Respawn, Rüstungsdeckel |

Ein Editor-Validator prüft beim Speichern: eindeutige IDs, alle fünf Stufen gefüllt, Evolution und Passiv verknüpft, keine leeren Referenzen.

## 5. Kernsysteme

### Stats und Kampfformeln (Core)

- 14 Stats aus dem GDD als `StatId`.
- Modifikatoren tragen eine Quelle: Grundwert, Run-Passiv, Meta, Augment, Figuren-Passiv, temporär.
- Auswertung nach den Stapel-Regeln: flache Werte addieren; Prozente innerhalb einer Quelle addieren; Quellen multiplizieren.
- Formeln: Schaden × 100 / (100 + Rüstung) mit 75 % Deckel; Abklingzeit × 100 / (100 + Abklingtempo); Krit 5 % / 200 %.
- Die Werte werden nur bei Änderung neu berechnet und als flache Struct an Burst-Jobs übergeben.

### Horde (Enemies)

- **Speicher:** feste Kapazität 2048, Struct-of-Arrays in NativeArrays: Position, Geschwindigkeit, Leben, Typ, Stufe, Flags, Zielspieler, Generation (für wiederverwendete IDs). Freie Plätze über eine Freiliste.
- **Raster:** Zellgröße 0,5 m; bei 120 × 120 m sind das 240 × 240 Zellen. Ein Editor-Tool backt Hindernisse aus den Level-Collidern in ein Raster, das in der LevelDefinition liegt.
- **Flowfield:** Burst-Job, Mehrquellen-Ausbreitung von allen Spielerzellen. Jede Zelle speichert Kosten und den Spieler, zu dem sie führt (wie bei Riot).
- **Bewegung pro Tick:** Gradient der Kostenkarte folgen, weiche Trennung über einen Spatial Hash (1-m-Zellen), Hindernisse am Raster abprallen lassen. Alles in parallelen Burst-Jobs.
- **Kontaktschaden:** Abstand zu Spielern im Spatial Hash prüfen, Angriffsintervall je Gegner.
- **Spawner:** Zielanzahl aus der WaveTable × Spielerzahl-Faktor, laufend auffüllen. Spawn-Ring knapp außerhalb der Sicht jedes Spielers. Gegner weit weg von allen Spielern werden recycelt.
- **Darstellung:** `Graphics.RenderMeshInstanced` je Gegnertyp und Stufe, Instanzdaten aus dem interpolierten Zustand. M1 nutzt Platzhalter-Meshes mit einem einfachen Wackel-Shader; die Instanzdaten enthalten schon die Animationszeit, sodass Vertex-Animation-Texturen später nur den Shader tauschen.
- **Replikation (M2):** Snapshot je Gegner 8 Byte (ID 2, Position als 2 × int16 auf 2 mm genau 4, Typ 1, Stufe und Lebensstufe 1). Pro Client nur Gegner im Umkreis von etwa 25 m (Interessenbereich), aufgeteilt in Pakete unter 1200 Byte, unzuverlässig und sequenziert. Schätzung: 300 Gegner im Umkreis ergeben rund 2,4 KB je Snapshot und 36 KB/s je Client bei 15 Hz. Blickrichtung leitet der Client aus der Bewegung ab.

### Waffen und Geschosse (Weapons)

- **Verhaltensbausteine:** Die 23 Waffen lassen sich auf etwa 12 Bausteine abbilden, zum Beispiel Salve, Ziel-Schuss, Kreisen, Kegel über Zeit, Bodenzone, Kettenblitz, Bumerang, Abprall-Geschoss, Begleiter, verzögerter Einschlag, Spur und Aura. Eine WeaponDefinition wählt einen Baustein und liefert die Werte je Stufe.
- **Geschosse:** Host-Arrays wie bei der Horde (Position, Richtung, Tempo, Lebenszeit, Schaden, Durchschlag, Waffe, Besitzer). Treffer über den Spatial Hash der Horde.
- **Clients:** bekommen Abschuss-Ereignisse (Waffe, Stufe, Ursprung, Richtung, Seed) und simulieren Geschosse nur optisch. Über Treffer entscheidet der Host.
- **Leuchtspur-Bündel:** `WeaponDefinition.projectileBundle` lässt ein Geschoss als Bündel mehrerer Leuchtspuren zeichnen (Anzahl, Bahnabstand, Abstand hintereinander, feste Unregelmäßigkeit, Farben im Wechsel). Das ist reine Darstellung im `WeaponRenderer`: Die Simulation kennt ein Geschoss mit einem Trefferradius, das Bündel muss laut Validierung in diese Breite passen und hat höchstens `WeaponDefinition.MaxBundleCount` Spuren. Hintere Spuren erscheinen erst, wenn das Geschoss weit genug geflogen ist (`ProjectileSystem.Traveled`). Clients bauen das Bündel selbst aus Geschoss und Daten, es kostet keine Bandbreite.
- **Treffer-Ereignisse:** werden pro Tick gesammelt; daraus entstehen Schadenszahlen und Treffer-Blinken. Zustände für Kombos (Nass, Geladen …) hängen hier ab M4 an.
- **Messung:** ein ProfilerMarker je Waffenbaustein.

### Spieler (Player)

- Figur als NetworkObject mit Bewegung, Kamera-Rig (55°, eigene Kamera nur lokal), Eingabe über das Input System mit den Tasten aus dem GDD.
- Loadout: 5 Waffenplätze, 3 Passivplätze (bis 6), Stufen 1–5.
- EP liegt beim Host als gemeinsamer Team-Wert; Level-up-Angebote würfelt der Host je Spieler.

### EP-Kugeln

Host-Arrays. Clients bekommen Entstehen und Einsammeln als Ereignisse, keine Positionen pro Tick, weil Kugeln liegen bleiben.

### Run-Zustand (Game)

Zustandsmaschine: Boot → Lobby → Laden → Run → Level-up-Pause ↔ Run → Boss → Sieg oder Niederlage → Ergebnis. Der Host führt sie, Clients spiegeln sie.

### UI

UI Toolkit für HUD, Level-up-Bildschirm, Menüs und Cheat-Menü. Die UI liest nur Zustand und schickt Wünsche (zum Beispiel „Karte 2 gewählt“) als Befehl an den Host.

## 6. Spielerbewegung im Netz

Das GDD verlangt einen autoritativen Host und Client-Vorhersage für die eigene Bewegung. Netcode for GameObjects bringt keine fertige Vorhersage mit Korrektur mit.

**Vorschlag:** Der Besitzer bewegt seine Figur lokal ohne Verzögerung und schickt die Position an den Host. Der Host prüft sie (Höchsttempo, Hindernisse, Sprünge) und setzt sie bei Verstößen zurück. Alles andere (Schaden, Treffer, Tod) bleibt beim Host.

Begründung: Das fühlt sich wie Vorhersage an, kostet einen Bruchteil des Aufwands und reicht für ein Koop-Spiel ohne PvP. Echte Vorhersage mit Korrektur lässt sich später nachrüsten, weil die Bewegung als eigener Baustein gekapselt ist.

## 7. Pakete

| Aktion | Paket | Wann |
| --- | --- | --- |
| hinzufügen | Burst, Collections, Mathematics | M0 |
| hinzufügen | Netcode for GameObjects (bringt Unity Transport mit) | M0 |
| hinzufügen | ProBuilder (Graubox) | M1 |
| hinzufügen | Multiplayer Services 2.5.1 (Lobby, Relay, bringt Authentication mit; seit M2 drin), Cloud Save | M2/M3 |
| entfernen | Visual Scripting, Collab Proxy (wir nutzen Git), Multiplayer Center, AI Navigation (wir nutzen ein Flowfield) | M0 |
| behalten | URP, Input System, Test Framework, uGUI (Abhängigkeit anderer Pakete), Timeline | – |

Versionen: jeweils die für Unity 6000.4 verifizierte Version aus dem Package Manager.

## 8. Plan M0 – Fundament

Ziel: ein sauberes, leeres Projekt mit Modulgerüst, Datentypen und Grundsystemen, auf dem M1 direkt aufbauen kann.

1. **Projekteinstellungen:** Firma „CipDudes“, Produkt „Toypocalypse“. Vorlagenreste löschen (`TutorialInfo`, `Readme.asset`, `SampleScene`, Mobile-Render-Assets). Nur noch die PC-Qualitätsstufe. Neue Szene `Boot`.
2. **Pakete** wie in Abschnitt 7.
3. **Modulgerüst:** Ordner und Assembly Definitions für Core, Net, Enemies, Weapons, Player, Coop, Meta, UI, DevTools, Game, dazu Editor-Assemblies wo nötig. CLAUDE.md-Struktur um Game und DevTools ergänzen.
4. **Core:** ContentId, ContentDefinition, ContentDatabase, Stat-System, Kampfformeln, Einheiten-Umrechnung, Zufall mit Seed, Run-Uhr, Ereignis-Kanäle, Profiler-Marker-Hilfen.
5. **Definitionstypen** aus Abschnitt 4 als leere ScriptableObject-Klassen mit allen Feldern, plus Editor-Validator.
6. **Eingabe:** eigenes Input-Actions-Asset mit den Tasten aus dem GDD (Tastatur/Maus und Controller), Vorlagen-Asset ersetzen. Zusätzlich zum GDD: Pause (Esc / Start) und Cheat-Menü (F1).
7. **Boot und Session:** Game-Modul mit Composition Root; Start einer lokalen Host-Session über Netcode for GameObjects ohne Unity-Dienste; Wechsel in eine leere Run-Szene.

Ergebnis: Unity öffnet das Projekt ohne Fehler, Play startet eine Host-Session und lädt eine leere Run-Szene.

**Umsetzung M0:** Szenen und Config-Assets erzeugt das Editor-Menü *Toypocalypse ▸ Setup ▸ Set Up Project* (einmal ausführen, danach beliebig oft wiederholbar). Profiler-Marker legt jedes Modul selbst an, sobald es Simulationscode hat (ab M1).

**Bauen und Testen:** Menü *Toypocalypse ▸ Build ▸ Windows (Development)* oder per Kommandozeile `Unity.exe -batchmode -quit -projectPath . -buildTarget Win64 -executeMethod Toypocalypse.Game.Editor.BuildTool.BuildWindowsFromCommandLine` (richtet das Projekt vorher ein). Ausgabe: `Builds/Windows/Toypocalypse.exe`. Kurztest: `Toypocalypse.exe -smoketest` startet, wartet auf die Run-Szene und beendet sich mit Exit-Code 0 (bestanden) oder 1 (Fehler im Log oder Run-Szene nicht erreicht).

## 9. Plan M1 – Solo-Prototyp

Ziel laut GDD: Bewegung, Kamera, Rivet, 2 Waffen, normale Gegner mit Horde-Simulation, EP, Level-up mit 3 Karten, Graubox-Kinderzimmer, Cheat-Menü. Alles läuft schon als Host-Session.

**Inhalt**

| Bereich | Inhalt in M1 |
| --- | --- |
| Figur | Rivet mit Grundwerten aus dem GDD, ohne Passiv, E und R |
| Waffen | Nail Volley (Signatur, Salve in Zielrichtung) und Pinwheel (kreisende Klingen), alle 5 Stufen, ohne Evolution |
| Passive | Stuffing, Tin Skin, Sharpener (die drei Start-Passive), damit das Level-up Auswahl hat und das Stat-System genutzt wird |
| Gegner | Drei Platzhalter (`enemy.placeholder_grunt`, `_runner`, `_brute`: Standard, schnell, zäh) mit den Werten der GDD-Rollen; Namen, Aussehen und Fähigkeiten der echten Gegner sind noch offen und kommen als neue Daten |
| Level | Graubox Kid's Room, 120 × 120 m, Möbel als Hindernisse |
| Run | 15:00 Uhr, Wellen-Kurve bis 12:00 mit Gegnerstufen, Tod beendet den Run, kein Boss |

Pinwheel statt Pea Shooter, weil Nail Volley schon den Geschoss-Baustein abdeckt und Pinwheel einen zweiten Baustein (Kreisen mit Rückstoß) prüft.

**Reihenfolge**

1. Spieler: Bewegung, Kamera-Rig, Auto-Laufen, Stats, Leben, Tod.
2. Graubox Kid's Room und Editor-Tool zum Backen des Hindernisrasters.
3. Horde: Speicher, Spatial Hash, Flowfield, Bewegung, Trennung, Kontaktschaden, Instanced Rendering mit Platzhaltern.
4. Spawner und WaveTable: Ring-Spawn, Auffüllen, Recycling, Gegnerstufen.
5. Kampf-Pipeline: Schadensberechnung, Treffer-Ereignisse, Tod, EP-Kugel-Drop, Schadenszahlen.
6. Waffen-Framework mit den Bausteinen Salve und Kreisen; Zielen automatisch und manuell, Umschalten mit C.
7. EP: Kugeln, Aufsammelradius, gemeinsamer Team-Wert, EP-Kurve mit Spielerzahl-Faktor.
8. Level-up: Angebotslogik (Plätze, Stufen, Pool), Pause, 30 s mit Zufallswahl, Bildschirm in UI Toolkit.
9. Run-Ablauf und HUD: Uhr, Leben, EP-Balken, Level, Waffen und Passive.
10. Cheat-Menü: Level setzen, Waffe oder Passiv geben, Gegner spawnen, Zeit vorspulen, unverwundbar, Gegneranzahl und Tickzeiten anzeigen.

Ergebnis: Ein spielbarer Run von 15 Minuten mit Rivet im Kid's Room, mit wachsender Horde bis 550 Gegner bei 60 FPS auf dem Entwicklungs-PC.

### Umsetzung M1: Stand und Abweichungen

- **Ablauf eines Runs:** `GameBootstrap` (Boot-Szene) startet die Host-Session, registriert das Spieler-Prefab und lädt das Level für alle. Nach `OnLoadEventCompleted` erzeugt er einen `RunDirector` in der Level-Szene. Der `RunDirector` ist die Composition Root des Runs: Er besitzt alle Simulationssysteme, spawnt die Spieler als Player Objects und taktet die Simulation mit 30 Hz. Neustart heißt: alten `RunDirector` abbauen, neuen erzeugen, ohne die Szene neu zu laden.
- **Reihenfolge eines Ticks:** Spielerpositionen in die Horde → Horde bewegen (Flowfield alle 3 Ticks) → Waffen → Geschosse und Klingen → Treffer anwenden → Tode, EP-Kugeln, Schadenszahlen → Kontaktschaden an Spielern → Regeneration und NetworkVariables → Kugeln einsammeln, EP → Spawner → Ende prüfen → ggf. Level-up.
- **Level-up:** Die Uhr steht. Jeder Spieler bekommt eigene Karten und wählt per RPC an den Host (`ChooseLevelUpCardRpc`). Nach 30 s wählt der Host für alle, die noch nicht gewählt haben, zufällig. Stehen mehrere Level-ups an, folgen sie direkt aufeinander. Sind keine Waffen oder Passive mehr möglich, gibt es die Ersatzkarten Heilung und Gold aus `RunPresentationConfig`. Danach läuft der Run über `BalanceConfig.levelUpResumeTime` (1 s) weich wieder an: Die Uhr bekommt `deltaTime × Faktor`, der Faktor steigt geglättet von 0 auf 1 in 5-%-Schritten. Die Simulation behält ihre festen Ticks und rechnet nur weniger pro echter Sekunde; die Spieler bekommen denselben Faktor als vom Host geschriebene NetworkVariable `PlayerAvatar.TimeScale` für ihre eigene Bewegung.
- **Graubox ohne ProBuilder:** Das Kinderzimmer baut das Setup-Tool aus Unity-Primitiven (`LevelSetup`). Jedes Hindernis trägt ein `ObstacleVolume` (Structure oder Barrier). „Toypocalypse/Level/Bake Obstacle Grid“ backt daraus das Raster. ProBuilder ist damit für M1 nicht nötig.
- **Setup-Tool:** „Toypocalypse/Setup/Set Up Project“ legt Inhalte, Materialien, Spieler-Prefab, PanelSettings, Kinderzimmer und Build-Szenen an. Vorhandene Assets werden nie überschrieben; im Inspector getunte Werte bleiben also erhalten. Der Batch-Build ruft das Setup selbst auf.
- **Gedränge:** Gegner trennen sich per Positionskorrektur (ein Anteil `separationStiffness` der Überlappung pro Tick, eigene Hash-Zelle zuerst, bis 24 Nachbarn) und drücken nicht weiter in eine Menge, die zurückschiebt. Eine reine Abstoßungskraft ließ große Horden auf wenige Punkte zusammenfallen.
- **Darstellung der Horde:** Der Renderer passt jedes Mesh über seine Bounds an den Kollisionsdurchmesser an. Echte Modelle brauchen also keine Sonderskalierung, `visualScale` bleibt zum Feinjustieren.
- **HUD:** `HudView` baut Kopfleiste (Zeit oder Level-up-Countdown, Kills, Gold), Spieler-Panel (Porträt mit Level, Passive, Figuren-Fähigkeiten, Waffen, Leben) und EP-Linie einmal auf; danach ändern sich nur Breiten, Texte und Stile, wenn sich der gezeigte Wert ändert. Slots sind `IconTile`s mit Icon aus `ContentDefinition.icon`; fehlt es, steht das Kürzel des Anzeigenamens da. Die Slot-Listen im `HudState` werden nur bei neuer `SlotsVersion` neu gefüllt. Das HUD liegt über dem abgedunkelten Level-up-Hintergrund, damit der Countdown lesbar bleibt. Tooltips (`TooltipView`), das TAB-Overlay (`StatsOverlayView`, Aktion `Player/Scoreboard`) und die Kopfanzeigen (`NameplateView`) lesen denselben `HudState`: Wertezeilen werden nur bei offenem Overlay und neuer `StatBlock.Version` formatiert, Evolutions-Legende und Tooltip-Texte nur bei neuer `SlotsVersion`. Wertenamen, Formate und alle HUD-Texte stehen in `RunPresentationConfig`. Die Level-up-Karte warnt, wenn ein neues Passiv den letzten Platz belegt und eine Evolution einer eigenen Waffe unmöglich macht (`RunDirector.GetEvolutionBlockWarning`). Für die Legende gibt es die Evolutions-Passive Battery (Nail Volley) und Bandage (Pinwheel) als Daten; sie sind nicht im Startpool.
- **Messwerte (Development-Build, Entwicklungs-PC, 1600 × 900):** normaler Run 3,2–3,4 ms pro Frame und 0,7 ms pro Tick; Spätphase mit 550 Gegnern 2,8 ms (p95 4,6 ms); Lasttest mit 1000 Gegnern 3,8 ms (p95 5,7 ms) und 0,9 ms pro Tick. Unser Run-Code allokiert etwa 24 Bytes pro Frame (Schadenszahlen, HUD-Text, Unitys Zeichen-API); der Rest der rund 0,4 KB pro Frame kommt aus Unity-Paketen. Offen: etwa 1 s Hänger beim ersten Zeichnen (Shader werden übersetzt, gut 0,4 s davon) und rund 0,9 MB Allokation beim ersten Öffnen der Level-up-Karten.
- **DevTools:** Das Cheat-Menü (F1), der Kurztest (`-smoketest [s]`, `-smoketest-stress [n]`, `-smoketest-skip [s]`, `-smoketest-screenshot [pfad]`; meldet Ausreißer mit Profiler-Aufschlüsselung) und der Szenario-Test (`-scenariotest`: spielt per virtueller Tastatur Steuerung, Level-ups, Cheats, Sieg, Tod und Neustart sowie HUD-Infos durch, 73 Prüfschritte; mit `-scenariotest-screenshots [ordner]` speichert er Level-up- und Overlay-Bilder) gibt es nur im Editor und in Development-Builds. Sie finden den `GameBootstrap` über die DontDestroyOnLoad-Szene, nicht über einen Singleton.

## 10. Was M1 bewusst nicht enthält

- Netzwerk für mehrere Spieler, Snapshots, Lobby und Unity-Dienste (M2)
- Rivets Passiv, E und R; Evolutionen; Bonus-Karten; Elites; Fernkampf-Gegner; Mini-Bosse und Boss (M3)
- Vertex-Animation-Texturen, eigene Art und Audio (später)
- Meta-Progression und Speicherstand (M3)
- Tests; die gibt es nur auf Anfrage

## 11. Zur Freigabe

| # | Entscheidung | Vorschlag |
| --- | --- | --- |
| 1 | Spielerbewegung im Netz | Besitzer bewegt lokal, Host prüft (Abschnitt 6) |
| 2 | Neue Module | Game als Composition Root, DevTools für Cheats |
| 3 | UI-Technik | UI Toolkit |
| 4 | Pakete | Liste in Abschnitt 7 |
| 5 | M1-Inhalt | Tabelle in Abschnitt 9, insbesondere Pinwheel, 3 Passive, 3 Nahkampf-Gegner, Rivet ohne E/R |
| 6 | Takte | 30 Hz Simulation, 10 Hz Flowfield, 15 Hz Snapshots als Startwerte |

## 12. Plan M2 – Netzwerk-Prototyp

Status: **freigegeben am 16.12.2026** mit allen Vorschlägen aus 12.12.

**Ziel laut GDD:** Lobby-System (erstellen, Code, Liste, Figurenwahl, Bereit), 2–4 Spieler, gemeinsame EP, synchronisierte Horde, Client-Vorhersage für die eigene Bewegung, Wiederbeleben und Geist-Modus. Dazu aus dem GDD: Regeln für Verbindungsabbrüche und Skalierung nach Spielerzahl, im HUD die Mitspieler-Leiste.

**Ausgangslage nach M1:** Solo läuft schon als Host-Session. Gameplay-Entscheidungen fallen nur auf dem Host, die Level-up-Wahl läuft schon per RPC, Avatare bewegen sich besitzer-autoritativ über `NetworkTransform`, und `HudState` ist so gebaut, dass Clients ihn aus übertragenen Daten füllen können. Was fehlt: Unity-Dienste, Lobby, ein Client, der den Run darstellt (heute existiert der `RunDirector` nur auf dem Host), und alles, was die Horde, Geschosse und Kugeln zu den Clients bringt.

### 12.1 Grundentscheidung: eine Darstellung für Host und Client

Die Darstellung des Runs wird vom `RunDirector` getrennt und bekommt eine eigene Composition Root, die **`RunView`**. Sie läuft auf jedem Rechner, auch auf dem Host, und liest nur Schnittstellen:

| Schnittstelle | Host liefert sie aus | Client liefert sie aus |
| --- | --- | --- |
| `IHordeView` (Positionen jetzt und vorher, Typ, Stufe, Blinken, lebt) | `HordeSimulation` direkt | `HordeReplica`: Snapshot-Puffer mit Interpolation |
| Geschosse (`ProjectileSystem` als Datenquelle des `WeaponRenderer`) | Host-Geschosse | eigenes `ProjectileSystem` im Modus „nur Darstellung“, gefüttert aus Abschuss-Ereignissen |
| EP-Kugeln | Host-Kugeln | `XpOrbReplica` aus Entstehen-/Einsammeln-Ereignissen |
| `HudState` | aus replizierten Daten (siehe 12.4), auf dem Host genauso | aus replizierten Daten |

Damit gibt es für HUD, Kopfanzeigen, Level-up-Bildschirm und Schadenszahlen genau einen Weg. Der Host spart sich nur den Umweg über Snapshots für Horde und Geschosse, die er ohnehin im Speicher hat. Renderer und Views bleiben, wie sie sind; sie bekommen nur die Schnittstelle statt der konkreten Simulation.

### 12.2 Sessions, Lobby und Ablauf

- **Pakete:** Multiplayer Services (`com.unity.services.multiplayer`, bringt Sessions mit Lobby und Relay) und Authentication. Anmeldung anonym; die `PlayerId` der Authentifizierung ist die stabile Spieler-ID (wichtig für Wiederverbinden).
- **`SessionService`** bekommt hinter derselben Schnittstelle: Session erstellen (bis 4 Spieler, öffentlich oder privat, Relay), per Code beitreten, öffentliche Sessions auflisten, verlassen. Solo ist eine private Session mit einem Platz, also derselbe Weg.
- **Szenenfluss:** Boot → **Lobby** (neue Szene) → Kinderzimmer → Ergebnis → zurück in die Lobby, die Session bleibt bestehen.
- **Lobby-UI** (UI Toolkit wie das HUD): Solo spielen, Session erstellen, Code eingeben, Liste offener Sessions; im Raum Spielerliste mit Figur und Bereit-Status, Code zum Kopieren, Start nur für den Host, wenn alle bereit sind. Figurenwahl zeigt alle Figuren aus der `ContentDatabase`; in M2 ist nur Rivet spielbar.
- **Lobby-Zustand** (Figur, Bereit) liegt in den Spieler-Eigenschaften der Session, nicht in eigenen RPCs. Er ist so auch vor dem Spielstart ohne NetworkObjects verfügbar.
- **Kein Beitritt in einen laufenden Run,** außer als Wiederverbinden (12.7). Die Session wird beim Start gesperrt.

### 12.3 Horde-Replikation

- **Snapshot:** 15 Hz, je Gegner 8 Byte: ID 2 (11 Bit Platz, 5 Bit Generation, damit ein wiederverwendeter Platz nicht als derselbe Gegner interpoliert wird), Position 2 × int16 auf 2 mm relativ zur Kartenmitte (reicht für ±65 m), Typ 1, Stufe und Flags 1 (Elite, Blinken bei Treffer).
- **Interessenbereich:** je Client nur Gegner im Umkreis von 25 m um seine Figur (Wert in `BalanceConfig`). Gegner außerhalb sieht er nicht, weil die Kamera nur etwa 15 m zeigt.
- **Versand:** eigene Nachrichten über den `CustomMessagingManager`, unzuverlässig und sequenziert, je Paket unter 1200 Byte (rund 145 Gegner), Paketkopf mit Snapshot-Nummer und Host-Tick. Der Aufbau läuft in einem Burst-Job pro Client ohne Allokation.
- **Client:** `HordeReplica` hält die letzten Snapshots und rendert rund 100 ms in der Vergangenheit (1,5 Snapshot-Abstände, Wert in `BalanceConfig`), damit ein verlorenes Paket nicht ruckelt. Ein Gegner, der in einem vollständigen Snapshot fehlt, verschwindet.
- **Budget (Startwert, wird gemessen):** 300 Gegner im Umkreis ergeben etwa 2,4 KB je Snapshot und 36 KB/s je Client; der Host sendet bei 3 Clients rund 110 KB/s. Riot hat für 4 Spieler etwa 8× die Solo-Bandbreite gemessen; wir zählen pro Client und Nachrichtentyp mit (`NetStats` im Net-Modul) und zeigen es im DevTools-Overlay.

### 12.4 Zustand, Ereignisse und Befehle

| Was | Weg | Zuverlässig |
| --- | --- | --- |
| Run-Zustand: Phase, Spielzeit, Team-Level, EP-Anteil, Kills, Level-up-Countdown, Wiederanlauf-Faktor | `RunState` (NetworkBehaviour in der Level-Szene) mit NetworkVariables | ja |
| Pro Spieler: Figur, Leben, Gold, Zustand (lebt, am Boden, Geist, getrennt), Loadout (Inhalts-ID und Stufe je Platz), Endwerte der Stats | `PlayerAvatar`: NetworkVariables und eine `NetworkList` für das Loadout; Stats als ein Struct, nur bei Änderung | ja |
| Abschuss | Ereignis je Salve: Waffe, Besitzer, Ursprung, Richtung (uint16-Winkel), Seed; Clients berechnen Tempo, Reichweite und Bündel aus den Daten | gebündelt je Tick, unzuverlässig |
| Treffer für Schadenszahlen | nur die Treffer des jeweiligen Spielers und der Schaden an ihm, gebündelt je Tick | unzuverlässig |
| EP-Kugeln | Entstehen (ID, Position, Wert) und Einsammeln (ID, Sammler) | gebündelt, zuverlässig |
| Level-up-Angebot | gezielter RPC an den einen Client: Kartenliste als Inhalts-IDs mit Art und Warnung | ja |
| Befehle an den Host | Level-up-Wahl (gibt es), Bereit, später Pings | ja |

**Geschosse auf Clients:** Das Darstellungs-`ProjectileSystem` fliegt die Geschosse aus den Abschuss-Ereignissen nach und prüft optisch gegen die interpolierte Horde, damit ein Nagel am ersten Gegner verschwindet und nicht durchfliegt. Schaden macht nur der Host. Abweichungen um einen Gegner sind möglich und gewollt billig.

### 12.5 Koop-Regeln im Run

- **Skalierung:** Gegneranzahl und EP-Bedarf mal 1 / 1,6 / 2,2 / 2,8 nach Spielerzahl (Werte stehen schon in `BalanceConfig`). Die Spielerzahl ändert sich nur, wenn jemand den Run endgültig verlässt.
- **EP:** Einsammeln gibt allen dasselbe; das gibt es schon als Team-Wert.
- **Level-up:** Jeder bekommt eigene Karten, das Spiel steht, bis alle gewählt haben oder 30 s um sind; der Countdown kommt aus dem `RunState`. Wer schon gewählt hat, sieht, wie viele noch fehlen.
- **Gold:** gehört dem Sammler, wird nicht geteilt.
- **Spieler sehen einander:** Kopfanzeigen für alle; Mitspieler-Effekte halbtransparent (Standard 40 %, Einstellung kommt mit dem Optionsmenü, in M2 als Wert in `RunPresentationConfig`).

### 12.6 Am Boden, Wiederbeleben, Geist-Modus

- **Am Boden:** Fällt ein Spieler auf 0 Leben, liegt er am Boden (`Downed`), statt sofort zu sterben. Gegner ignorieren ihn im Flowfield.
- **Wiederbeleben:** Ein Mitspieler steht 10 s im Kreis (Radius als Wert); Unterbrechen pausiert den Fortschritt, er wird nicht zurückgesetzt. Danach 4 s unverwundbar und 50 % Leben. Der Kreis und der Fortschritt sind für alle sichtbar.
- **Geist-Modus:** Wer am Boden liegt, steuert einen Aufziehschlüssel-Geist. Er bewegt sich frei, sammelt EP-Kugeln, macht keinen Schaden und kann nicht getroffen werden. Markieren und Kisten antippen kommen mit Pings (M4) und Kisten (M3).
- **Respawn ohne Wiederbelebung:** nach 15 s + 9 s pro bisherigem Tod, höchstens 60 s, am Geist.
- **Niederlage:** wenn alle gleichzeitig am Boden liegen. Solo heißt das: Tod beendet den Run wie in M1.

### 12.7 Verbindungsabbrüche

- **Mitspieler weg:** Seine Figur steht bis zu 120 s unverwundbar und reglos da. Kommt er mit derselben `PlayerId` zurück, bekommt er seine Figur und seinen Build zurück. Sonst verlässt die Figur den Run, und Gegneranzahl und EP-Bedarf sinken auf die neue Spielerzahl.
- **Host weg:** Das GDD will Pause und 60 s Warten auf die Rückkehr. Mit Host-Autorität liegt der ganze Run im Speicher des Hosts; stürzt er ab, ist der Run nicht wiederherstellbar. Kurze Aussetzer, bei denen der Host-Prozess weiterläuft, ließen sich überbrücken, wenn die Clients der Session neu beitreten. **Vorschlag für M2:** Clients sehen „Host hat das Spiel verlassen“ und landen in der Lobby; die 60-s-Regel kommt später, wenn Multiplayer Services eine Host-Migration mit Zustandsübergabe sauber erlaubt. Das weicht vom GDD ab und braucht deine Freigabe (Frage 2).

### 12.8 HUD

- **Mitspieler-Leiste** links: Porträt, Name, Level, Leben, Zustand (am Boden mit Wiederbelebungs-Fortschritt, Geist mit Respawn-Zeit, getrennt).
- **Level-up:** Hinweis „Warte auf 2 Spieler“, wenn man selbst gewählt hat.
- **TAB-Overlay:** zusätzlich die Builds der Mitspieler (Waffen und Passive mit Stufen), wie im Vorbild.
- Minikarte kommt mit M3.

### 12.9 Werkzeuge und Messung

- **Mehrere Instanzen auf einem PC:** Der Build bekommt Startargumente `-host` und `-join <code>`; so laufen 2–4 Fenster auf einem Rechner.
- **Netz-Simulator:** Unity Transport simuliert Verzögerung, Schwankung und Paketverlust; drei Profile als Daten (gut, mittel, schlecht).
- **Szenario-Test im Netz:** ein Host und ein Client als zwei Prozesse. Der Client prüft: Lobby-Beitritt, Run startet, Horde sichtbar und interpoliert, eigene Bewegung ohne Verzögerung, Level-up-Wahl kommt an, Wiederbeleben, Wiederverbinden.
- **Bandbreite und Takte:** `NetStats` zählt Bytes je Nachrichtentyp und Client; Kurztest und Overlay geben KB/s aus. Ziel ist eine Messung mit 4 Instanzen bei 550 Gegnern.

### 12.10 Reihenfolge

1. Pakete, Unity-Cloud-Verknüpfung, anonyme Anmeldung, `SessionService` mit Sessions; Solo über eine private Session.
2. Lobby-Szene und -UI, Figurenwahl, Bereit, Start für alle; Rückkehr in die Lobby nach dem Run.
3. `RunState` und replizierte Spielerdaten; `HudState` wird überall aus diesen Daten gefüllt (Host eingeschlossen).
4. `RunView` und Schnittstellen; Host stellt darüber dar wie bisher.
5. Horde-Snapshots mit Interessenbereich, `HordeReplica`, `NetStats`.
6. Abschuss-, Treffer- und Kugel-Ereignisse; Darstellungs-Geschosse auf Clients.
7. Koop-Level-up und Skalierung nach Spielerzahl.
8. Am Boden, Wiederbeleben, Geist-Modus, Respawn, Niederlage.
9. Verbindungsabbrüche und Wiederverbinden.
10. HUD: Mitspieler-Leiste, Level-up-Hinweis, Builds im TAB-Overlay.
11. Werkzeuge, Netz-Szenario-Test, Messung mit 4 Instanzen; Doku nachziehen.

Nach Schritt 2 lässt sich zu zweit verbinden, nach Schritt 6 zu zweit spielen.

### Umsetzung M2: Stand

- **Schritt 1 erledigt (16.12.2026):** Multiplayer Services 2.5.1 ist eingebunden (bringt Authentication 3.9.1 mit und hebt Unity Transport auf 2.7.4). Das Projekt ist mit Unity Cloud verknüpft. `SessionService` meldet sich anonym an und erstellt oder betritt Sessions über Relay (`CreateAsync`, `JoinByCodeAsync`, `LeaveAsync`); Multiplayer Services startet Netcode dabei selbst als Host oder Client. Solo startet bis zur Lobby direkt eine private Session mit einem Platz (Name aus `RunPresentationConfig.soloSessionName`). Das Startargument `-profile <name>` wählt ein eigenes Anmeldeprofil, damit mehrere Fenster auf einem PC verschiedene Spieler sind. Der lokale Host ohne Dienste und `BalanceConfig.localPort` sind entfernt. Szenario-Test 73/73 über die echten Dienste.

### 12.11 Nicht in M2

Kombos, Geschenke, Pings, Team-Ultimate (M4); zweite Figur, Kisten, Evolutionen, Elites, Bosse, Minikarte (M3); Steam-Einladungen; echte Client-Vorhersage mit Korrektur (die besitzer-autoritative Bewegung aus Abschnitt 6 bleibt).

### 12.12 Zur Freigabe

| # | Entscheidung | Vorschlag |
| --- | --- | --- |
| 1 | Darstellung | eine `RunView` für Host und Clients über Schnittstellen (12.1) |
| 2 | Host verlässt das Spiel | in M2 Run-Ende mit Rückkehr in die Lobby statt 60 s Warten (Abweichung vom GDD, 12.7) |
| 3 | Unity Cloud | Projekt wird mit Unity Cloud verknüpft (machst du im Dashboard, ich sage dir die Schritte); Kosten: im kostenlosen Rahmen von Relay und Lobby |
| 4 | Gleiche Figur mehrfach | in M2 erlaubt, weil nur Rivet spielbar ist; ob später doppelt erlaubt, ist offen |
| 5 | Geschosse auf Clients | optische Treffer gegen die interpolierte Horde (12.4) |
| 6 | Startwerte | 15 Hz Snapshots, 25 m Interessenbereich, 100 ms Interpolationsverzögerung, Budget 36 KB/s je Client |

## 13. Plan Kampf-Polish (vor M2-Schritt 2)

Status: **freigegeben am 16.12.2026 ohne Ton** (Ton bleibt in M6). Die Lobby (M2-Schritt 2) wartet, bis der Kampf sich gut anfühlt.

**Ziel:** Jeder Treffer, jeder Kill und jeder erlittene Schaden ist sichtbar, ohne dass es bei 1000 Gegnern unlesbar oder langsam wird.

**Ist-Stand:** weißer Trefferblitz, Wackeln, Rückstoß, Schadenszahlen, EP-Kugeln beim Tod. Es fehlen: Todeseffekt (Gegner verschwinden), Einschlag am Trefferpunkt, sichtbarer eigener Schaden, Kamerawackeln; Nägel verschwinden als ganzes Bündel beim Treffer; etwa 2 s Ruckler beim Start; Bloom ist eingestellt, aber das Post-Processing der Kamera ist aus.

### 13.1 Aufbau

- **Kampf-Ereignisse (`CombatEventStream`, Core):** Listen für Treffer (Ort, Richtung, Quelle, Besitzer, Krit), Tode (Ort, Richtung, Typ, Stufe), Schüsse (Ort, Richtung, Quelle, Besitzer) und Geschoss-Enden (Ort, Richtung, Tempo, Flugweg, Quelle, Besitzer). Auf dem Host füllt die Simulation sie pro Tick; in M2 füllen sie auf Clients die Netzwerk-Ereignisse aus 12.4. Die Darstellung liest nur diesen Strom und leert ihn einmal pro Frame. Schadenszahlen lesen ebenfalls von dort.
- **Effektsystem (`EffectSystem`, Core):** Partikel in NativeArrays, ein Burst-Job pro Frame, Zeichnen über `InstancedBatch` je Effekt. Kein ParticleSystem. Effekte sind Daten (`EffectDefinition`): Anzahl, Lebensdauer, Tempo, Kegel, Auftrieb, Schwerkraft, Bremsung, Größe über die Lebensdauer, Drehung, Farben (HDR), Mesh und Material, eigenes Budget. Gesamtbudget in der Darstellungs-Config; was darüber hinausgeht, wird verworfen.
- **Effekt-Shader (`Toypocalypse/InstancedEffect`):** unbeleuchtet, transparent oder additiv, Farbe und Deckkraft pro Instanz. Effekte von Mitspielern mit 40 % Deckkraft (`teammateEffectAlpha`).
- **Daten:** `EnemyDefinition.deathEffect`, `WeaponDefinition.impactEffect` und `muzzleEffect`, Darstellungs-Config für Todes-Pop, Spieler-Trefferblitz, Kamerawackeln, Warnrand bei wenig Leben, Effekt-Budget und Post-Processing.
- **Spieler-Feedback** hängt am replizierten Leben des Avatars (Leben sinkt → Blitz, Zahl, Wackeln). Es funktioniert damit auf jedem Rechner ohne eigenes Ereignis.

### 13.2 Reihenfolge

1. Ereignisstrom und Effektsystem; aktive Partikel und Kosten im Cheat-Menü.
2. Gegner-Tod: Pop (bläht sich kurz auf und schrumpft weg, nur Darstellung, Ringpuffer im `HordeRenderer`) und Wolke aus Füllwatte und Konfetti; Elites größer.
3. Treffer: Stauchen im Shader zusätzlich zum Blitz, Funken am Einschlag in Waffenfarbe, Rückstoßwerte prüfen.
4. Spieler: roter Blitz an der Figur, rote Schadenszahl, roter Rand unter 30 % Leben, leichtes gedeckeltes Kamerawackeln bei eigenem Schaden. Keine Unverwundbarkeit nach Treffern (GDD sieht keine vor).
5. Waffen: restliche Nägel fliegen nach einem Treffer bis zum Einschlag weiter, Bloom an (nur HDR-Farben leuchten), Mündungsblitz, Bewegungsspur beim Windrad.
6. Ruckler: Shader beim Laden aufwärmen, Allokation beim ersten Level-up abbauen.
7. Szenario-Test um Effekt-Prüfungen und Screenshots erweitern, Stress mit 1000 Gegnern messen (p95 soll unter etwa 6 ms bleiben).


## 14. Rivet komplett (Passiv, E, R, Evolution)

Ziel: Rivet spielt sich wie im GDD beschrieben, bevor weitere Figuren und Features kommen. Die Bausteine sind so gebaut, dass die Fähigkeiten der übrigen sieben Figuren als Daten darauf aufsetzen.

### 14.1 Bausteine

- **Fähigkeiten als Daten (`AbilityDefinition`, Player):** Slot, Verhalten (`AbilityBehaviorKind`), Abklingzeit, Ladungen, Schaden mit Zuwachs pro Level, Radius, Reichweite, Dauer. Für Projektile zusätzlich Anzahl, Kegel, zufällige Richtungen, Reichweiten-Streuung, Tempo, Kurvenstärke, Aufladezeit, Hinrichtungsbonus und Rückstoß; für Kill-Serien Auslöse-Kills, Elite-Auslöser, Buff-Modifikatoren und Modifikatoren pro bisheriger Auslösung. Dazu die Optik (Mesh, Material, Auflade-, Mündungs-, Spur-, Treffer- und Explosionseffekt, Kamerawackeln).
- **Verhalten:** `Projectiles` (Ear Rockets, Mega Nail) und `KillStreakBuff` (Fully Wound). Neue Fähigkeiten wählen ein Verhalten und liefern Werte; ein neues Verhalten entsteht nur, wenn eine Figur eines braucht.
- **`AbilitySystem` (Player, nur Host):** Tastendruck → Anfrage; der Tick prüft Freischalt-Level (E ab 3, R ab 6, Balance-Config), Ladungen und Abklingzeit (läuft mit `(100 + Abklingtempo) / 100`, wirkt also sofort auf laufende Abklingzeiten), Aufladezeit, dann Feuern. Zufall pro Spieler aus dem Run-Seed.
- **Gemeinsame Pipeline mit Waffen:** Fähigkeiten-Projektile laufen durch das `ProjectileSystem`, Explosionen durch das neue `BlastSystem` (Burst-Job über den Spatial Hash, Treffer gehen in die normalen Gegner-Treffer). `IProjectileLook` lässt Waffen und Fähigkeiten dieselben Renderer und Effekt-Tabellen nutzen.
- **Trefferregeln:** `ProjectileSpawn` und `BlastRequest` tragen eine Schadensobergrenze (nach Hinrichtungsbonus, vor Krit) und Treffer-Flags; `CombatFlags.TrueDamage` lässt die Horde die Rüstung überspringen.
- **Projektil-Erweiterungen:** Explosionsradius (explodiert am ersten Gegner, an Hindernissen und am Reichweitenende), Kurvenflug, Hinrichtungsbonus nach fehlendem Leben, verminderter Schaden nach dem ersten Durchschlag.
- **Kill-Zuordnung:** `EnemyDeath.Owner` sagt, wer getötet hat; Fully Wound zählt nur eigene Kills.
- **Netz:** Clients schicken nur den Tastendruck mit Zielrichtung (`UseAbilityRpc`). Der Host schreibt einen kompakten `AbilityStatus` (Abklingzeiten in 63 Stufen, Ladungen, Aufladen, Buff-Rest, Kill-Zähler) als NetworkVariable; das HUD liest nur diesen Wert, auf Host und Client gleich.
- **Buff-Abklingen:** Der Buff fällt in 20 Stufen (Balance-Config), damit sich Stats und replizierte Werte nur wenige Male pro Buff ändern.
- **HUD:** Abklingzeit als Abdunklung, Kill-Zähler am Passiv, Leuchtrand während Buff und Aufladen.

### 14.2 Rivets Werte

| Teil | Werte |
|---|---|
| Fully Wound | 70 Kills oder 1 Elite → 8 s +150 Abklingtempo, +2,5 % Tempo je Auslösung im Run (die aktuelle zählt mit), klingt ab. Quelle `Temporary` |
| Nail Volley | 3 → 7 Salven, Projektilanzahl gibt zusätzliche Salven (nicht parallele Schüsse) |
| Ear Rockets | 9 Raketen (+ Projektilanzahl), 90°-Kegel, zufällige Richtungen, Explosion Radius 300, 49 (+6/Level), 8 s |
| Mega Nail | 1 Riesen-Nagel, explodiert am ersten Gegner, Radius 600, 450 (+50/Level), +0–200 % nach fehlendem Leben, höchstens 1500 (+30/Level) vor Krit, echter Schaden, 50 s |
| Rapid Nailer | 7 Salven, 1,25 s, Nägel durchschlagen, 8 + 40 % Schaden an weiteren Zielen (Batterie) |

### 14.3 Abweichungen und Annahmen

- Wo Video und Swarm-Wiki sich widersprechen, gilt das Video (Entscheidung Nick, 16.12.2026). Aus dem Wiki übernommen ist, was das Video nicht zeigt: Projektilanzahl, Schadensobergrenze und echter Schaden. Das Wiki nennt außerdem 0,75 s Wirkzeit für beide Fähigkeiten, Raketen mit 2200 Reichweite und Tempo 1800 sowie keinen Rückstoß; das ist bewusst nicht übernommen.
- Werte, die das GDD nicht nennt, stammen aus dem Referenzvideo: Raketen fliegen 3–5 m (Reichweite 500, Streuung 40 %) mit leichter Kurve, Mega Nail lädt 0,4 s und quert den Bildschirm in etwa einer Sekunde (Reichweite 3000, Tempo 2800). Alles in den Daten einstellbar.
- Der Elite-Auslöser von Fully Wound ist angelegt, wirkt aber erst, wenn Elites spawnen (M3).
- Evolution: Im echten Run braucht sie die Bonuskarte, die Elites und Mini-Bosse fallen lassen (M3). Bis dahin gibt es den Cheat „Evolve ready weapons“ (Waffe auf Level 5 plus Batterie).
- Der Koop-Zusatz (Nagelsalve lädt Gegner auf, Mitspieler ziehen Rivet auf) braucht ein Status- und Kombo-System und kommt mit dem Coop-Modul.

### 14.4 Inhalt erzeugen

`RivetKitSetup` (Teil des Content-Setups) legt `Data/Abilities/FullyWound`, `EarRockets`, `MegaNail`, `Data/Weapons/RapidNailer`, die Effekte und Materialien an und füllt nur leere Slots bei Rivet und Nail Volley. Bestehende Assets werden nie überschrieben.

## 15. Figuren-Modelle aus Blender (Rivet als erste Figur)

Ziel: Figuren sind echte Assets mit Skelett und Animations-Clips, gebaut per Skript in Blender 4.5 LTS, damit sie reproduzierbar sind und ein Artist sie später ersetzen oder verfeinern kann, ohne Code zu ändern.

### 15.1 Pipeline

- **Quellen:** `Art/Blender~/toykit.py` (gemeinsame Bausteine) und `Art/Blender~/build_<Figur>.py`. Ordner mit `~` ignoriert Unity, damit es `.py` und `.blend` nicht selbst importiert.
- **Ausführen:** `blender -b --factory-startup -P Assets/_Project/Art/Blender~/build_rivet.py`.
- **Ausgabe:** `Art/Characters/<Figur>/<Figur>.fbx` (Mesh, Skelett, ein Take pro Clip), `Source~/<Figur>.blend` und Vorschaubilder, dazu die gemeinsame Paletten-Textur `Art/Palette/ToyPalette.png`.
- **Stil (GDD):** Low Poly mit harten Kanten, Farben aus einer gemeinsamen Palette (eine Zelle pro Farbe, Punktfilter), zwei Materialien für alle Spielzeuge: `Toy` und `ToyGlow` (Emission für Augen und Ähnliches).
- **Formen:** Facettierte Teile wie Rivets Helmkopf entstehen als konvexe Hülle aus Hand-Punkten (`ToyModel.hull`); Gesichtsteile werden per Strahl auf die Hülle gesetzt.
- **Skelett:** Jedes Teil hängt starr an einem Knochen wie die Teile eines echten Spielzeugs. Rollen statt fester Namen: Unterkörper (`root`, trägt Hüfte und Füße), Oberkörper (`spine`), nachschwingende Teile (Ohren), Mündung, Buff-Knochen (Schlüssel). Rivet hat zusätzlich einen `eyes`-Knochen unter dem Kopf; die Clips skalieren ihn zum Blinzeln und Zukneifen. Federbeine dehnen sich in Blender per Constraint zum Fuß; der Export backt das in die Clips.
- **Unity-Import (`ToyModelSetup`, Teil des Content-Setups):** Generic Rig, Clip-Namen ohne Armature-Präfix, Loops für Idle, Run, MegaNailCharge und Wound, Material-Remap auf die Toy-Materialien, Größenprüfung, Ausrichtung nach der Mündung (Vierteldrehungen), zwei Masken, Animator Controller, Prefab mit `ToyRig` und `ToyAnimationDriver`. Füllt `modelPrefab` der Figur, überschreibt nichts.

### 15.2 Animator

| Ebene | Art | Inhalt |
|---|---|---|
| Base | Override | Idle, Run (Tempo und Richtung über `RunRate`, negativ = rückwärts), Death |
| Actions | Override, Maske Oberkörper | EarRockets, MegaNailCharge (solange `Charging`), MegaNailFire |
| Additive | Additiv | Shoot (Rückstoß je Salve), Hit |
| Key | Override, Maske Schlüssel | Wound, Gewicht folgt dem Passiv-Buff |

Write Defaults ist auf den oberen Ebenen aus, damit deren leere Zustände den Körper darunter nicht überschreiben.

### 15.3 Laufzeit

- **`ToyAnimationDriver`** liest nur, was jeder Rechner hat: Position (daraus Tempo), `AimDirection`, `IsDead`, `AbilityStatus` (Aufladen, Buff) und Leben (Treffer). Kein eigener Netzverkehr.
- **Prozedurale Schicht nach dem Animator:** Körper dreht zur Zielrichtung, Unterkörper bis 60° zur Laufrichtung, Oberkörper zurück zum Ziel (Twin-Stick); über 115° Abweichung läuft der Run-Clip rückwärts. Ohren schwingen per gedämpfter Feder gegen die Beschleunigung.
- **Gesten:** `IProjectileLook.Gesture` (Signaturwaffe → Attack, Fähigkeit 1 → Ability1, Ultimate → Ultimate) wird aus vorhandenen Daten abgeleitet; das `CombatFeedback` spielt sie beim Schuss-Ereignis des Besitzers ab.
- **Figur am Avatar:** Der Host schreibt `CharacterId`; das Modell kommt unter `VisualRoot`, der Platzhalter wird ausgeblendet, das Umkippen beim Tod übernimmt der Death-Clip. Das Modell wird vor dem Trefferblitz eingesetzt, damit der Blitz es erfasst.
- **Offen:** Clients setzen das Modell selbst ein, sobald M2-Schritt 2 die Darstellung auf Clients bringt (`CharacterId` ist schon repliziert). Gesten auf Clients brauchen dann die Schuss-Ereignisse dort.
