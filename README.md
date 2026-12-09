# Wareneingang Copilot

Backend (.NET 8) für den Wareneingang im Lebensmittel-Großhandel. Lieferscheine (PDF) werden per LLM ausgelesen, mit der Bestellung abgeglichen und bei Abweichungen mit einem Bearbeitungsvorschlag versehen. Der Bestand ändert sich erst nach Freigabe durch einen Menschen.

> Alle Daten sind erfunden. Das Fachmodell ist stark vereinfacht und ersetzt keine Prozesse der Lebensmittelsicherheit.

Status: im Aufbau (S01, Gerüst und CI).

## Entwicklung
```
dotnet build -c Release
dotnet test -c Release
```
Der Plan liegt nicht in diesem Repository, siehe `CLAUDE.md`.
