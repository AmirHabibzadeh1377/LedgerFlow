# Architecture and decisions

The API and worker share a transactional SQL Server store. Controllers dispatch a contract operation through IDispatcher. The Application project validates the request envelope, the Domain project owns amount parsing and balance arithmetic, and Persistence contains the SQL-dependent command and query handlers. The worker uses the same locking and accounting path. Native Identity tables are generated from the EF model. Five EF Core migrations apply embedded SQL for the schema, natural role permissions, procedures and runtime permissions.

```mermaid
erDiagram
  AspNetUsers ||--o{ Sessions : starts
  Sessions ||--o{ RefreshTokens : rotates
  AspNetUsers ||--o{ Wallets : owns
  Wallets ||--|| WalletBalances : projects
  Wallets ||--|| WalletLimits : limits
  Wallets ||--o{ BalanceHolds : reserves
  Wallets ||--o{ Transactions : participates
  Transactions ||--o| PaymentAttempts : dispatches
  Transactions ||--o{ ProviderEvents : receives
  Transactions ||--o{ TransactionEvents : tracks
  Transactions ||--o| Items : allocates
  Batches ||--|{ Items : includes
  Batches ||--o| JournalEntries : settles
  Transactions ||--o| JournalEntries : posts
  JournalEntries ||--|{ JournalLines : contains
  Accounts ||--o{ JournalLines : records
  Runs ||--o{ StatementRows : imports
  Runs ||--o{ Discrepancies : identifies
  ProviderEvents ||--o{ Discrepancies : disputes
  OutboxMessages ||--o{ InboxMessages : delivers
```

## ADR 1 · Transaction boundary

Financial requests lock the idempotency key before the business reference, parent, users, wallets and accounts. User, wallet and account locks use sorted UUIDs. Disjoint transfers can hold the shared gate concurrently. The worker, administration, reporting and batch paths take the gate exclusively. The procedure checks the caller transaction and lock mode. Long reports can block transfers. No HTTP, Redis or AMQP call is required under that lock. Redis only holds the unfiltered currency list. The posted projection and hold updates participate in the same commit as the journal, state transition, response snapshot and outbox.

## ADR 2 · Representation

All transfer amounts are positive strings in the API and bigint in SQL. Signed batch and aggregate values are decimal or SQL decimal(38,0). Dates are UTC. Status columns use readable SQL strings instead of the proposed smallint encoding. Some projection tables use bespoke keys and timestamp fields. Dapper executes the SQL-heavy handlers alongside EF rather than having a mapped EF entity per table. Reports and lists currently materialize rows before cursor slicing. Cursors use a keyed digest of the actor, filters and last visible identifier.

## ADR 3 · Scope and simulation

One role at a time simplifies conflicting grants. Elevation requires MFA. The sandbox provider uses the persisted payment attempt as its local identity. An explicitly submitted conflicting result after finality creates a discrepancy without rewriting the payment. Submitting SetLimits without If-Match returns 428 and the current ETag to the authorized risk user. The UI requires a second submission. Customer reads stay owner-only.

## ADR 4 · Delivery

Messages stay durable in SQL until RabbitMQ confirms a mandatory persistent publish. A lease bounds an interrupted publish. Consumers validate the stored envelope and commit their inbox before acknowledging. Retries reschedule the SQL outbox. Worker notifications are stored in the local Notification schema. No delivery reaches external recipients.
