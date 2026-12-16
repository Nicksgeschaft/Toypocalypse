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
| hinzufügen | Multiplayer Services (Lobby, Relay), Authentication, Cloud Save | M2/M3 |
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
