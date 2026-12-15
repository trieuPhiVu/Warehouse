# ADR-002: Bestand wird aus Lagerbewegungen berechnet

Datum: 2026-12-09 · Status: Akzeptiert

## Kontext
Der Bestand muss stimmen, sich bis zur Ursache zurückverfolgen lassen und bei gleichzeitigen Zugriffen sicher bleiben.

## Entscheidung
Die Tabelle `stock_movements` wird nur ergänzt (INSERT), nie geändert oder gelöscht. Der Bestand ist die Summe von `quantity_delta` je Artikel, Charge und MHD. Die Summe rechnet die Datenbank (SQL), nicht die Anwendung.

## Folgen
Jede Zahl ist zurückverfolgbar, und eine Korrektur ist eine Gegenbuchung. `SaveChanges` lehnt Änderungen und Löschungen an `stock_movements` ab. Dieselbe Charge mit zwei MHD erscheint in `GET /stock` als zwei Zeilen, damit ein Tippfehler sichtbar bleibt. Die Summenabfrage kann bei vielen Daten langsam werden; gemessen wird in S26.

## Erwogene Alternativen
Eine von Hand geänderte Mengenspalte: schnell, aber sie läuft leicht auseinander und hat keine Historie.
