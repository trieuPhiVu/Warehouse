# Wareneingang Copilot

Backend (.NET 8) für den Wareneingang im Lebensmittel-Großhandel. Lieferscheine (PDF) werden per LLM ausgelesen, mit der Bestellung abgeglichen und bei Abweichungen mit einem Bearbeitungsvorschlag versehen. Der Bestand ändert sich erst nach Freigabe durch einen Menschen.

> Alle Daten sind erfunden. Das Fachmodell ist stark vereinfacht und ersetzt keine Prozesse der Lebensmittelsicherheit.

Status: im Aufbau (S01 Gerüst und CI, S02 Docker Compose, PostgreSQL, Migrationen, `/health`).

## Starten mit Docker Compose
Voraussetzung: Docker.
```
cp .env.example .env
docker compose up --build
```
1. `cp .env.example .env` legt die lokale Konfiguration an (`.env` steht in `.gitignore`; die Werte in `.env.example` sind nur für die lokale Demo).
2. `docker compose up --build` baut das Api-Image und startet PostgreSQL und die Api. Die Api wartet, bis PostgreSQL gesund ist, und wendet die EF-Core-Migrationen beim Start selbst an (`Database__MigrateOnStartup=true`, nur für die Demo). Dabei werden auch die erfundenen Beispieldaten (2 Lieferanten, 5 Artikel) angelegt.
3. Health-Check öffnen: <http://localhost:8080/health> liefert `Healthy`, wenn die Datenbank erreichbar ist, sonst `Unhealthy` (HTTP 503).
4. Swagger UI: <http://localhost:8080/swagger> (in Compose läuft die Api im Modus Development).

Aufräumen inklusive Datenbank-Volume: `docker compose down -v`.

Ohne Compose startet die Api nur mit der Einstellung `ConnectionStrings__Warehouse`; Migrationen werden dann nur angewendet, wenn `Database__MigrateOnStartup=true` gesetzt ist (Standard: aus).

## Entwicklung
```
dotnet build -c Release
dotnet test -c Release
```
Die Integrationstests starten PostgreSQL per Testcontainers und brauchen daher ein laufendes Docker.
Der Plan liegt nicht in diesem Repository, siehe `CLAUDE.md`.
