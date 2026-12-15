# ADR-001: EF Core statt Dapper und DbUp

Datum: 2026-12-09 · Status: Akzeptiert

## Kontext
Für PostgreSQL brauchen wir Datenzugriff und Schema-Verwaltung. In .NET-Stellenanzeigen wird EF Core am häufigsten genannt.

## Entscheidung
EF Core mit Fluent API und Migrationen (Npgsql). Migrationen werden nur in der Demo beim Start automatisch angewendet.

## Folgen
Wenig Zugriffscode, Migrationen sind dabei. Dafür muss man die erzeugten Abfragen im Blick behalten (zum Beispiel rechnet PostgreSQL die Summe in `GET /stock`, siehe ADR-002) und die Serializable-Transaktion beim Buchen bewusst setzen.

## Erwogene Alternativen
Dapper mit DbUp: mehr Kontrolle über das SQL, aber mehr wiederholter Code.

EF Core wurde gewählt, weil es Migrationen gut unterstützt und weil LINQ inzwischen mächtig genug ist, um die nötigen Abfragen ohne handgeschriebenes SQL auszudrücken.
