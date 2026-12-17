# Wareneingang Copilot

Backend (.NET 8) für den Wareneingang im Lebensmittel-Großhandel. Lieferscheine (PDF) werden per LLM ausgelesen, mit der Bestellung abgeglichen und bei Abweichungen mit einem Bearbeitungsvorschlag versehen. Der Bestand ändert sich erst nach Freigabe durch einen Menschen.

> Alle Daten sind erfunden. Das Fachmodell ist stark vereinfacht und ersetzt keine Prozesse der Lebensmittelsicherheit.

Status: im Aufbau. Vorhanden sind der manuelle Wareneingang (Bestellung anlegen, Wareneingang mit Charge und MHD erfassen, buchen, den Bestand ansehen) der Warenausgang nach FEFO und die Reservierung von Ware. PDF und LLM sowie Abweichungen folgen.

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

## Endpunkte
| Endpunkt | Zweck |
| --- | --- |
| `POST /purchase-orders` | Bestellung mit Positionen anlegen |
| `GET /purchase-orders/{id}` | Bestellung ansehen |
| `POST /goods-receipts` | Wareneingang als Entwurf anlegen (je Position Charge und MHD) |
| `POST /goods-receipts/{id}/book` | Wareneingang buchen; ein zweites Buchen liefert 409 |
| `GET /stock` | Bestand je Artikel und Charge mit `quantity`, `reserved` und `available`; Chargen mit Bestand 0 und Entwürfe zählen nicht |
| `POST /goods-issues` | Warenausgang anlegen und in einem Schritt ausbuchen (FEFO); zu wenig Bestand liefert 409 und es wird nichts geschrieben |
| `POST /reservations` | Ware eines Artikels reservieren (Charge per FEFO); mehr als verfügbar liefert 409 und es wird nichts geschrieben |
| `DELETE /reservations/{id}` | Reservierung stornieren (Status `Cancelled`); zweites Stornieren liefert 409, unbekannte Id 404 |
| `GET /stock/{articleNumber}/movements` | Lagerbewegungen eines Artikels, älteste zuerst, mit `type` (`Receipt` oder `Issue`), `receiptId` und `issueId`; unbekannter Artikel: 404 |
| `GET /health` | Gesundheitsprüfung |

### Warenausgang (FEFO)
Der Body ist `{ "customerName": "...", "lines": [{ "articleNumber": "...", "quantity": 50 }] }`. Die Antwort ist 201 mit `Location`; `GET /goods-issues/{id}` gibt es noch nicht.
- FEFO: Die Charge mit dem frühesten MHD wird zuerst genommen, bei gleichem MHD die niedrigere Chargennummer. Aus jeder Charge wird nur die nötige Menge genommen, und jede Charge ergibt eine negative Zeile in `stock_movements`.
- Abgelaufene Chargen (MHD vor heute) werden übersprungen, ein MHD von heute gilt noch. "Heute" ist das UTC-Datum.
- Mehrere Zeilen für denselben Artikel werden zusammengezählt, bevor FEFO läuft.
- Reicht der Bestand für eine Zeile nicht, wird der ganze Beleg abgelehnt (409, Fehlercode `Stock.Insufficient`). Ungültige Eingaben liefern 400 mit `Issue.CustomerRequired`, `Issue.NoLines`, `Issue.InvalidQuantity` oder `Issue.ArticleNotFound`.
- Bekannte Grenze: Buchen zwei Requests gleichzeitig dieselbe Ware, verliert einer mit einem Datenbankfehler (HTTP 500). Das erneute Versuchen folgt später.

### Reservierung
Der Body ist `{ "articleNumber": "...", "quantity": 30 }`. Die Antwort ist 201 mit `{ "id": "...", "lines": [{ "batchNumber", "bestBeforeDate", "quantity" }] }` und `Location`; `GET /reservations/{id}` gibt es noch nicht.
- Eine Reservierung hält Ware eines Artikels und verteilt sie per FEFO auf Chargen. Das Lagerbuch ändert sich nicht (ADR-006).
- Verfügbar je Charge = Bestand minus aktive Reservierungen. Der Warenausgang und weitere Reservierungen rechnen mit dem verfügbaren Bestand; reservierte Ware geht also nicht an andere Kunden.
- Reicht die verfügbare Menge nicht, liefert die Api 409 mit `Stock.Insufficient`. Ungültige Eingaben liefern 400 mit `Reservation.InvalidQuantity` oder `Reservation.ArticleNotFound`. Stornieren liefert 204, `Reservation.AlreadyCancelled` (409) oder `Reservation.NotFound` (404).
- Bekannte Grenzen: Ein Warenausgang verbraucht Reservierungen noch nicht, und eine Reservierung hat keine Frist. Wie beim Warenausgang verliert bei gleichzeitigen Requests einer mit einem Datenbankfehler (HTTP 500); das erneute Versuchen folgt später.

## Ausprobieren: von der Bestellung zum Warenausgang
Die Api läuft auf <http://localhost:8080>. Der Lieferant `11111111-0000-0000-0000-000000000001` (Molkerei Weidenhof GmbH) und die Artikel `200101` (Naturjoghurt) und `200301` (Butter) gehören zu den Beispieldaten. Alles lässt sich auch in der Swagger UI klicken; hier dieselben Schritte mit `curl`:
```
# 1. Bestellung anlegen (die Nummer ist eindeutig; ein zweiter Versuch liefert 409)
ORDER=$(curl -si -X POST localhost:8080/purchase-orders -H 'Content-Type: application/json' \
  -d '{"number":"4500012345","supplierId":"11111111-0000-0000-0000-000000000001","lines":[{"articleNumber":"200101","quantity":200},{"articleNumber":"200301","quantity":50}]}' \
  | grep -i '^location:' | sed 's#.*/##' | tr -d '\r')

# 2. Wareneingang als Entwurf anlegen; der Bestand ist noch leer
RECEIPT=$(curl -s -X POST localhost:8080/goods-receipts -H 'Content-Type: application/json' \
  -d '{"orderId":"'"$ORDER"'","lines":[{"articleNumber":"200101","quantity":120,"batchNumber":"J1201","bestBeforeDate":"2027-01-10"},{"articleNumber":"200301","quantity":50,"batchNumber":"B1120","bestBeforeDate":"2027-02-20"}]}' \
  | sed -E 's/.*"id":"([^"]+)".*/\1/')
curl -s localhost:8080/stock

# 3. Buchen (204), danach Bestand und Bewegungen ansehen
curl -s -o /dev/null -w '%{http_code}\n' -X POST localhost:8080/goods-receipts/$RECEIPT/book
curl -s localhost:8080/stock
curl -s localhost:8080/stock/200101/movements

# 4. Warenausgang: 50 Joghurt gehen an einen Kunden (201); der Bestand sinkt auf 70
curl -s -X POST localhost:8080/goods-issues -H 'Content-Type: application/json' \
  -d '{"customerName":"Gasthaus Zur Linde","lines":[{"articleNumber":"200101","quantity":50}]}'
curl -s localhost:8080/stock
curl -s localhost:8080/stock/200101/movements

# 5. Mehr ausbuchen als vorhanden: 409 mit Fehlercode Stock.Insufficient, nichts ändert sich
curl -s -X POST localhost:8080/goods-issues -H 'Content-Type: application/json' \
  -d '{"customerName":"Gasthaus Zur Linde","lines":[{"articleNumber":"200101","quantity":500}]}'

# 6. Reservieren: 30 Joghurt werden gehalten; reserved steigt, available sinkt, quantity bleibt
RES=$(curl -s -X POST localhost:8080/reservations -H 'Content-Type: application/json' \
  -d '{"articleNumber":"200101","quantity":30}' | sed -E 's/.*"id":"([^"]+)".*/\1/')
curl -s localhost:8080/stock

# 7. Stornieren (204): die 30 sind wieder verfügbar
curl -s -o /dev/null -w '%{http_code}\n' -X DELETE localhost:8080/reservations/$RES
```

## Entwicklung
```
dotnet build -c Release
dotnet test -c Release
dotnet format --verify-no-changes
```
Die Integrationstests starten PostgreSQL per Testcontainers und brauchen daher ein laufendes Docker.

Architekturentscheidungen stehen in [`docs/adr/`](docs/adr/). Der Plan liegt nicht in diesem Repository, siehe `CLAUDE.md`.
