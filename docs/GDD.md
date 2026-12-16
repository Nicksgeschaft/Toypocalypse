# Toypocalypse – Game Design Document

Dec 14, 2026 · @Nick · Version 0.1

## Vision & Pitch

Toypocalypse ist ein Koop-Bullet-Heaven für 1–4 Spieler in Unity, dessen Kern-Gameplay 1:1 dem Modus *Swarm* aus League of Legends folgt – mit komplett eigenem Setting, eigenen Figuren, eigenen Assets und einem deutlich stärkeren Koop-Teil.

**Pitch:** Lebendige Spielzeuge verteidigen das Kinderzimmer gegen Monster, die aus Konsolen, Handys und Bildschirmen kriechen. Jeder Sieg holt ein Stück echtes Spielen zurück.

**Was gleich bleibt wie in Swarm**

- Laufen mit WASD, Waffen feuern automatisch, zwei aktive Fähigkeiten plus eine passive Fähigkeit pro Figur
- Überleben bis 15:00, dann Boss besiegen; ein Run dauert real 20–25 Minuten
- Gemeinsame EP, Level-up pausiert das Spiel und bietet 3 Karten (Waffen oder Passive)
- 5 Waffenplätze, Waffen bis Stufe 5, Evolution über das passende Passiv
- Gold bleibt nach jedem Run, dauerhafte Upgrades im Menü, Ziele schalten Inhalte frei
- Vier Level in fester Reihenfolge, je mit einer Megastruktur und einem Boss

**Was wir anders machen**

- Eigenes Setting und eigene Assets, keine Inhalte aus League
- Koop ist der Kern statt Beiwerk: Kombos zwischen Waffen, Team-Fähigkeiten, Koop-Türme, kein Herumsitzen beim Tod (Abschnitt „Koop“)
- Keine Boost- oder Quest-Türme (Miss-Fortune- und Yuumi-Pendant) in Version 1

**Plattform:** PC (Windows), Release zuerst auf itch.io; Online-Koop über Lobby mit Code. Das Spiel braucht immer eine Internetverbindung, auch solo. Spielsprache ist nur Englisch; die deutschen Namen in diesem Dokument sind Arbeitstitel.

## Setting & Ton

Die Spielzeuge eines Kinderzimmers kämpfen gegen den **Glitch**: digitale Spielemonster, die aus dem Fernseher, der Konsole und dem Tablet ins Haus quellen und alles in Pixel, Polygone und Ladebalken verwandeln. Wer gewinnt, holt das Zimmer Stück für Stück ins Analoge zurück.

**Ton:** bunt, verspielt, leicht ironisch – Toy-Story-Gefühl trifft Retro-Game-Parodie. Kein Horror, keine Kritik am Spielen an sich: die Monster stehen für die nervigen Seiten moderner Spiele (Lootboxen, Pop-up-Werbung, Lag, Energie-Timer, Daily-Login).

**Visueller Kontrast als Lesbarkeitsregel**

- Spielzeuge: warme Materialien (Stoff, Holz, Blech, Plastik), weiche Formen, handgemachte Details wie Nähte und Kratzer
- Glitch-Monster: kühle Neonfarben, harte Kanten, Pixel- und Polygon-Look, Scanlines, flackernde Umrisse
- So erkennt man in einer Horde von 500 Gegnern sofort, was Freund und was Feind ist

**Maßstab:** Die Kamera ist auf Spielzeughöhe. Möbel sind Gebirge, ein Teppich ist eine Stadt, eine Murmel ist ein Felsbrocken.

**Art-Stil: Low Poly mit warmen Farben, ähnlich Albion Online und Synty-Packs. Qualitätsanspruch AAA, trotz kleinem Team.** Klare Silhouetten, wenige Polygone, Farben aus einer gemeinsamen Paletten-Textur. Spielzeuge bekommen warme, matte Farben und sichtbare Bauteile (Nähte, Nieten, Räder), Glitch-Monster kühle Neonfarben und flackernde Emission. Das hält die Horde günstig und lesbar.

**Erzählweise:** keine Zwischensequenzen in Version 1. Story kommt über Level-Design, Boss-Intros und kurze Sprüche der Figuren (Show statt Tell).

## Core Loop

```mermaid
flowchart LR
    A[Laufen, ausweichen] --> B[Gegner besiegen] --> C[EP sammeln] --> D[Level-up: 1 von 3]
    D -- nächste Welle, stärkere Gegner --> A
    D -- nach mehreren Level-ups --> E[Stufe 5 + Passiv] --> F[Evolution per Karte] --> G[Boss bei 15:00] --> H[Gold → Upgrades]
    H -- nächster Run, dauerhaft stärker --> A
```

Im Run dreht sich alles um Laufen, Sammeln und Level-ups; der Build wächst bis zur Evolution und zum Boss. Nach jedem Run, ob Sieg oder Niederlage, wird Gold in dauerhafte Upgrades gesteckt.

## Steuerung, Kamera, Stats

Gesteuert wird wie in Swarm: Laufen ist die Hauptaufgabe, Waffen feuern von selbst, nur die Fähigkeiten brauchen Eingaben.

| Aktion | Tastatur/Maus | Controller |
| --- | --- | --- |
| Laufen | WASD | linker Stick |
| Zielen (manuell) | Maus | rechter Stick |
| Auto-Zielen an/aus | C | rechter Stick drücken |
| Fähigkeit 1 (ab Level 3) | E | RB |
| Ultimate (ab Level 6) | R | RT |
| Ping / Koop-Signal | mittlere Maustaste | LB |
| Scoreboard | Tab | Select |
| Auto-Laufen an/aus | F | linken Stick drücken |

**Kamera:** Top-down, schräg von oben (ca. 55°), feste Rotation, pro Spieler eigene Kamera, die etwa 22 m in der Breite zeigt (Startwert, per Test festlegen). Kein Nebel des Krieges.

**HUD:** Oben in der Mitte steht die Spielzeit, während der Level-up-Wahl an derselben Stelle der Countdown; oben rechts Kills und Gold. Unten in der Mitte sitzt das Spieler-Panel: Porträt mit Level, darüber die Passive (3–6 Plätze), daneben Figuren-Passiv, Fähigkeit 1 und Ultimate (gesperrt bis Level 3 bzw. 6) und die 5 Waffenplätze mit der Signaturwaffe vorn, Stufen als Punkte, darunter die Lebensleiste mit Zahl. Die EP-Leiste ist eine dünne Linie am unteren Bildrand. Fährt die Maus über eine Waffe oder ein Passiv, zeigt ein Tooltip Stufe, Beschreibung und bei Waffen, womit sie evolvieren. TAB (Gamepad: Select) gedrückt halten zeigt die Werte der Figur und die Evolutions-Legende (Waffe + Passiv = Evolution, Besitz hervorgehoben). Über jedem Spieler stehen Name, Level und eine kleine Lebensleiste. Später kommen Minikarte und Mitspieler-Leiste (M2) dazu.

**Auto-Zielen:** wählt das nächste Ziel in Reichweite; manuelles Zielen zeigt mit Maus oder Stick. Normale Waffen zielen immer automatisch, Signaturwaffen folgen der Zielrichtung.

**Ohne Taste:** Megastrukturen bedient man durch Hineinstellen, Bonus-Karten sammelt man durch Drüberlaufen.

**Basiswerte (aus Swarm übernommen, Einheiten in Unity: 100 Swarm-Einheiten = 1 m)**

| Stat | Startwert | Art |
| --- | --- | --- |
| Bewegungstempo | 3,5 m/s | Prozent |
| Aufsammelradius | 1,0 m | Prozent |
| Krit-Chance | 5 % | flach |
| Krit-Schaden | 200 % | Prozent |
| Max. Leben | je Figur | flach (Passiv), Prozent (Meta) |
| Rüstung | je Figur | flach |
| Regeneration | 0 Leben/s | flach |
| Schaden | 100 % | Prozent |
| Abklingtempo | 0 | flach |
| Projektilanzahl | +0 | flach |
| Fläche | 100 % | Prozent |
| Dauer | 100 % | Prozent |
| EP-Gewinn | 100 % | Prozent |
| Gold-Gewinn | 100 % | Prozent |

**Stapel-Regeln**

1. Flache Werte addieren sich auf den Grundwert (zwei Stufen Füllwatte = +300 Leben).
2. Prozente aus derselben Quelle addieren sich (zwei Stufen Schärfer = +20 %, nicht ×1,21).
3. Verschiedene Quellen multiplizieren sich: Passive im Run, Meta-Upgrades, Augmente und Figuren-Passiv sind je eine Quelle. Beispiel: Passiv +20 %, Meta +30 %, Augment +40 % = 1,2 × 1,3 × 1,4 = ×2,18.

**Rüstung** (Formel aus League): erlittener Schaden = Schaden × 100 / (100 + Rüstung), Reduktion höchstens 75 %. Jeder weitere Punkt Rüstung bringt dadurch weniger.

**Abklingtempo** (Formel aus League): Abklingzeit = Basis × 100 / (100 + Abklingtempo). 100 Abklingtempo halbieren die Abklingzeit.

## Spielfiguren

Acht Spielzeuge. Rivet ist die Startfigur; Bathy und Knuckle sind die ersten beiden Freischaltungen und solo früh erreichbar. Jedes hat eine Signaturwaffe, eine passive Fähigkeit, Fähigkeit 1 (ab Level 3) und eine Ultimate (ab Level 6), jeweils 1:1 nach seinem Swarm-Vorbild. Dazu kommt ein kleiner **Koop-Zusatz** (Tabelle unter den Stilregeln).

| Spielzeug | Vorbild | Leben / Rüstung | Passiv | Signaturwaffe (Stufe 1 → 5) | Evolution (nötiges Passiv) | Fähigkeit 1 (E) | Ultimate (R) | Freischaltung |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Knuckle, Kuschelgorilla | Leona | 1000 / 25 | Champion-Herz: Fläche wächst mit Rüstung (0,03 %), Leben (0,001 %) und Regeneration (0,075 %) | Stoffarm-Hieb: Schlag im Kegel nach vorn (550 Reichweite, 38°), 40 → 180 + 300 % Rüstung, Abklingzeit 2,75 → 1,75 s | Champion-Runde: Reichweite 850, Abklingzeit 1,5 s, 180 + 300 % Rüstung; Treffer sind 7 s „angezählt“, Schaden von Knuckles anderen Waffen oder von Mitspielern löst 300 Bonusschaden aus (Blechhaut) | Deckung: +100 % Rüstung und Schild 25 % Max. Leben für 3 s; Gegner im Radius 300 nehmen dabei 288 (+32/Level) pro s; bei Ende Explosion (Radius 400) 160 (+15/Level), dann 2 s erneut Schild; 17 s | K.-o.-Schlag: Faust schlägt nach 0,6 s im Zielgebiet ein (Radius 500), 180 (+20/Level), 3 s Betäubung, danach 12 s Schadenszone; 80 s | 2. Freischaltung, Bedingung offen |
| Bathy, Gummi-Oktopus | Seraphine | 1000 / 0 | Echo im Wasser: 25 % Chance, dass Waffen-Geschosse nach 0,25 s wiederholt werden | Blasenwelle: Wellen aus Seifenblasen im Bogen in Zielrichtung (900 Reichweite), jede trifft alle durchquerten Gegner und verlangsamt um 80 % für 4 s; 1 → 5 Wellen, 90 → 170, Abklingzeit 3 → 2 s | Strudel-Echo: 6 Wellen, 190, prallen am Ende zurück zu Bathy und treffen erneut; 2 s (Passiv offen) | Blasenschild: Schild 345 (+5/Level) für Bathy und Verbündete im Radius 800 für 3 s, +100 % Tempo, solange er hält; 16 s | Saugnapf-Sprechstunde: 1,25 s Wirken, Team 3 s unverwundbar, alle Gegner werden 2,5 s festgesaugt, danach Druckwelle 180 (+20/Level), stößt weg; 90 s | 1. Freischaltung, Bedingung offen |
| Rivet, Aufzieh-Kaninchen | Jinx | 1000 / 0 | Voll aufgezogen: nach 70 Kills oder 1 Elite 8 s lang +150 Abklingtempo und +2,5 % Tempo je bisheriger Auslösung, klingt ab | Nagelsalve: Salven elektrischer Nägel in Zielrichtung (1500 Reichweite, Breite 90, Tempo 3500), jede trifft den ersten Gegner; 3 → 7 Salven (+ Projektilanzahl) à 20 im Abstand von 0,2 s, alle Salven eines Feuerstoßes in dieselbe Richtung, jede Salve sieht aus wie 4 Nägel hintereinander (cyan und gelb, nur Optik, ein Treffer pro Salve), die die Lücke bis zur nächsten Salve füllen, sodass ein Feuerstoß wie ein durchgehender Strom wirkt; Abklingzeit 2,5 s ab Beginn des Feuerstoßes | Nagel-Dauerfeuer: 7 Salven, Abklingzeit 1,25 s, Nägel durchschlagen (8 + 40 % Schaden an weiteren Zielen) (Batterie) | Ohren-Raketen: 9 Raketen (+ Projektilanzahl) im 90°-Kegel, fliegen in zufällige Richtungen, explodieren im Radius 300 für 49 (+6/Level); 8 s | Mega-Nagel: ein Riesen-Nagel, explodiert am ersten Gegner (Radius 600), 450 (+50/Level), +0–200 % nach fehlendem Leben des Ziels, höchstens 1500 (+30/Level), echter Schaden (ignoriert Rüstung); 50 s | Start |
| Clatterjaw, Nachzieh-Krokodil | Riven | 1000 / 20 | Holzpanzer: +0–15 % Schaden je nach Entfernung; Schild aus 25 % des verursachten Schadens, zerfällt in 1 s | Anlauf-Biss: lädt 8 pro 25 gelaufene Einheiten (max. 100), dauerhaft +5 → 25 % Tempo; bei 100 Ladung Sprint (+75 %) und Biss im Radius 650, 65 → 245, jeder 2. Biss schleudert 0,55 s hoch | Volldampf-Biss: zweiter Aufprall nach 0,4 s, je 290, +25 % Tempo (Passiv offen) | Rammsprung: Dash 250, Aufprall Radius 250, 135 (+15/Level), 2 s Betäubung; 8 s | Entgleist: 15 s +100 % Tempo, verstärkter Biss, Rammsprung sofort bereit; jeder Dash schickt eine Holzsplitter-Welle rundum, 90 (+10/Level); 100 s | 500 Gegner mit Nahkampfwaffen besiegen |
| Jack Zero, Schachtelteufel | Illaoi | 1500 / 15 | Überraschung für alle: Verbündete in der Nähe jeder Box bekommen +10 Leben/s pro Box | Kisten-Schlag: Schlag auf den Boden (Radius 300), 125 → 275; dort springt eine Box mit Feder auf, die 8 → 10 s lebt und alle 3 s zum nächsten Gegner schlägt (800 × 300), 70 → 120; Abklingzeit 5 → 4 s | Riesen-Überraschung: Boxen leben 12 s, Krit-Chance = Chance auf Riesen-Box mit doppeltem Schaden; 4 s (Passiv offen) | Federhieb: Feder schlägt in einer Linie (825 × 210), 100 (+5/Level), 1,5 s hochgeschleudert, am Ende neue Box; 2 Ladungen, je 12 s | Kiste auf!: Sprung mit Schockwelle (Radius 500), 490 (+10/Level), 8 s +150 Abklingtempo, 6 Boxen rundum; 90 s | Level 2 auf Story beenden |
| Crash, Stunt-Dummy | Briar | 1200 / 15 | Crashtest: bis +60 % Schaden und +100 % Tempo je nach fehlendem Leben | Rollschuh-Kick: zwei 200°-Bögen (Radius 300, +10 → 50 %), 25 → 145 + 5 % Max. Leben, Abklingzeit 2 → 1,6 s | Totalschaden: Radius 400, 145 + 5 % Max. Leben, Kratzer-Blutung 8 s, 40 pro Stapel/s (Füllwatte) | Stuntrausch: Dash, 6 s Rausch mit 25 % weniger Schaden (50 % unter halbem Leben), greift automatisch an, jeder Treffer heilt 10 (+5 % fehlendes Leben), Signatur +250 Abklingtempo; erneut drücken: Jubelschrei 95 (+5/Level), heilt 40 % Max. Leben; 17 s | Kanonenstart: schießt sich zu einem beliebigen Punkt der Karte, unverwundbar im Flug, Explosion (Radius 575) 140 (+10/Level), danach verstärkter Rausch; 120 s | 3 Waffen auf Stufe 5 in einem Run |
| Maribel, Marionetten-Ballerina | Aurora | 1000 / 0 | Fadenpuppen: alle 7 Level folgt eine kleine Puppe ihrem Weg, 18 (+2/Level) Schaden, verlangsamt und vernäht 4 s | Nadelflug: Nadeln fliegen rundum, lassen sich zum Cursor lenken, jeder Durchgang trifft und vernäht 10 s; jeder 3. Einsatz zieht die Fäden fest für Bonusschaden; 1/2/2/3/3 Nadeln, 20 → 60, Festziehen 110 → 210, Abklingzeit 3 s | Nähkorb: 6 Nadeln, 60, Festziehen 235 + Explosion 150 (vermutlich Sternsticker) | Pirouette: Dash, 2,5 s unverwundbar und +25 % Tempo, Durchgangsschaden 70 (+10/Level), keine Signatur währenddessen; 15 s | Puppenbühne: Sprung, Puls 135 (+15/Level), Bühne 8 s mit +200 Tempo; am Rand springt sie zur Gegenseite, Rand 90 (+10/Level) und 1,5 s Betäubung; 90 s | 10 Mitspieler wiederbeleben |
| Gale, Stoffdrache | Yasuo | 1000 / 10 | Im Wind: +15 % Krit-Chance | Windböe: Schwung 25/s, 100 pro Dash, 3 pro Krit; bei 100 Wirbelwinde rundum, 1/3/3/5/5 à 120/120/150/150/180 | Sturmfront: 5 Wirbel à 180, verweilen und hinterlassen Sturmfelder mit 250/s (Glückswürfel) | Sturzflug: Dash, Schild 150 (+10 % Max. Leben) für 1,75 s, Durchgang 45 (+5/Level), Endschlag 95 (+5/Level); 3 Ladungen, je 10 s | Windwand: Wand fliegt 5 s nach vorn, für Gegner unpassierbar, schleudert hoch, zerstört Geschosse; 25 s | Level 3 auf Hard beenden |

Die acht Figuren sind Entwürfe, nicht festgelegt. Sie zeigen den Stil, in dem alle Spielzeuge gebaut werden.

**Stilregeln für Spielzeuge**

- Ein klares, altes Spielzeug-Vorbild (Aufziehtier, Schachtelteufel, Nachziehtier, Marionette) statt eines generischen Helden
- Ein Makel mit Geschichte: zerkratzt, kaputt, Fäden abgeschnitten, passt nicht mehr in die Box
- Eine kleine Selbsttäuschung oder Vergangenheit als Persönlichkeit (hält sich für einen Tiefseearzt, ehemaliger Boxchampion)
- Der Kampfstil kommt direkt aus dem Spielzeug: Ohren als Zielsystem, Aufziehschlüssel als Tempo, Räder als Anlauf
- Ein kurzer, englisch klingender Name, der zum Material oder zur Bewegung passt (Rivet, Clatterjaw, Gale)
- Jede Figur hat mindestens eine Mechanik, die Mitspieler direkt nutzen können

**Balancing-Vorbild aus Swarm**

Jedes Spielzeug ist ein Swarm-Champion in neuer Verpackung: Mechanik und Zahlen von Signaturwaffe, Evolution, Passiv, E und R sind 1:1 übernommen, nur Optik, Namen und Thema sind neu. Swarm-Figuren haben keine Grund-Regeneration. Werte in Swarm-Einheiten, „Level“ = Spielerlevel im Run. Das Wiki ordnet die Fähigkeiten keinen Tasten zu; E ist jeweils die mit kurzer, R die mit langer Abklingzeit. Das nötige Passiv für die Evolution nennt das Wiki nur als Symbol; wo es unklar ist, steht „offen“.

Zusätzlich zum Swarm-Kit testen wir kleine Koop-Zusätze, getrennt vom Kit, damit das Balancing des Vorbilds erhalten bleibt:

| Spielzeug | Koop-Zusatz (neu, zum Testen) |
| --- | --- |
| Knuckle | trägt gefallene Verbündete huckepack, die Wiederbelebung läuft dabei weiter |
| Bathy | Blasenwelle macht Gegner „nass“ für Kombos |
| Rivet | Nagelsalve macht Gegner „geladen“; Mitspieler können ihn im Vorbeilaufen aufziehen (löst „Voll aufgezogen“ aus) |
| Clatterjaw | Mitspieler springen bei „Entgleist“ als Waggons auf |
| Jack Zero | Boxen heilen das ganze Team (schon im Kit) |
| Crash | prallt er an einem Mitspieler ab, bekommen beide 3 s +30 % Tempo |
| Maribel | „vernäht“ zählt als „klebrig“ für Kombos |
| Gale | Windböe macht Gegner „gewirbelt“ für Kombos |

Xayah ist noch frei für ein 9. Spielzeug.

Quellen: Swarm-Seiten im LoL-Wiki: [Jinx](https://wiki.leagueoflegends.com/en-us/Swarm/Jinx), [Leona](https://wiki.leagueoflegends.com/en-us/Swarm/Leona), [Seraphine](https://wiki.leagueoflegends.com/en-us/Swarm/Seraphine), [Riven](https://wiki.leagueoflegends.com/en-us/Swarm/Riven), [Illaoi](https://wiki.leagueoflegends.com/en-us/Swarm/Illaoi), [Briar](https://wiki.leagueoflegends.com/en-us/Swarm/Briar), [Aurora](https://wiki.leagueoflegends.com/en-us/Swarm/Aurora), [Yasuo](https://wiki.leagueoflegends.com/en-us/Swarm/Yasuo)

Alle Zahlen sind Startwerte für den Prototyp und werden im Playtest angepasst. Wie in Swarm dürfen mehrere Spieler dieselbe Figur wählen.

## Waffen & Evolutionen

20 Waffen bilden die 20 Swarm-Waffen nach (gleiches Verhalten, gleiche Startwerte), dazu kommen 3 neue Koop-Waffen. Jede Figur startet mit ihrer Signaturwaffe und nimmt bis zu 4 weitere auf (5 Plätze).

**Regeln (wie Swarm)**

- Waffe erneut wählen = nächste Stufe, maximal Stufe 5; jede der fünf Stufen übernimmt die Werte des Swarm-Vorbilds einzeln (Tabelle unten, Stufe 1 / 2 / 3 / 4 / 5)
- Evolution, wenn: Waffe auf Stufe 5 **und** mindestens 1 Stufe des passenden Passivs **und** eine Bonus-Karte (Drop von Elites und Mini-Bossen) bietet sie an
- Evolution ersetzt die Waffe dauerhaft durch eine stärkere Version
- Werte in Swarm-Einheiten (100 Einheiten = 1 m in Unity); Abklingzeit in Sekunden; „→“ = Stufe 1 bis 5

**Startpool:** Von Anfang an freigeschaltet sind Windrädchen, Wasserpistole, Taschenlampe, Wunderkerzen und Erbsenpistole; alle anderen Waffen kommen über Ziele. Auch die Signaturwaffe steigt über Level-up-Karten auf.

**Waffenliste mit Balancing-Startwerten**

| Waffe | Swarm-Vorbild | Verhalten | Abklingzeit (s) | Schaden | Menge / Größe / Dauer | Evolution | Passiv |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Erbsenpistole | UwU Blaster | Schüsse aufs nächste Ziel | 1 / 0,85 / 0,7 / 0,65 / 0,5 | 45 / 50 / 55 / 60 / 65 | Schüsse 1 / 1 / 2 / 2 / 3 | Erbsen-MG: Abklingzeit 0,25, 3 Schüsse à 65 | Abklingtempo |
| Konfetti-Kanone | Vortex Glove | rotierender Projektilstrom | 0,35 / 0,3 / 0,3 / 0,25 / 0,25 | 35 / 40 / 40 / 45 / 45 | Ströme 1 / 1 / 2 / 2 / 3 | Konfetti-Wirbel: zweiter Strom gegenläufig, 45 | Regeneration |
| Windrädchen | Cyclonic Slicers | kreisende Klingen mit Rückstoß | 7 | 55 / 55 / 60 / 60 / 65 | Klingen 2 / 3 / 4 / 5 / 6; Umlauf 7 / 8 / 8 / 9 / 9 s | Sturmwindrad: 6 Klingen, dauerhaft | Regeneration |
| Wasserpistole | Gatling Bunny-Guns | Kegel, Schaden über Zeit | 5 | 15 / 35 / 55 / 75 / 95 pro Tick (4 Ticks/s) | Reichweite 725 / 775 / 825 / 875 / 925; Dauer 8 / 8,5 / 9 / 9,5 / 10 s | Feuerwehrschlauch: Reichweite 975, 115 pro Tick, stapelnde Verlangsamung, dann Betäubung | Dauer |
| Wunderkerzen | Searing Shortbow | Pfeile hinterlassen Brandflächen (Radius 200, 5 s) | 8 | 40 / 60 / 80 / 100 / 120 pro s | Pfeile 1 / 2 / 3 / 4 / 5 | Feuerwerk: keine Abklingzeit, 6 Pfeile, Flächen wachsen in den ersten 3 s | Fläche |
| Taschenlampe | Lioness's Lament | Lichtsicheln nach vorn (Reichweite 450) | 6 / 6 / 4,5 / 4,5 / 3 | 60 / 95 / 130 / 165 / 200 | Strahlen 2 / 3 / 3 / 4 / 4 | Flutlicht: Reichweite 1250, 235, 1 s Vorbereitung | Abklingtempo |
| Knete-Minen | Ani-Mines | Minenring mit Zeitzünder | 7 / 6 / 6 / 5 / 5 | 60 / 85 / 110 / 135 / 160 | Minen 3 / 3 / 4 / 4 / 5; Explosion 300 / 350 / 350 / 400 / 400 | Knallknete: 160 + Nachexplosion 70 | Fläche |
| Flummi | Anti-Shark Sea Mine | springt zwischen Gegnern | 6 / 5 / 4 / 3 / 2 | Kontakt 45 / 50 / 55 / 60 / 65; Explosion 50 / 80 / 110 / 140 / 170 | Sprünge 3 / 4 / 4 / 5 / 5 | Endlos-Flummi: Kontakt 70, Explosion 200, springt, solange Ziele da sind | Schaden |
| Dartpistole | Battle Bunny Crossbow | Pfeilkegel, skaliert mit Krit | 2,5 / 2,25 / 2,25 / 2 / 2 | 90 / 110 / 130 / 150 / 170 | Pfeile 3 / 3 / 4 / 4 / 5; Extra-Krit 10 / 20 / 20 / 30 / 30 % | Dart-Dauerfeuer: 25 Pfeile à 170 | Krit-Chance |
| Bumerang | Blade-o-rang | fliegt hin und zurück | 6 / 5 / 5 / 4 / 4 | 40 / 50 / 60 / 70 / 80 | Bumerangs 1 / 2 / 3 / 4 / 5 | Bumerang-Fächer: 5 à 110 | Bewegungstempo |
| Bauklotz-Regen | Bunny Mega-Blast | Klötze fallen auf zufällige Gegner (Radius 180) | 7 / 7 / 5,5 / 5,5 / 4 | 120 / 170 / 220 / 270 / 320 | Ziele 2 / 3 / 3 / 4 / 4 | Turmeinsturz: 370, 30 % Extra-Krit | Krit-Chance |
| Murmelschleuder | Echoing Batblades | durchschlägt, prallt von Wänden ab | 3 / 3 / 2,25 / 2,25 / 1,5 | 35 / 55 / 75 / 95 / 115 | Murmeln 4 / 5 / 5 / 6 / 6 | Murmellawine: 7 Murmeln, +25 % je Abpraller | Projektilanzahl |
| Spielzeugeisenbahn | Final City Transit | Zug fährt durch Gegner | 9 / 8 / 7 / 6 / 5 | 125 / 325 / 525 / 725 / 925 + 500 % Rüstung | 1 Zug | Express: Hochschleudern, Explosionen, Gold-Chance | Schaden |
| Kühlakku | Iceblast Armor | blockt Schaden, Frost-Nova | 18 / 18 / 17 / 17 / 16 | 50 / 85 / 120 / 155 / 190 + 250 % Rüstung | Radius 600 / 640 / 680 / 720 / 760; Betäubung 2 / 3 / 3 / 4 / 4 s | Tiefkühlfach: Schild 200 + 20 % Max. Leben, 5 s Betäubung | Rüstung |
| Glitzerspur | Paw Print Poisoner | Giftspur beim Laufen | – | 60 / 120 / 180 / 240 / 300 pro s | Größe 150 / 225 / 300 / 300 / 300; Dauer 2,5 / 3,5 / 4,5 / 5,5 / 6,5 s | Glitzerbombe: 7,5 s, stapelnd Tempo und Schild | Bewegungstempo |
| Nachtlicht | Radiant Field | Aura, skaliert mit Max. Leben | – | 20 / 60 / 100 / 140 / 180 pro s + 14 % Max. Leben | Radius 220 / 260 / 275 / 340 / 380 | Kuschelglut: Radius 385, +20 % Max. Leben, Gegner explodieren (300) | Max. Leben |
| Batterie-Blitz | Statikk Sword | Blitz springt zu Gegnern mit den meisten HP | 5,5 / 4 / 4 / 2,5 / 2,5 | 100 / 190 / 280 / 370 / 460 | Ziele 5 / 5 / 7 / 7 / 9 | Kurzschluss-Gewitter: 3 s Stromfelder | Max. Leben |
| Aufzieh-Gorilla | T.I.B.B.E.R.S | Begleiter, der zuschlägt | 13 | 100 / 180 / 260 / 340 / 420 | Schlagweite 375 / 375 / 425 / 425 / 475; Lebensdauer 20 / 22 / 24 / 26 / 28 s | King-Size-Gorilla: 500, Schlagweite 712, 30 s | Dauer |
| Stecker ziehen | The Annihilator | verzögerter Schlag (Radius 1700) | 100 / 90 / 80 / 70 / 60 | 1000 / 1200 / 1400 / 1600 / 1800 | 1 | Stromausfall: 2000, größere EP-Kugeln, 35 % Gold-Chance | EP |
| Aufzieh-Maus | YuumiBot | Drohne rammt Gegner, sammelt EP | 20 / 20 / 18 / 18 / 16 | 80 / 180 / 280 / 380 / 480 | Dauer 10 / 12 / 12 / 14 / 14 s | Mäusefamilie: lässt Heilpakete fallen | Aufsammelradius |

Quelle: [Swarm/Weapons im LoL-Wiki](https://wiki.leagueoflegends.com/en-us/Swarm/Weapons). Werte in Swarm-Einheiten.

**Neue Koop-Waffen** (wirken nur mit Mitspielern voll; solo bekommt man eine abgeschwächte Ersatzversion mit einer KI-Spielzeugfigur als Partner)

| Waffe | Verhalten | Abklingzeit | Schaden | Evolution | Passiv |
| --- | --- | --- | --- | --- | --- |
| Dosentelefon | Schnur zum nächsten Mitspieler, Gegner auf der Linie nehmen Schaden | dauerhaft | 40 → 160 DPS | Konferenzschaltung: verbindet alle Spieler zu einem Netz | Fläche |
| Staffelstab | fliegt zum Mitspieler und zurück, jeder Fang +10 % Schaden (bis 10×) | 4 → 2 | 60 → 180 | Staffellauf: Stab wandert durch das ganze Team | Bewegungstempo |
| Picknickdecke | Zone: Mitspieler regenerieren, Gegner werden langsamer | 12 → 8 | 20 → 100 DPS | Familienpicknick: Zone folgt dem Team | Regeneration |

## Passive, Augmente & Figurenwerte

Passive sind Stat-Boni mit 3 Plätzen zu Beginn, über Ziele erweiterbar auf 6. Sie lassen sich bis Stufe 5 stapeln und schalten Evolutionen frei. Werte pro Stufe sind aus Swarm übernommen.

| Passiv | Swarm-Vorbild | Bonus pro Stufe | Evolution für | Start |
| --- | --- | --- | --- | --- |
| Füllwatte | Max Health | +150 Max. Leben | Nachtlicht, Batterie-Blitz | ja |
| Blechhaut | Armor | +8 Rüstung | Kühlakku | ja |
| Schärfer | Damage | +10 % Schaden | Flummi, Spielzeugeisenbahn | ja |
| Pflaster | Health Regen | +4 Leben/s | Konfetti-Kanone, Windrädchen, Picknickdecke | nein |
| Batterie | Ability Haste | +10 Abklingtempo | Erbsenpistole, Taschenlampe | nein |
| Lupe | Area Size | +11 % Fläche | Knete-Minen, Wunderkerzen, Dosentelefon | nein |
| Sanduhr | Duration | +12 % Dauer | Wasserpistole, Aufzieh-Gorilla | nein |
| Sternsticker | EXP | +10 % EP | Stecker ziehen | nein |
| Aufziehschlüssel | Move Speed | +9 % Tempo | Bumerang, Glitzerspur, Staffelstab | nein |
| Magnet | Pickup Radius | +35 % Aufsammelradius | Aufzieh-Maus | nein |
| Glückswürfel | Critical Chance | +8 % Krit-Chance | Dartpistole, Bauklotz-Regen | nein |
| Ersatzteile | Projectile Count | +1/+1/+2/+2/+3 Projektile | Murmelschleuder | nein |

Ist alles voll ausgebaut, bieten Level-ups stattdessen „+25 Gold“ oder „25 % Leben heilen“.

**Augmente: dauerhafte Run-Boni mit Vor- und Nachteil**

In Swarm gibt es Augmente nur über Yuumi-Quests. Die streichen wir, Augmente bleiben aber: Bei **5:00 und 10:00** öffnet sich eine **Glitch-Truhe**, das Team stimmt über 1 von 3 Augmenten ab (Gleichstand: zufällig). Das Augment gilt für alle. Startset (Swarm-Vorbild in Klammern):

| Augment | Effekt |
| --- | --- |
| Glaskanone (Glass Cannon) | +40 % Schaden, −30 % Max. Leben |
| Schwergewicht (Heavy Hitter) | +50 % Schaden, −30 Abklingtempo |
| Riesenspielzeug (Larger Than Life) | +30 % Größe und Max. Leben, +6 Leben/s, −15 % Tempo |
| Taschenformat (Bite Sized) | −30 % Größe, −20 % Max. Leben, +20 % Tempo, +36 Abklingtempo |
| Dauerfeuer (Spray and Pray) | +4 Projektile, −35 % Schaden |
| Munitionswahn (Bullet-Mania) | −20 % Schaden, +1 Projektil alle 6 Level |
| Sparschwein (Death and Taxes) | 2 % Chance pro Kill auf Gold |
| Hamsterer (Hoarder) | jedes Gold heilt 0,5 % Max. Leben |
| Pausenbrot (Pescatarian) | 25 % Chance pro Kill auf ein Heilpaket |
| Staubsauger (Pick-Me-Up) | −80 % Aufsammelradius, saugt regelmäßig alles ein |
| Nahkampfprofi (Point Blank) | bis +30 % Schaden gegen nahe Gegner |
| Scharfschütze (Long Range) | bis +30 % Schaden gegen ferne Gegner |
| Panzerplatte (Juggernaut) | +20 Rüstung, +0,5 % Schaden pro Rüstung |
| Kettenreaktion (Elite Bomber) | +30 % Schaden gegen Elites, sie hinterlassen eine Bombe |
| Haustierliebe (Emotional Support Pet) | Begleiter machen 150 % Schaden |
| Geburtstagsparty (Celebration!) | nach Level-up kurz mehr Schaden, Tempo, Fläche, Abklingtempo |
| Spinnrad (Circle of Stats) | alle 8 s wechselt ein großer Bonus |
| Ebbe und Flut (Ebb and Flow) | Abklingtempo schwankt zwischen −50 und +125 |
| Anlauf (Gathering Speed) | −15 % Tempo, +3 % pro Level-up |
| Überstunden (Uptime Upgrade) | +60 % Dauer |
| Bande (neu, Koop) | +5 % Schaden pro Mitspieler im Umkreis von 8 m |
| Erste Hilfe (neu, Koop) | Wiederbeleben dauert halb so lang, Wiederbelebte bekommen 100 % Leben |

Die Grundwerte der Figuren stehen im Abschnitt Spielfiguren unter „Balancing-Vorbild aus Swarm“.

Swarm-Figuren haben 1000–1500 Max. Leben, 0–25 Rüstung und keine Grund-Regeneration.

## Gegner & Bosse

Alle Gegner sind Glitch-Monster aus Videospielen. Wie in Swarm gibt es vier Stufen; sie laufen auf den nächsten Spieler zu, ihre Nahangriffe treffen immer, Fähigkeiten haben lange Vorwarnzeiten mit Bodenmarkierung und lassen sich ausweichen.

| Stufe | Verhalten | Drops | Beispiele |
| --- | --- | --- | --- |
| Normal | klein, schnell, wenig Leben, kommen in Massen | EP-Kugel | Pixel-Schleim, Bug-Käfer, 8-Bit-Geist, Pop-up-Fenster, Ladekringel |
| Elite | normale Gegner mit sehr viel Leben, leuchtender Umriss | Bonus-Karte, Gold, große EP-Kugel | Lootbox-Mimic, Lag-Phantom (teleportiert ruckartig), Werbebanner-Wand |
| Mini-Boss | langsam, groß, harte Flächen- oder Einzelangriffe, Lebensbalken alle 1000 HP unterteilt | Bonus-Karte, viel Gold | Energie-Timer-Golem, Daily-Login-Drache, Mikrotransaktions-Kobold |
| Boss | Ziel des Levels, kommt bei 15:00 | Sieg | siehe unten |

**Boss-Regeln:** Jeder Boss hat mindestens 3 Angriffsmuster und ab 50 % Leben eine zweite Phase. 5 Minuten nach dem Erscheinen wird der Boss wütend (+20 % Schaden für 30 s); lebt er danach noch, löscht eine Nova alle Spieler aus (wie Swarm). Mit Beginn der zweiten Phase startet der Wut-Timer neu.

| Level | Boss | Angriffsmuster | Phase 2 (ab 50 % Leben) | Swarm-Vorbild |
| --- | --- | --- | --- | --- |
| 1 Kinderzimmer | **Der Wurm.exe**: riesiger Snake-Wurm aus Pixeln | gräbt sich ein und taucht unter Spielern auf · Schwanzfeger, der Pixel-Fallen hinterlässt · spuckt Bug-Käfer | schneller, Fallen bleiben liegen, zweiter Kopf | Rek'Sai |
| 2 Garten | **Die Akku-Bestie**: wilde Handy-Kreatur | Sturmangriff in Linie · Ladekabel-Peitsche im Kegel · Entladungsring | „Akku leer“: rasend, Sturmangriffe in Ketten | Briar |
| 3 Dachboden | **Die Lootbox-Königin**: spuckt Elites aus Truhen | ruft Wellen aus Truhen · zieht Bodenteile weg · macht normale Gegner zu Elites | Truhenregen, Mimic-Doppelgängerin | Bel'Veth |
| 4 Wohnzimmer | **Der Endboss (Konsole)**: der Fernseher erwacht | Controller-Laser · Fernbedienungs-Drohnen · Pixel-Fäuste | Bluescreen: Pixelflut steigt bis zur Raummitte, 50 Schaden alle 0,165 s bei Kontakt, Team weicht auf erhöhte Inseln aus | Aatrox |

**Was Swarm vorgibt:** Elites sind keine eigenen Gegner, sondern größere, leuchtende Varianten normaler Gegner. Sie erscheinen nicht auf der Minimap und haben keinen Lebensbalken. Mini-Bosse haben einen bildschirmbreiten Lebensbalken und eigene Angriffe; der erste in Swarm hat große Flächenangriffe und ein Passiv, das in seiner Nähe auslöst. Genaue Spawnzeiten und Gegnerlisten pro Map veröffentlicht keine Quelle.

**Gegnerwerte (Startwerte, eigene Ableitung):** Swarm veröffentlicht weder Leben noch Schaden oder Tempo einzelner Gegner. Die Werte sind deshalb aus dem Waffenschaden abgeleitet: Ein normaler Standard-Gegner stirbt am Anfang an einem Treffer der Erbsenpistole (45), eine Elite hält etwa 2 s Dauerbeschuss eines frühen Builds aus. Werte für Story, Gegnerstufe 0.

| Rolle | Beispiel | Leben | Schaden pro Treffer | Angriffsintervall | Tempo |
| --- | --- | --- | --- | --- | --- |
| Standard | Bug-Käfer | 40 | 10 | 1 s | 3,0 m/s |
| Schnell | Ladekringel | 25 | 8 | 1 s | 3,3 m/s |
| Zäh | Pixel-Schleim | 120 | 15 | 1,2 s | 2,2 m/s |
| Fernkampf | Pop-up-Fenster | 50 | 12 (Geschoss, 6 m) | 2,5 s | 2,0 m/s |
| Elite | jede Rolle | ×20 | ×2 | wie Rolle | wie Rolle |
| Mini-Boss | Energie-Timer-Golem | 5000 (5 Abschnitte) | Fähigkeiten 80–150 | 3–5 s | 1,8 m/s |
| Boss | Wurm.exe | 150 000 | Fähigkeiten 150–300 | 3–4 s | je Muster |

**Gegnerstufe:** Jede Stufe gibt ×1,6 Leben, ×1,25 Schaden und +5 % Tempo. Stufe +1 ab 8:00, +2 ab 12:00 (Wellen-Kurve). Gegner sind langsamer als Spieler (3,5 m/s), nur schnelle kommen nahe heran. Boss-Leben ist auf 2–3 Minuten Kampf ausgelegt, gemessen am geschätzten Schaden eines vollen Builds; alles wird im Prototyp nachjustiert.

**Kollision:** Gegner schieben sich gegenseitig weich auseinander und blockieren Spieler leicht. Dashes gehen durch Gegner hindurch.

**Gegnerliste pro Level (Entwurf)**

Jedes Level hat 5 normale Gegnertypen (jeder kann als Elite erscheinen) und 2 Mini-Bosse.

| Level | Normale Gegner | Mini-Bosse |
| --- | --- | --- |
| 1 Kinderzimmer | Pixel-Schleim (langsam, hält viel aus), Bug-Käfer (schnell, schwach), 8-Bit-Geist (fliegt durch Möbel), Ladekringel (rollt in Linie), Pop-up-Fenster (bleibt stehen, schießt) | Energie-Timer-Golem (Flächenschläge, Aura verlangsamt in Nähe), Lootbox-Mimic (springt, spuckt Gegner aus) |
| 2 Garten | Glitch-Ameisen (Schwärme), Pixel-Wespe (Sturzflug), Spam-Mail (teilt sich beim Tod), Lag-Schnecke (hinterlässt Verlangsamungsspur), Werbebanner (Wand, blockt Wege) | Daily-Login-Drache (Feuerlinien), Akku-Leech (saugt Leben, wird größer) |
| 3 Dachboden | Staub-Polygon (zerfällt in kleine), Bluescreen-Fledermaus, Kabelschlange (fesselt), Patch-Notiz (verstärkt Gegner in der Nähe), Cheat-Code-Kobold (teleportiert) | Mikrotransaktions-König (wirft Münzfallen), Server-Spinne (Netze, ruft Bugs) |
| 4 Wohnzimmer | Mischung aller vorherigen in stärkerer Stufe plus Fernbedienungs-Drohne (Fernkampf) | zwei Mini-Bosse aus früheren Leveln gleichzeitig |

**Wellen-Kurve (Startwerte)**

Swarm begrenzt auf etwa 550 aktive Gegner, in Spitzen fast 1000. Wellen sind datengetrieben und skalieren mit Spielerzahl und Schwierigkeit. Wir übernehmen das so:

| Spielzeit | Ziel aktive Gegner (1 Spieler) | Mischung | Ereignis |
| --- | --- | --- | --- |
| 0:00–2:00 | 40 → 120 | 2 Typen, nur Normal | – |
| 2:00–5:00 | 120 → 220 | 3 Typen, erste Elites (1 pro Minute) | 3:00 Mini-Boss 1 |
| 5:00–8:00 | 220 → 320 | 4 Typen, Elites alle 40 s | 5:00 Glitch-Truhe, 7:00 Mini-Boss 2 |
| 8:00–12:00 | 320 → 450 | 5 Typen, Gegnerstufe +1 | 10:00 Glitch-Truhe, 11:00 Mini-Boss 1 und 2 zusammen |
| 12:00–15:00 | 450 → 550 | alle Typen, Stufe +2, Elites alle 20 s | Spitze vor dem Boss |
| ab 15:00 | 150 | Boss plus kleine Unterstützung | Boss |

Mehr Spieler: Zielanzahl ×1 / 1,6 / 2,2 / 2,8, gedeckelt bei 1000. Neue Wellen kommen wie in Swarm alle 45 s. Mini-Bosse erscheinen in Swarm regelmäßig, sind auf der Minimap rot markiert und stapeln sich, wenn man sie nicht tötet. Das übernehmen wir: der nächste kommt, egal ob der vorige noch lebt. Die genauen Zeitpunkte bleiben geschätzt.

**Spawns:** Gegner erscheinen in einem Ring um jeden Spieler, knapp außerhalb seiner Sicht, und laufen sofort auf den nächsten Spieler zu. Die Zielanzahl wird laufend aufgefüllt; die 45-s-Wellen ändern nur Mischung und Stufe. Gegner, die weit von allen Spielern entfernt sind, werden recycelt und neu um die Spieler gespawnt.

**EP-Kurve (Startwerte, eigene Annahme)**

Swarm veröffentlicht seine EP-Kurve nicht. Ziel: etwa Level 40 bei 15:00, damit 5 Waffen und 3–4 Passive auf Stufe 5 möglich sind.

```latex
\text{EP bis zum nächsten Level} = 10 + 6\,(L-1) + 0{,}15\,(L-1)^2
```

Das ergibt rund 7700 EP gesamt bis Level 40. EP-Kugeln: normal 1, ab Stufe +1 2, ab Stufe +2 3; Elite 25; Mini-Boss 150.

## Level & Megastrukturen

Vier Level in fester Reihenfolge, jedes schaltet das nächste frei. Jedes Level hat eine Megastruktur, die das Team gemeinsam bedient, damit sie Positionierung und Absprache erzwingt.

| Level | Ort aus Spielzeugsicht | Megastruktur | Wirkung | Koop-Twist | Swarm-Vorbild |
| --- | --- | --- | --- | --- | --- |
| 1 Kinderzimmer | Teppich-Stadt, Bauklotztürme, Bettgebirge | Spieluhr | heilt alle Spieler um 50 % Max. Leben, lange Abklingzeit | lädt schneller, je mehr Spieler die Kurbel drehen | Heilbrunnen |
| 2 Garten | Sandkasten, Gartenschlauch-Fluss, Rasenwald | Murmelbahn-Kanone | feuert 30 s lang Murmelsalven | ein Spieler lädt Murmeln nach (Sammelobjekte), ein zweiter zielt | Ionenkanone mit Energiezellen |
| 3 Dachboden | Kisten-Labyrinth, Spinnweben, alte Konsolen | Gefriertruhe | betäubt Gegner in großem Radius, mittlere Abklingzeit | wird ausgelöst, wenn 2 Schalter gleichzeitig gedrückt werden | Frost-Kerne |
| 4 Wohnzimmer | Sofa-Gebirge, Couchtisch-Plateau, Fernseher als Kulisse | Spielzeugsoldaten-Kolonne (West) und Wasserpistolen-Turm (Ost) | die Kolonne patrouilliert unzerstörbar und kämpft mit; der Turm feuert automatisch | Team kann sich der Kolonne anschließen oder sich aufteilen | verbündete Miss Fortune und automatische Kanone |

Die Pixelflut gehört nur zur zweiten Phase des Endbosses; während des Runs steigt kein Wasser.

**Größe (Startwert):** Ein Level misst etwa 120 × 120 m; der genaue Wert wird per Test festgelegt.

**Gelände (wie Swarm)**

- Strukturgelände: Möbel und Spielzeug, Projektile fliegen durch, Dashes kommen drüber
- Sperren: undurchdringbar, teils von Bossen oder Ereignissen erzeugt
- Kartenrand

**Zerstörbare Kisten** (Swarm: Pods): 100 HP, lassen Gold, ein Heilpaket (20 % Max. Leben für alle), einen Staubsauger (saugt 6 s lang alle EP-Kugeln ein) oder eine Knallerbse (große Explosion, 6 m Radius) fallen.

## Run-Ablauf

Ein Run dauert 15:00 Spielzeit plus Bosskampf, real etwa 20–25 Minuten, weil Level-ups pausieren.

| Zeit | Ereignis |
| --- | --- |
| 0:00 | Start; normale Gegner spawnen sofort außerhalb des Startbereichs |
| ab 1:00 | alle 45 s kommt eine neue Welle (wie Swarm), Spawnmenge und Gegnerstufe steigen; Elites mischen sich ein |
| 3:00 | erster Mini-Boss |
| 5:00 | erste Glitch-Truhe (Augment-Abstimmung) |
| 7:00 | zweiter Mini-Boss |
| 10:00 | zweite Glitch-Truhe |
| 11:00 | Mini-Boss 1 und 2 zusammen |
| 15:00 | Boss erscheint, Wut-Timer 5:00 läuft |

**Level-up:** Das Spiel pausiert, jeder Spieler bekommt bis zu 3 Karten (Waffe oder Passiv) und hat 30 s Zeit; danach wird zufällig gewählt. Neu-Würfeln gibt es nur über das Meta-Upgrade. Es geht weiter, wenn alle gewählt haben; das Spiel läuft dann über 1 s weich wieder an statt schlagartig. Level-Grenze 99, jedes Level-up gibt 10 Gold.

**EP:** Besiegte Gegner lassen EP-Kugeln fallen; wer sie im Aufsammelradius einsammelt, gibt allen Mitspielern gleich viel EP. Der EP-Bedarf pro Level steigt mit der Spielerzahl, damit ein Team nicht schneller levelt als ein Solo-Spieler: ×1 / 1,6 / 2,2 / 2,8, derselbe Faktor wie bei der Gegneranzahl, weil mit mehr Gegnern entsprechend mehr EP fallen.

**Bonus-Karten** (Swarm: Access Cards): Drop von Elites und Mini-Bossen. Aufheben gibt jedem Spieler eine Gratis-Wahl mit 1 Angebot, das eine Evolution sein kann. Ist nichts mehr zu verbessern: 25 % Leben oder 25 Gold.

**Glitch-Portale** (Swarm: Bel'Veth-Prüfungen): erscheinen zufällig. Das Team stellt sich in den Radius, um es zu aktivieren; mehr Spieler = schneller. Danach kommt ein Negativ-Ereignis oder eine Sonderwelle, Belohnung: EP, Gold und Bonus-Karten. Beispiele: „Lag“ (alle Spieler 20 s verlangsamt), „Server voll“ (doppelte Spawnrate), „Bossrush“ (zwei Mini-Bosse).

**Gestrichen für Version 1:** Boost-Türme (Miss Fortune) und Quest-Türme (Yuumi). Augmente kommen stattdessen aus den Glitch-Truhen.

## Koop: besser als Swarm

In Swarm spielen vier Leute meist nebeneinander her: gemeinsam sind nur EP, Gold und das Wiederbeleben. Toypocalypse macht Zusammenspiel zum stärksten Weg zum Sieg, ohne Solo-Spieler zu bestrafen.

**1. Effekt-Kombos zwischen Waffen**

Waffen setzen Zustände. Trifft der Zustand eines Spielers auf den eines anderen, gibt es eine Reaktion. Zustände des gleichen Spielers lösen nichts aus, damit Kombos echtes Teamplay brauchen.

| Zustand A | Zustand B | Reaktion |
| --- | --- | --- |
| Nass (Wasserpistole, Bathys Blasenwelle) | Geladen (Batterie-Blitz, Rivets Nagelsalve) | Kurzschluss: Blitz springt durch alle nassen Gegner |
| Klebrig (Knete-Minen, Maribels Nadelflug) | Gewirbelt (Windrädchen, Gales Windböe) | Knäuel: Gegner kleben zu einem großen Klumpen zusammen, +50 % Flächenschaden |
| Brennend (Wunderkerzen) | Nass | Dampf: Nebelfeld, Gegner darin verlieren ihr Ziel |
| Gefroren (Kühlakku) | Wucht (Eisenbahn, Clatterjaws Rammsprung, Crash) | Zersplittern: dreifacher Schaden, Splitter treffen Umstehende |

**2. Team-Leiste „Spielkiste“ (später, nicht in Version 1)**

- Füllt sich durch Koop-Aktionen: Kombos, Wiederbeleben, Heilen anderer, Koop-Megastrukturen
- Voll: ein Spieler löst die Team-Ultimate aus, alle Figuren springen 8 s in eine riesige Spielzeugkiste und kämpfen als ein gemeinsamer Riesen-Roboter (Steuerung: Bewegung beim Auslöser, jeder andere steuert einen Arm)

**3. Kein Leerlauf beim Tod**

- Wiederbeleben wie Swarm: 10 s im Kreis stehen, danach 4 s unverwundbar und 50 % Leben
- Neu: Wer am Boden liegt, spielt als **Aufziehschlüssel-Geist** weiter: er kann EP-Kugeln einsammeln, Gegner markieren und Kisten antippen, macht aber keinen Schaden
- Ohne Wiederbelebung: Respawn nach 15 s + 9 s pro Tod, maximal 60 s (wie Swarm)
- Sind alle am Boden, ist der Run verloren, auch wenn Respawn-Timer laufen; solo endet der Run also beim ersten Tod

**4. Geschenke beim Level-up**

- Jeder Spieler darf pro Run 3-mal eine seiner Karten an einen Mitspieler verschenken, statt sie selbst zu nehmen
- Hilft, wenn einem Mitspieler genau ein Passiv für seine Evolution fehlt

**5. Koop-Waffen und Team-Effekte**

- Dosentelefon, Staffelstab und Picknickdecke wirken nur mit anderen voll (Abschnitt Waffen)
- Jede Figur hat einen kleinen Koop-Zusatz neben ihrem Swarm-Kit (Abschnitt Spielfiguren)
- Team-Augmente wie „Bande“ und „Erste Hilfe“ belohnen Zusammenbleiben

**6. Koop-Megastrukturen und Portale**

- Megastrukturen sind mit 2 Spielern stärker oder brauchen sie (Abschnitt Level)
- Glitch-Portale laden schneller, je mehr Spieler drinstehen

**7. Kommunikation ohne Voice**

- Ping-Rad: „Hierher“, „Gefahr“, „Brauche Hilfe“, „Kombo hier“, „Megastruktur“
- Level-up-Bildschirm zeigt, welche Evolution jedem Mitspieler noch fehlt

**Skalierung:** Gegneranzahl und Angriffe steigen mit der Spielerzahl (wie Swarm). Gold wird nicht geteilt: Aufgesammeltes Gold bekommt nur der Spieler, der es einsammelt. Solo-Spieler bekommen für Koop-Inhalte eine Ersatzlösung (KI-Partner bei Koop-Waffen, einzelner Schalter bei Megastrukturen mit längerer Ladezeit).

## Meta-Progression

Gold bleibt nach jedem Run, egal ob Sieg oder Niederlage, und wird im Hauptmenü für dauerhafte Upgrades ausgegeben. Quellen: Level-ups, Kisten, Elites, Mini-Bosse, Glitch-Portale, Ziele.

Im Koop gelten Meta-Upgrades nur für den Spieler, dem sie gehören. Welche Level und Schwierigkeiten die Gruppe wählen kann, bestimmen die Freischaltungen des Hosts; jeder Spieler kann nur Figuren nehmen, die er selbst freigeschaltet hat. Der Speicherstand liegt in der Cloud (Unity Cloud Save), weil das Spiel ohnehin immer online ist.

| Upgrade | Bonus pro Stufe | Max. Stufen |
| --- | --- | --- |
| Schaden | +10 % | 8 |
| Rüstung | +5 | 5 |
| Max. Leben | +10 % | 5 |
| Regeneration | +3 Leben/s | 5 |
| Bewegungstempo | +5 % | 4 |
| Aufsammelradius | +25 % | 3 |
| Fläche | +5 % | 4 |
| Dauer | +5 % | 4 |
| Krit-Chance | +5 % | 4 |
| Abklingtempo | +5 | 5 |
| EP | +5 % | 5 |
| Projektile | +1 | 2 |
| Gold-Multiplikator | +15 % | 3 |
| Neu-Würfeln beim Level-up (neu) | +1 pro Run | 2 |

**Aufziehkraft** (Swarm: Anima Power): nach allen Upgrades kaufbar, 3000 Gold pro Stufe, bis Stufe 100. Jede Stufe: +1 Abklingtempo, +1 % Schaden, +1 % Tempo, +1 % Aufsammelradius.

**Ziele** schalten frei: Figuren, Waffen, Passive, zusätzliche Passiv-Plätze (bis 6), Augmente und die nächste Schwierigkeit. Alle Ziele einer Schwierigkeit erledigt = nächste Schwierigkeit offen.

## Schwierigkeit & Balancing-Startwerte

Drei Schwierigkeiten wie in Swarm, freigeschaltet in Reihenfolge.

| Multiplikator | Story | Hard | Extreme |
| --- | --- | --- | --- |
| Gegner-Leben | 1× | 3× | 7× |
| Gegner-Angriffsschaden | 1× | 2× | 3× |
| Gegner-Fähigkeitsschaden | 1× | 1,5× | 2× |
| Gold-Einkommen | 1× | 1,5× | 2,25× |

**Weitere Startwerte**

- Level-up-Bildschirm: 3 Karten, 30 s Zeitlimit, danach Zufallswahl; danach 1 s weicher Wiederanlauf
- Waffen: 5 Plätze, Stufe 1–5; Passive: 3 Plätze (bis 6), Stufe 1–5
- Boss: kommt bei 15:00, Wut nach 5:00 (+20 % Schaden für 30 s), danach Team-Nova
- Wiederbeleben: 10 s, danach 4 s unverwundbar, 50 % Leben
- Respawn: 15 s + 9 s pro Tod, maximal 60 s
- Kisten: 100 HP, Heilpaket 20 % Max. Leben für alle
- Spielerzahl-Skalierung von Gegneranzahl: Startwert 1 / 1,6 / 2,2 / 2,8 (eigene Annahme, im Playtest prüfen)

Alle Balancing-Werte liegen als ScriptableObjects im Projekt, damit sie ohne Code-Änderung angepasst werden können. Eine Sheets-Tabelle als Balancing-Master kommt später dazu.

## Technik & Repo

Unity 6 mit URP, Koop von Anfang an mitgedacht, Inhalte komplett datengetrieben.

**Kernentscheidungen**

- **Netzwerk:** Netcode for GameObjects 2 mit dem Multiplayer-Services-Paket (Sessions: Lobby und Relay in einer API). Lobby-System von Anfang an: Session erstellen, per Code oder aus einer Liste beitreten, Figur wählen, Bereit-Status. Host ist autoritativ, kein eigener Server. Steam (Freunde einladen) kommt später als zweiter Weg in dieselbe Lobby. Kein lokaler Koop. Das Spiel ist immer online: Auch Solo läuft als Session mit einem Spieler, einen Offline-Modus gibt es nicht. Fällt der Host aus, pausiert das Spiel; kommt er nicht innerhalb von 60 s zurück, ist der Run verloren. Verliert ein Mitspieler die Verbindung, steht seine Figur bis zu 120 s unverwundbar und reglos da; kommt er zurück, spielt er mit seinem Build weiter, sonst verlässt die Figur den Run und Gegneranzahl und EP-Bedarf sinken auf die neue Spielerzahl.
- **Gegner-Horde:** keine GameObjects pro Gegner. Der Host simuliert alle Gegner in Arrays mit Jobs und Burst; Clients bekommen kompakte Snapshots (ID, Position, HP-Stufe) mehrmals pro Sekunde und interpolieren. Ziel wie Swarm: etwa 550 aktive Gegner, Spitzen bis 1000 abfangen, 60 FPS.
- **Rendering der Horde:** GPU-Instancing (Graphics.RenderMeshInstanced) mit Vertex-Animation-Texturen statt Animator.
- **Projektile:** ebenfalls in Arrays; nur Spieler-Eingaben, Level-up-Wahlen und Ereignisse laufen über RPCs.
- **Daten:** Waffen, Passive, Augmente, Figuren, Gegner, Wellen und Level als ScriptableObjects; keine Werte im Code.
- **Determinismus light:** Spawn-Wellen nutzen einen gemeinsamen Seed, damit wenig Daten fließen müssen.

**Lehren aus Riots Technik-Blog zu Swarm**

- **Wegfindung als Flowfield:** A\* mit Gegner-Kollision wurde bei vielen Gegnern fast quadratisch teurer. Riot nutzt eine Kostenkarte, die von den Spielern aus nach außen wächst; Gegner laufen einfach bergab. Jede Zelle merkt sich, welcher Spieler das Ziel ist. Kollision stempeln die Gegner in die Karte.
- **Bewegung Zelle für Zelle:** hat Abweichungen zwischen Server und Client behoben.
- **Buffs gebündelt:** Buffs waren im frühen Prototyp am teuersten. Normale Gegner tragen keine Buffs; Elites teilen sich einen Buff pro Gruppe, nur Bosse und Mini-Bosse haben eigene.
- **Bandbreite:** 4-Spieler-Runden brauchten etwa 8× so viel Bandbreite wie Solo, weil der Spielerzustand synchronisiert wird. Früh messen.
- **Partikel:** Der größte Engpass auf dem Client war die Partikelsimulation. VFX von Anfang an günstig halten.
- **Messen pro Objekt:** Bestimmte Waffenkombinationen haben Geschosse ausgebremst. Frame-Zeit pro Waffe loggen.

Quelle: [The Tech Behind Swarm](https://www.riotgames.com/en/news/the-tech-behind-swarm)

**Repo** (GitHub: `Nicksgeschaft/toypocalypse`)

```
toypocalypse/
  Assets/
    _Project/
      Scenes/          Boot, Lobby, Level_Kinderzimmer …
      Scripts/
        Core/          Run-Timer, Spielzustand, Events
        Player/        Bewegung, Stats, Fähigkeiten
        Weapons/       Waffenlogik, Evolutionen
        Enemies/       Horde-Simulation (Jobs/Burst), Spawner
        Coop/          Kombos, Geist-Modus, Pings
        Net/           Netcode, Lobby, Snapshots
        UI/            HUD, Level-up, Menüs
        Meta/          Gold, Upgrades, Ziele, Speicherstand
      Data/            ScriptableObjects (Waffen, Passive, Augmente …)
      Art/             eigene Modelle, Texturen, VFX
      Audio/
  docs/
    GDD.md             Kopie dieses Dokuments
  Packages/
  ProjectSettings/
  .gitignore           Unity-Vorlage
  .gitattributes       Git LFS für Modelle, Texturen, Audio
  README.md
```

## Lehren aus Swarm-Spielerfeedback

Die größte Kritik an Swarm ist visuelles Chaos im Koop: Mit mehreren Spielern sieht man Boss-Angriffe nicht mehr, Ausweichen wird bedeutungslos. Weil Koop unser Kern ist, lösen wir das von Anfang an. Quelle: Review eines Spielers, der alle Figuren freigeschaltet und Extreme geschafft hat (Transkript, Juli 2024).

| Problem in Swarm | Unsere Lösung |
| --- | --- |
| Effekte der Mitspieler verdecken alles | Mitspieler-Effekte halbtransparent, Einstellung 0–100 %, Standard 40 % |
| zu viele kleine Geschosse | Partikel-Budget pro Waffe; lieber 3 Geschosse mit 20 Schaden als 6 mit 10 (soll eine Salve voller aussehen, zeichnet sie ein Bündel aus Leuchtspuren, trifft aber nur einmal); Flächenwaffen (Gorilla, Nachtlicht) mit dezentem Look |
| Boss-Angriffe nicht erkennbar | Boss-Warnungen immer über allen Spieler-Effekten, in einer Farbe, die keine Spielerwaffe nutzt |
| einige Bosse haben nur ein Angriffsmuster | jeder Boss mindestens 3 Angriffsmuster und eine zweite Phase; Vorbild ist der als am besten bewertete Boss (Briar) |
| Tank (Leona) nimmt praktisch keinen Schaden | Rüstung mit abnehmendem Ertrag, Schadensreduktion bei 75 % gedeckelt; Knuckle im Playtest besonders prüfen |
| Meta-Upgrades machen das Spiel nach wenigen Stunden zu leicht | Herausforderungs-Modi (siehe unten) |
| Evolution blockiert, wenn die Passiv-Plätze schon voll sind | Level-up-Karte warnt, wenn ein Passiv den letzten Platz belegt und eine Evolution unmöglich macht |
| Bewegungsfiguren (Riven) brauchen dauernd WASD | Auto-Laufen per Taste für alle, besonders Clatterjaw und Crash |
| Anfangsruns frustrierend, weil Grundwerte fehlen | Regeneration bleibt Meta-Upgrade, aber die ersten 3 Runs geben doppeltes Gold |

**Herausforderungs-Modi (nach Release)**

- Spielzeug-Reset: Meta-Upgrades für einen Run abschalten
- Dauerlauf: alle 4 Level hintereinander, ohne Pause
- Hardcore: ein Leben fürs ganze Team
- Ohne Treffer: Wertung nach erlittenem Schaden
- Endlos: nach dem Boss geht es weiter, Gegner werden immer stärker, Bestenliste nach überlebter Zeit

**Lehren aus der Entstehung von Swarm**

Swarm begann im August 2022 als Freizeit-Prototyp eines VFX-Artists und wurde erst Anfang 2024 von einem eigenen Team fertig gebaut (Quelle: Reaction-Video zum Entwicklungsvideo des Erfinders Sirhaian).

- **Klein anfangen:** Der erste Prototyp hatte in wenigen Wochen EP-Drops, Items und Musik, mit vorhandenen Einheiten als Gegnern. Erst später kamen eigene, leichte Gegner für die Performance. Für uns: M1 mit Platzhalter-Gegnern, Low-Poly-Modelle danach.
- **WASD kam erst im zweiten Prototyp.** Bei über 100 ms Ping ruckelt die Bewegung spürbar. Für uns: Client-Vorhersage für die eigene Bewegung von Anfang an.
- **Designer-Cheat-Menü:** Riot hatte ein Menü zum Testen (Waffen geben, Gegner spawnen, Zeit springen). Wir bauen das in M1 mit ein: Level setzen, Waffe oder Passiv geben, Evolution erzwingen, Gegner und Bosse spawnen, Zeit vorspulen, unverwundbar.
- **Ereignisse mit Schieben vermeiden:** Das Wasserball-Ereignis galt als das schlimmste, weil Gegner und Mitspieler einen wegstoßen. Koop-Ereignisse dürfen nicht davon abhängen, dass Mitspieler einen nicht stören.

**Was Spieler an Swarm motiviert hat** (Quelle: Video eines Spielers mit über 20 Stunden Swarm)

- **Langer Meta-Grind ist gewollt:** Nach 20+ Stunden waren noch nicht alle Upgrades maximiert, und genau das hielt ihn am Spiel. Unsere Aufziehkraft (100 Stufen à 3000 Gold) bleibt deshalb.
- **Ziele pro Figur:** Nach Extreme ging es weiter mit „Hard mit jeder Figur schaffen“. Wir bauen das als Ziele ein: jede Figur einzeln auf Hard und Extreme besiegen, mit Titel und einer Farbvariante als Belohnung.
- **Schwerer Endboss motiviert:** 10 Niederlagen am Endboss in Folge waren frustrierend, aber kein Grund aufzuhören. Der Endboss darf deutlich schwerer sein als die anderen.
- **Vielfalt vor Menge:** Riot plante nur 6 Champions und lieferte am Ende 9. Riven kam als letzte dazu und gilt als Favorit, weil sie sich völlig anders spielt. Für uns: lieber 6 sehr unterschiedliche Spielzeuge zum Release als 8 ähnliche.
- **Endlos-Modus gewünscht:** Spieler fragten Riot nach unendlichen Runden. Kommt als fünfter Herausforderungs-Modus dazu.
- **Lockeres Koop:** Swarm wurde gelobt, weil Freunde mit unterschiedlichem Geschmack es gemeinsam ohne Druck spielen können. Das bestätigt unseren Koop-Fokus.

**Beobachtungen aus einer Vorschau-Runde zu viert** (Quelle: Preview-Video mit Gruppen-Gameplay)

- **Wellen alle 45 s**, Mini-Bosse stapeln sich, wenn man sie liegen lässt.
- **Heilstation lädt schneller, je mehr Spieler draufstehen.** Swarm hatte das schon; unsere Spieluhr übernimmt es.
- **Früh verteilen, spät gruppieren:** Am Anfang lohnt es sich, getrennt EP zu sammeln, später wird man von allen Seiten überrannt und muss zusammenbleiben. Diesen Wechsel wollen wir verstärken: Kombos und Team-Augmente belohnen das Zusammenbleiben vor allem in der zweiten Hälfte.
- **Türme unterschiedlich:** Yuumi-Quests brauchten das ganze Team am Turm, Bel'Veth-Prüfungen nicht, Miss-Fortune-Türme waren nicht auf der Minimap. Unsere Glitch-Portale: ein Spieler reicht zum Starten, jeder weitere beschleunigt.
- **Erster Sieg nach 2 Stunden:** Die Gruppe fand das gut, nicht frustrierend. Story-Schwierigkeit darf anfangs fordern.

## Roadmap

Erst das Spielgefühl solo, dann sofort Netzwerk, damit Koop nicht nachträglich angeflanscht wird.

1. **M0 Fundament:** Repo, GDD, Unity-Projekt, Ordnerstruktur, ScriptableObject-Grundtypen
2. **M1 Solo-Prototyp:** Bewegung, Kamera, 1 Figur (Rivet), 2 Waffen, normale Gegner mit Horde-Simulation, EP, Level-up mit 3 Karten, Graubox-Kinderzimmer, Designer-Cheat-Menü
3. **M2 Netzwerk-Prototyp:** Lobby-System (erstellen, Code, Liste, Figurenwahl, Bereit), 2–4 Spieler, gemeinsame EP, synchronisierte Horde, Client-Vorhersage für Bewegung, Wiederbeleben und Geist-Modus
4. **M3 Vertical Slice Kinderzimmer:** 2 Figuren, 8 Waffen mit Evolutionen, 6 Passive, Elites, Mini-Boss, Boss „Wurm.exe“, Spieluhr, erste Kombos, Meta-Upgrades
5. **M4 Koop-Ausbau:** alle Kombos, Geschenke, Koop-Waffen, Glitch-Portale, Glitch-Truhen
6. **M5 Inhalt:** alle 4 Level, mindestens 6 deutlich verschiedene Figuren (Rest als Update), 23 Waffen, Ziele, 3 Schwierigkeiten
7. **M6 Polish & Release:** eigene Art und Audio, Balancing-Pass, Tester über itch.io, Release auf itch.io

## Englische Namen

Das Spiel erscheint nur auf Englisch. Die Tabellen ordnen jedem deutschen Arbeitstitel den englischen Namen zu, der in Spiel, Code und Daten gilt. Die Namen sind Vorschläge, bis sie freigegeben sind. Kein Name stammt aus League of Legends oder Swarm.

**Figuren und Fähigkeiten**

| Figur | Spielzeug | Passiv | Signaturwaffe | Evolution | Fähigkeit 1 (E) | Ultimate (R) |
| --- | --- | --- | --- | --- | --- | --- |
| Rivet | Wind-up Rabbit | Voll aufgezogen → Fully Wound | Nagelsalve → Nail Volley | Nagel-Dauerfeuer → Rapid Nailer | Ohren-Raketen → Ear Rockets | Mega-Nagel → Mega Nail |
| Bathy | Rubber Octopus | Echo im Wasser → Water Echo | Blasenwelle → Bubble Wave | Strudel-Echo → Whirlpool Echo | Blasenschild → Bubble Shield | Saugnapf-Sprechstunde → Suction Checkup |
| Knuckle | Plush Gorilla | Champion-Herz → Champion's Heart | Stoffarm-Hieb → Plush Haymaker | Champion-Runde → Title Bout | Deckung → Guard Up | K.-o.-Schlag → Knockout Punch |
| Clatterjaw | Pull-along Crocodile | Holzpanzer → Wooden Hide | Anlauf-Biss → Running Bite | Volldampf-Biss → Full Steam Bite | Rammsprung → Ram Leap | Entgleist → Derailed |
| Jack Zero | Jack-in-the-Box | Überraschung für alle → Surprise for All | Kisten-Schlag → Box Slam | Riesen-Überraschung → Giant Surprise | Federhieb → Spring Strike | Kiste auf! → Pop Goes the Box! |
| Crash | Stunt Dummy | Crashtest → Crash Test | Rollschuh-Kick → Roller Kick | Totalschaden → Total Wreck | Stuntrausch → Stunt Frenzy; Jubelschrei → Victory Whoop | Kanonenstart → Cannon Launch |
| Maribel | Marionette Ballerina | Fadenpuppen → Thread Puppets | Nadelflug → Needle Flight | Nähkorb → Sewing Basket | Pirouette → Pirouette | Puppenbühne → Puppet Stage |
| Gale | Kite Dragon | Im Wind → In the Wind | Windböe → Gust | Sturmfront → Storm Front | Sturzflug → Nosedive | Windwand → Squall Line |

Gales Windwand heißt bewusst nicht „Wind Wall“, weil die Fähigkeit des Vorbilds in League so heißt. Figuren-eigene Begriffe: angezählt → On the Ropes (Knuckle), vernäht → Stitched (Maribel), Schwung → Momentum (Gale), Box → Box (Jack Zero).

**Waffen und Evolutionen**

| Waffe | Englisch | Evolution | Englisch |
| --- | --- | --- | --- |
| Erbsenpistole | Pea Shooter | Erbsen-MG | Pea Gatling |
| Konfetti-Kanone | Confetti Cannon | Konfetti-Wirbel | Confetti Twister |
| Windrädchen | Pinwheel | Sturmwindrad | Storm Pinwheel |
| Wasserpistole | Water Pistol | Feuerwehrschlauch | Fire Hose |
| Wunderkerzen | Sparklers | Feuerwerk | Fireworks |
| Taschenlampe | Flashlight | Flutlicht | Floodlight |
| Knete-Minen | Putty Mines | Knallknete | Popping Putty |
| Flummi | Bouncy Ball | Endlos-Flummi | Endless Bouncer |
| Dartpistole | Dart Blaster | Dart-Dauerfeuer | Dart Barrage |
| Bumerang | Boomerang | Bumerang-Fächer | Boomerang Fan |
| Bauklotz-Regen | Block Rain | Turmeinsturz | Toppling Tower |
| Murmelschleuder | Marble Slingshot | Murmellawine | Marble Avalanche |
| Spielzeugeisenbahn | Toy Train | Express | Express Train |
| Kühlakku | Ice Pack | Tiefkühlfach | Deep Freeze |
| Glitzerspur | Glitter Trail | Glitzerbombe | Glitter Bomb |
| Nachtlicht | Night Light | Kuschelglut | Cozy Glow |
| Batterie-Blitz | Battery Zap | Kurzschluss-Gewitter | Short-Circuit Storm |
| Aufzieh-Gorilla | Wind-up Gorilla | King-Size-Gorilla | King-Size Gorilla |
| Stecker ziehen | Pull the Plug | Stromausfall | Blackout |
| Aufzieh-Maus | Wind-up Mouse | Mäusefamilie | Mouse Family |
| Dosentelefon | Tin Can Phone | Konferenzschaltung | Conference Call |
| Staffelstab | Relay Baton | Staffellauf | Relay Race |
| Picknickdecke | Picnic Blanket | Familienpicknick | Family Picnic |

Markennamen sind vermieden: Knete heißt „Putty“, die Dartpistole „Dart Blaster“, der Flummi „Bouncy Ball“.

**Passive**

| Passiv | Englisch |
| --- | --- |
| Füllwatte | Stuffing |
| Blechhaut | Tin Skin |
| Schärfer | Sharpener |
| Pflaster | Bandage |
| Batterie | Battery |
| Lupe | Magnifying Glass |
| Sanduhr | Hourglass |
| Sternsticker | Star Sticker |
| Aufziehschlüssel | Wind-up Key |
| Magnet | Magnet |
| Glückswürfel | Lucky Dice |
| Ersatzteile | Spare Parts |

**Augmente**

| Augment | Englisch |
| --- | --- |
| Glaskanone | Handle with Care |
| Schwergewicht | Heavyweight |
| Riesenspielzeug | Giant Toy |
| Taschenformat | Pocket-Sized |
| Dauerfeuer | Full Auto |
| Munitionswahn | Ammo Frenzy |
| Sparschwein | Piggy Bank |
| Hamsterer | Pack Rat |
| Pausenbrot | Lunchbox |
| Staubsauger | Spring Cleaning |
| Nahkampfprofi | Up Close |
| Scharfschütze | Sharpshooter |
| Panzerplatte | Armor Plate |
| Kettenreaktion | Chain Reaction |
| Haustierliebe | Pet Lover |
| Geburtstagsparty | Birthday Party |
| Spinnrad | Prize Wheel |
| Ebbe und Flut | Seesaw |
| Anlauf | Running Start |
| Überstunden | Overtime |
| Bande | Playgroup |
| Erste Hilfe | First Aid |

Drei Augmente sind nicht wörtlich übersetzt, weil die wörtliche Übersetzung dem Swarm-Namen entspräche: Glaskanone, Hamsterer, Ebbe und Flut. Das Augment Staubsauger heißt „Spring Cleaning“, damit es sich vom gleichnamigen Kisten-Drop unterscheidet.

**Gegner**

| Level | Gegner | Englisch |
| --- | --- | --- |
| 1 | Pixel-Schleim | Pixel Slime |
| 1 | Bug-Käfer | Bug Beetle |
| 1 | 8-Bit-Geist | 8-Bit Ghost |
| 1 | Ladekringel | Loading Spinner |
| 1 | Pop-up-Fenster | Pop-up Window |
| 1 | Energie-Timer-Golem (Mini-Boss) | Energy Timer Golem |
| 1 | Lootbox-Mimic (Mini-Boss) | Loot Box Mimic |
| 2 | Glitch-Ameisen | Glitch Ants |
| 2 | Pixel-Wespe | Pixel Wasp |
| 2 | Spam-Mail | Spam Mail |
| 2 | Lag-Schnecke | Lag Snail |
| 2 | Werbebanner | Ad Banner |
| 2 | Daily-Login-Drache (Mini-Boss) | Daily Login Dragon |
| 2 | Akku-Leech (Mini-Boss) | Battery Leech |
| 3 | Staub-Polygon | Dust Polygon |
| 3 | Bluescreen-Fledermaus | Blue Screen Bat |
| 3 | Kabelschlange | Cable Snake |
| 3 | Patch-Notiz | Patch Note |
| 3 | Cheat-Code-Kobold | Cheat Code Goblin |
| 3 | Mikrotransaktions-König (Mini-Boss) | Microtransaction King |
| 3 | Server-Spinne (Mini-Boss) | Server Spider |
| 4 | Fernbedienungs-Drohne | Remote Control Drone |

Weitere Beispiele aus der Stufen-Tabelle: Lag-Phantom → Lag Phantom, Werbebanner-Wand → Ad Banner Wall, Mikrotransaktions-Kobold → Microtransaction Goblin.

**Bosse, Level und Megastrukturen**

| Level | Englisch | Boss | Englisch | Megastruktur | Englisch |
| --- | --- | --- | --- | --- | --- |
| Kinderzimmer | Kid's Room | Der Wurm.exe | Worm.exe | Spieluhr | Music Box |
| Garten | Backyard | Die Akku-Bestie | The Battery Beast | Murmelbahn-Kanone | Marble Run Cannon |
| Dachboden | Attic | Die Lootbox-Königin | The Loot Box Queen | Gefriertruhe | Chest Freezer |
| Wohnzimmer | Living Room | Der Endboss (Konsole) | The Console | Spielzeugsoldaten-Kolonne; Wasserpistolen-Turm | Toy Soldier Column; Water Pistol Turret |

Boss-Phasen: „Akku leer“ → Low Battery, Bluescreen → Blue Screen, Pixelflut → Pixel Flood.

**Zustände und Reaktionen**

| Zustand | Englisch | Reaktion | Englisch |
| --- | --- | --- | --- |
| Nass + Geladen | Wet + Charged | Kurzschluss | Short Circuit |
| Klebrig + Gewirbelt | Sticky + Swept Up | Knäuel | Tangle |
| Brennend + Nass | Burning + Wet | Dampf | Steam |
| Gefroren + Wucht | Frozen + Impact | Zersplittern | Shatter |

**Werte**

| Wert | Englisch |
| --- | --- |
| Bewegungstempo | Move Speed |
| Aufsammelradius | Pickup Radius |
| Krit-Chance | Crit Chance |
| Krit-Schaden | Crit Damage |
| Max. Leben | Max Health |
| Rüstung | Armor |
| Regeneration | Health Regen |
| Schaden | Damage |
| Abklingtempo | Haste |
| Projektilanzahl | Projectile Count |
| Fläche | Area Size |
| Dauer | Duration |
| EP-Gewinn | XP Gain |
| Gold-Gewinn | Gold Gain |

**Spielbegriffe**

| Begriff | Englisch |
| --- | --- |
| Glitch | Glitch |
| EP, EP-Kugel | XP, XP Orb |
| Bonus-Karte | Bonus Card |
| Glitch-Truhe | Glitch Chest |
| Glitch-Portal | Glitch Portal |
| Portal-Ereignisse: Lag, Server voll, Bossrush | Lag, Server Full, Boss Rush |
| Megastruktur | Megastructure |
| Kiste | Crate |
| Heilpaket | Health Pack |
| Staubsauger (Kisten-Drop) | Vacuum |
| Knallerbse | Bang Snap |
| Aufziehschlüssel-Geist | Wind-up Ghost |
| Geschenk | Gift |
| Ping-Rad: Hierher, Gefahr, Brauche Hilfe, Kombo hier, Megastruktur | Ping Wheel: Over Here, Danger, Need Help, Combo Here, Megastructure |
| Aufziehkraft | Wind-up Power |
| Ziele | Objectives |
| Herausforderungs-Modi: Spielzeug-Reset, Dauerlauf, Hardcore, Ohne Treffer, Endlos | Challenge Modes: Toy Reset, Marathon, Hardcore, No-Hit, Endless |
| Spielkiste (nach Version 1) | Toy Box |

Die Schwierigkeiten heißen schon englisch: Story, Hard, Extreme.

## Offene Fragen

- [ ] Freischalt-Bedingungen für Bathy (erste Freischaltung) und Knuckle (zweite) festlegen; beide sollen solo früh erreichbar sein
- [ ] Englische Namen prüfen und freigeben (Vorschläge im Abschnitt „Englische Namen“)
- [ ] Low-Poly-Moodboard und eine Test-Figur erstellen
- [ ] Mini-Boss-Zeitpunkte (3:00, 7:00, 11:00), Wellen-Kurve, EP-Kurve und Gegnerwerte im Prototyp testen
- [ ] Evolutions-Passiv für Bathy, Clatterjaw und Jack Zero klären (Wiki zeigt nur ein Symbol)
- [ ] Kombo-Dauern und KI-Partner für Solo festlegen (später)
- [ ] Musik-Richtung festlegen (später)
- [ ] Story und Welt: Wem gehört das Kinderzimmer, warum kommen die Glitch-Monster? (später)

## Quellen

- [League of Legends Wiki: Swarm](https://wiki.leagueoflegends.com/en-us/Swarm)
- [League of Legends Wiki: Swarm/Weapons](https://wiki.leagueoflegends.com/en-us/Swarm/Weapons)
- [Fandom-Wiki: Swarm](<https://leagueoflegends.fandom.com/wiki/Swarm_(League_of_Legends)>)
- [Mein-MMO: alle Augments auf Deutsch](https://mein-mmo.de/lol-swarm-alle-augments-auf-deutsch/)
- [Mobafire: Swarm Guide](https://www.mobafire.com/league-of-legends/news/swarm-guide)
