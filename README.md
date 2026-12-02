# Emberwatch

Tower-Defense mit Held, endlosen Wellen und zehn Nebelfürsten. Dieses Repository ist die Unity-Version des Browser-Prototyps.

**Stand:** Phase 1, spielbarer Kern. Die Spiellogik (Wellen, Gegner, Held, Türme, Münzen, Bosstricks 1–4) ist aus dem Prototyp portiert. Grafik ist noch Platzhalter: Würfel, Kapseln und Zylinder.

## Projekt öffnen (einmalig, etwa 10 Minuten)

1. **Unity Hub** installieren und darin **Unity 6 (LTS)** hinzufügen. Für Handy-Builds die Module *Android Build Support* und bei Bedarf *iOS Build Support* mit anhaken.
2. Dieses Repository auf deinen PC klonen, zum Beispiel mit GitHub Desktop.
3. Im Unity Hub **New project** wählen, Vorlage **Universal 3D**, und als Speicherort **genau diesen Repository-Ordner** angeben. Unity legt dann `ProjectSettings`, `Packages` und eine Beispielszene an, die Skripte unter `Assets/Emberwatch` sind schon da.
   - Falls Unity meckert, dass der Ordner nicht leer ist: Projekt in einem leeren Ordner anlegen und danach den Ordner `Assets/Emberwatch` und die Dateien `.gitignore` und `.gitattributes` aus dem Repository hineinkopieren.
4. Prüfen, dass das Paket **Input System** installiert ist (Window → Package Manager). In der Universal-3D-Vorlage von Unity 6 ist es normalerweise schon dabei.
5. Auf **Play** drücken. Das Spiel startet von selbst in jeder Szene, du musst nichts in die Szene ziehen.
6. Danach `ProjectSettings` und `Packages` mit committen, damit alle dieselben Einstellungen haben.

## Steuerung

- **PC:** WASD oder Pfeiltasten.
- **Handy / Maus:** gedrückt halten und ziehen wie ein Joystick.
- Auf einem Bauplatz stehen bleiben: nach 1 Sekunde wird gebaut oder verbessert, wenn genug Münzen da sind.

Im Inspector des Objekts *Emberwatch* (während Play) lassen sich **Machtstufe** und **Held** zum Testen ändern.

## Aufbau

| Ordner | Inhalt |
| --- | --- |
| `Assets/Emberwatch/Scripts/Sim` | Reine Spiellogik ohne Unity-Abhängigkeit: Formeln (`Balance.cs`), Inhalte (`Content.cs`), Lauf (`GameSim.cs`), Balancing-Bot (`SimBot.cs`) |
| `Assets/Emberwatch/Scripts/Game` | Unity-Teil: Darstellung, Steuerung, Anzeige (`GameView.cs`) |
| `Assets/Emberwatch/Tests/EditMode` | Tests für Formeln und Bot-Läufe |
| `Docs` | Plan und Notizen |

Die Simulation läuft absichtlich ohne Grafik. So kann der Bot in den Tests viele Läufe in Sekunden durchrechnen, genau wie beim Balancing des Prototyps.

## Tests ausführen

Window → General → **Test Runner** → EditMode → *Run All*.

## Nächste Schritte

Siehe [Docs/Plan.md](Docs/Plan.md).
