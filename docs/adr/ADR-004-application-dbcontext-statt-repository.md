# ADR-004: IApplicationDbContext statt Repository

Datum: 2026-12-09 · Status: Akzeptiert

## Kontext
Bei EF Core ist `DbContext` bereits Repository und Unit of Work. Eine zusätzliche Repository-Schicht würde nur weiterreichen.

## Entscheidung
Die Anwendungsschicht greift über das Interface `IApplicationDbContext` auf die Datenbank zu (Variante A). Es gibt keine Repository- und Unit-of-Work-Klassen.

## Folgen
Weniger dünne Klassen, und Abfragen wie die Summe in `GET /stock` bleiben flexibel. Der Preis: die Anwendungsschicht hängt vom EF-Core-Paket ab. Die Isolationsstufe liegt im relationalen EF-Paket, das Application nicht kennt, darum bietet das Interface `BeginSerializableTransactionAsync` an.

## Erwogene Alternativen
Repository und Unit of Work (Variante B): einheitlich und leichter austauschbar, aber deutlich mehr Code für wenig Nutzen.
