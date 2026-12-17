# ADR-005: Lagerbewegungen mit Buchungsart und optionaler Wareneingangs-ID

Datum: 2026-12-15 · Status: Akzeptiert

## Kontext
Die Tabelle `stock_movements` enthielt bisher nur positive Zeilen aus gebuchten Wareneingängen, und jede Zeile hatte zwingend eine `receipt_id`. Der Warenausgang (S07) schreibt negative Zeilen, zu denen es keinen Wareneingang gibt. Siehe ADR-002.

## Entscheidung
Jede Zeile bekommt eine Buchungsart (`type`: `Receipt` oder `Issue`). `receipt_id` darf leer sein, dazu kommt `issue_id` als Verweis auf den Warenausgang. Eine Ausgangszeile übernimmt Charge und MHD der Quellcharge; aus jeder entnommenen Charge entsteht eine eigene negative Zeile.

## Folgen
- Die Tabelle bleibt insert-only: Ein Ausgang ist eine negative Zeile, keine bestehende Zeile wird geändert.
- Jede Zeile hat genau eine Quelle, einen Wareneingang oder einen Warenausgang. Das sichern zwei Ebenen: die Factory-Methoden `ForReceipt` und `ForIssue` in der Domäne und der CHECK-Constraint `ck_stock_movements_one_source` in der Datenbank. Die Domäne schützt den Code, der Constraint auch gegen Wege, die an der Domäne vorbeigehen, etwa rohes SQL.
- Der bestehende Unique-Index über `receipt_id` schützt Ausgangszeilen nicht, weil PostgreSQL NULL-Werte als verschieden behandelt. Darum gibt es einen eigenen Unique-Index über `(issue_id, article_id, batch_number)`.
- Vorhandene Zeilen erhalten per Migration die Buchungsart `Receipt`.
- Der Preis: zwei optionale Spalten statt einer Pflichtspalte. Kommt eine weitere Quelle hinzu, braucht die Tabelle eine weitere Spalte oder eine gemeinsame Quellen-Spalte.

## Erwogene Alternativen
- `receipt_id` bleibt Pflicht, und für jeden Ausgang wird ein Schein-Wareneingang angelegt: verworfen, weil die Daten dann nicht mehr die Wahrheit abbilden. Im Wareneingang stünden Belege für Ware, die nie eingegangen ist.
- Eine eigene Tabelle für Ausgangszeilen: verworfen. Ein- und Ausgänge stehen stattdessen mit einer Buchungsart in derselben Tabelle, und Domäne (Factory-Methoden) und Datenbank (CHECK) halten sie konsistent. So bleibt der Bestand eine einzige Summe über eine Tabelle (ADR-002).
