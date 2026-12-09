# CLAUDE.md: Wareneingang Copilot (code repo)

.NET 8 backend for food wholesale goods receipt: delivery note PDFs are read by an LLM, compared with the purchase order, discrepancies get a RAG-based proposal, stock changes only after human approval. All data is fake.

## Where the plan lives (single source of truth)
The plan, specs and progress are in the Obsidian vault, NOT in this repo:
`../Wareneingang-Copilot-Vault` (adjust the path if the vault is elsewhere; start Claude Code with `--add-dir ../Wareneingang-Copilot-Vault` or run `/add-dir`).

Read before you work, in this order, and only what the task needs:
1. `10-Projects/Wareneingang-Copilot/Slices/<ID>.md`: the slice I name (acceptance criteria, required tests). This is the task.
2. `10-Projects/Wareneingang-Copilot/Domain-Lebensmittel.md`: business rules, data model changes, sample data, the 5 Abweichung types.
3. `10-Projects/Wareneingang-Copilot/Week-1-Spec.md`: tables, endpoints, rules for week 1.
4. `10-Projects/Wareneingang-Copilot/Process.md`: workflow, conventions, test pyramid, Definition of Done.
5. `10-Projects/Wareneingang-Copilot/ADR/` and `Decision-Log.md`: decisions already made. Do not reopen decided items.
6. `10-Projects/Wareneingang-Copilot/Glossary.md`: German term to English code name mapping.

If the vault and this repo disagree, the vault wins for scope, rules and progress; tell me about the mismatch instead of silently choosing.

## Working rules
- One slice per task and one PR per slice. Never start the next slice on your own.
- Test first: write the failing tests from the slice's acceptance criteria, show them to me, then implement until green. Never change a test just to make it pass; if a test is wrong, say why and ask.
- Do not add a library or change a decided technology (EF Core, RabbitMQ, Testcontainers, PostgreSQL) without asking.
- Do not edit the vault's slice `status` or any plan file unless I ask. Propose the change in your reply instead.
- If the slice needs a decision that is open in `Decision-Log.md` (ADR-004, LLM provider, embedding model, project name), stop and ask me.
- I must be able to explain every line. Keep changes small (under about 400 changed lines), explain non-obvious choices briefly, and point out anything I should be able to say in an interview (why Serializable, why outbox, why RabbitMQ).

## Architecture
Four projects under `src/`: Domain (no dependencies), Application (-> Domain), Infrastructure (-> Application; EF Core, RabbitMQ, LLM client), Api (-> Application, Infrastructure; thin). Dependencies point inward only. Tests: `tests/Warehouse.UnitTests`, `tests/Warehouse.IntegrationTests` (Testcontainers, real PostgreSQL).

## Conventions
- Code names in English (PurchaseOrder, DeliveryNote, GoodsReceipt, Discrepancy, StockMovement); German terms only in docs and UI.
- Business errors use the Result pattern; the API returns ProblemDetails. Exceptions only for unexpected failures.
- `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors` on via `Directory.Build.props`.
- `stock_movements` is insert-only. Stock = sum of `quantity_delta` per (article, batch).
- LLM sits behind `IDocumentExtractor` and `IIncidentAdvisor`; tests use fakes; LLM output is JSON validated against a schema by the backend. The AI only proposes; it never writes stock.
- Test names: `Method_Condition_Expected`; Arrange, Act, Assert; tests are independent.
- Commits: written in English, following Conventional Commits 1.0: `type(scope): subject`.
  - Types: `feat`, `fix`, `test`, `docs`, `refactor`, `chore`, `ci`, `build`, `perf`.
  - Scope is optional, lowercase, and names the area (`domain`, `infra`, `api`, `db`, `docker`, `ci`), not the slice id.
  - Subject: imperative mood ("add", not "added"), lowercase start, no trailing period, at most 72 characters.
  - Body (optional, blank line after the subject): explain why, not what. Breaking changes use `!` or a `BREAKING CHANGE:` footer.
  - One logical change per commit; the commit type must match the content (a failing test first is `test:`).
  - Examples: `test(db): add failing migration test on empty PostgreSQL`, `feat(infra): add WarehouseDbContext with suppliers and articles`.
- Branches: `feature/...`, `fix/...`, `chore/...`. Squash merge after green CI; the PR title follows the same commit format.
- Config via appsettings and environment variables; no secrets in git; keep `.env.example` current. Structured logs (Serilog), no personal data.

## Commands
- Build: `dotnet build -c Release`
- Test: `dotnet test -c Release` (integration tests need Docker)
- Format check: `dotnet format --verify-no-changes`
- Run: `docker compose up`

## Definition of Done (per slice)
Acceptance criteria written and covered by tests; all tests pass; CI green; no warnings or forgotten TODOs; README or ADR updated if how to run or a design decision changed; I can explain each new piece of code in my own words.
