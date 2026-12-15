# ADR-003: Testcontainers statt In-Memory-Datenbank

Datum: 2026-12-09 · Status: Akzeptiert

## Kontext
Integrationstests müssen sich wie echtes PostgreSQL verhalten: Serializable-Transaktionen, Fehlercode 40001, Unique-Indizes und Trigger.

## Entscheidung
Integrationstests laufen gegen ein echtes PostgreSQL, das Testcontainers startet. In der CI nutzt der Ubuntu-Runner das vorhandene Docker.

## Folgen
Die Tests sind nah an der Wirklichkeit und etwas langsamer als In-Memory. Zum Testen braucht man Docker.

## Erwogene Alternativen
EF Core InMemory oder SQLite: schnell, bilden das Verhalten von PostgreSQL aber nicht ab, zum Beispiel nicht den gleichzeitigen Buchungskonflikt.
