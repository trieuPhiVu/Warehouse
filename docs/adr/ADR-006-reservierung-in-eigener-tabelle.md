# ADR-006: Reservierung in eigener Tabelle, Charge per FEFO beim Reservieren

Datum: 2026-12-17 · Status: Vorgeschlagen

## Kontext
Reservierte Ware darf nicht an andere Kunden ausgeliefert werden, und der verfügbare Bestand muss je Charge berechnet werden (S08). Das Lagerbuch ist die Wahrheit über die tatsächlich vorhandene Ware (ADR-002). Offen war, wo eine Reservierung steht und an welcher Charge sie hängt.

## Entscheidung
Reservierungen stehen in eigenen Tabellen: `reservations` (Kopf mit `article_id`, `status` `Active` oder `Cancelled`, `created_at`) und `reservation_lines` (je Charge eine Zeile mit Chargennummer, MHD und Menge). Das Lagerbuch bleibt unverändert. Die Charge wird beim Reservieren per FEFO gewählt, auf Basis der verfügbaren Menge.

Verfügbar je Charge = Summe im Lagerbuch minus Summe der Zeilen aktiver Reservierungen. Reservieren, Warenausgang und `GET /stock` rechnen über dieselbe Stelle (`AvailableStock`), damit sie nicht auseinanderlaufen. `GET /stock` zeigt je Charge zusätzlich `reserved` und `available`.

## Folgen
- Das Lagerbuch bedeutet weiter "Ware im Regal". Eine Reservierung aufheben ist ein Statuswechsel an einer Zeile, keine Gegenbuchung.
- Der Status steht nur im Kopf, die Zeilen werden nur eingefügt. Stornieren kann die Zeilen daher nicht inkonsistent zurücklassen, und die Historie bleibt vollständig.
- Reservieren liest zwei Quellen (Lagerbuch und Reservierungen) und schreibt dann. Beides läuft in einer Serializable-Transaktion. Zwei gleichzeitige Reservierungen lesen beide "80 verfügbar" und fügen verschiedene Zeilen ein: Es gibt keine Zeile, die beide ändern, daher würden Zeilensperren oder eine Versionsspalte den Konflikt nicht bemerken (Write Skew). Serializable erkennt ihn, der Verlierer erhält den Fehler 40001. Das erneute Versuchen folgt in S09 (ADR-007).
- Stornieren läuft ohne Serializable-Transaktion: Es erhöht nur die verfügbare Menge und kann `available >= 0` nicht verletzen.
- Der Bestandswächter `available >= 0` lässt sich nicht als CHECK in der Datenbank ausdrücken, weil er über zwei Tabellen geht. Er wird durch die Transaktion und die Tests gesichert.
- Eine reservierte Charge kann ablaufen, bevor sie ausgeliefert wird. Eine Reservierung hat noch keine Frist.
- S08 sperrt und storniert nur. Ein Warenausgang verbraucht Reservierungen noch nicht: Auch der reservierende Kunde wird bis zu diesem Schritt wie jeder andere blockiert.
- Ein Unique-Index über `(reservation_id, batch_number, best_before_date)` und ein CHECK `quantity > 0` sichern die Zeilen. Eine Charge ist wie im Lagerbuch die Kombination aus Chargennummer und MHD; einen Fremdschlüssel auf eine Chargentabelle gibt es nicht, weil es sie nicht gibt.

## Erwogene Alternativen
- Reservierung als Zeile mit eigener Buchungsart im Lagerbuch: verworfen. Tatsächlicher und verfügbarer Bestand würden sich vermischen, und jede Bestandsabfrage müsste nach der Art filtern.
- Reservierung je Artikel ohne Charge: verworfen. Das widerspricht "verfügbar je Charge" und macht FEFO unklar.
- Nur die Menge halten und die Charge erst beim Ausliefern wählen: verworfen, weil die verfügbare Menge je Charge dann nicht stimmt. Der Preis der gewählten Variante: Die Charge wird früher festgelegt als nötig.
