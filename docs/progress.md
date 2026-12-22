# LedgerFlow

Sequence and acceptance gates follow ledgerflow/START-HERE.md. Verify each increment before advancing. Use synthetic data exclusively.

Specification extracted and reviewed. python docs/ledgerflow/verify.py passed. Docker unavailable locally. LocalDB selected for SQL checks.

## Phase 0
SDK 10.0.103. dotnet restore, build --no-restore and test --no-build passed (6), including SQL 2025 LocalDB startup and repeated migrator. Corrected malformed test connection string. Docker and CI unverified.

## Phase 1
 build and SQL access tests passed. Route reflection checks are not success tests. Staff provisioning and the customer browser journey were exercised later.

## Phase 2
 corrected SQL reserved identifier. Wallet uniqueness race, owner isolation, money validation, idempotency and migrations tested. Phase 7 replaced global serialization on transfer and reservation paths with ordered locks. The fault injection test subsequently verified rollback.

## Phase 3
 106 passed after fixing test imports. T12/T13 independent SQL connections and barrier, direct repeated inbox consumption, balance/hold reconciliation. RabbitMQ transport untested.

## Phase 4
 fixed datetime2 precision in queue queries. Withdrawal cancellation, timeout then success/failure, competing refunds verified. Additional reversal and crash scenarios pending.

## Phase 5
 111 passed, reference flow (10 lines, 24000000 per side), approval separation, summary, CSV, exact match and amount discrepancy passed. Broker, failure injection, reporting edge cases outstanding.

## Phase 6
 ng build passed. tools/check-ui.ps1 passed in Edge against Kestrel and isolated LocalDB, registration, login, wallet creation and second-account denial. The interrupted-response and reload scenario subsequently passed as well. Staff browser paths remain unverified.

## Phase 7

Local evidence after the concurrency migration and CLI changes

- `dotnet clean -c Release`, `dotnet restore --locked-mode`, `dotnet build -c Release --no-restore` succeeded with zero warnings and errors.
- With LedgerHttp=1 and a new SQL Server LocalDB 2025 database, `dotnet test --no-build -c Release` passed 15 unit, 83 architecture/route and 43 integration cases. Parallel database creation initially raced. Fixture setup now runs sequentially and contention scenarios retain separate connections and barriers.
- `tools/coverage.py` compared successful HTTP operation IDs with API.txt. All 82 matched. Staff flows in HTTP mode enroll synthetic employees and verify TOTP. Contention and injected failure tests exercise SQL directly. See [coverage](coverage.md) and [T01 through T50](acceptance.md).
- `tsc --noEmit` and Angular production build succeeded. `tools/check-ui.ps1 -Configuration Release` passed two Edge tests. The browser test uses a static Kestrel test host.
- `tools/recovery.ps1` created a copy-only LocalDB backup, verified it, restored a distinct database and ran CHECKDB. The backup and restored files live in ignored .local. The local synthetic databases have been retained.
- CI, base Compose and CI override YAML parsed successfully. They have not run here. The broker-recovery script tests dead-letter routing, offline acceptance and publication after recovery in the Compose job.
- Local SQL load measurements are in [load.json](load.json). The workload excludes HTTP and broker latency.

### Initial local limitations (superseded by the Docker verification below)

No Docker CLI or daemon was available in this workspace. The next verification is the Compose job on SQL Server 2022 and RabbitMQ, including the restricted runtime login, real broker outage, dead-letter routing, Redis outage, reusing persistent volumes and image packaging. GitHub Actions has not been run or published. The simulator is entirely local. No live payment system was contacted.

The first local pass exercised phase 7 with gaps. Architecture deviations include string status columns, SQL-dependent handlers in Persistence, exclusive gates for worker, reporting and administration, and in-memory slicing for lists. The EF migration scripts carry the relational schema outside of the Identity model. The acceptance matrix links scenarios to the current evidence. No public deployment was performed.

### Final shared-destination run

Twenty users over 300.8 seconds generated 7352 requests. 6112 posted, 620 replayed and 620 produced expected conflicts. Unexpected errors totaled 0. The destination had 6112 units and SQL invariants passed. p50, p95 and p99 were 17.45, 43.39 and 77.04 ms respectively.

## Follow-up acceptance work

Added coverage for T04, T08, T16, T20, T29 and T31. The second load fixture used actual HTTP requests through Kestrel against LocalDB for 302.57 seconds. It posted 2060 transfers, replayed 220 and returned 220 expected conflicts with zero server errors. See [HTTP results](load-http.json). The fixture creates authenticated synthetic sessions before starting the timer. AMQP transport recovery runs separately.

The loopback-only Compose acceptance overlay exposes SQL on 11433 and AMQP on 15673. Run tools/accept-stack.ps1 only on the dedicated synthetic stack. It recreates containers while retaining volumes and tests restart, RabbitMQ and Redis outages, DLQ routing, SQL Server 2022 and the Edge browser. The normal suite excludes Transport and Load, which are explicitly invoked by the script.

## Docker verification

- Installed Docker Desktop 4.103.0 with WSL 3.0.5.0. Engine 29.10.2 and Compose 5.8.1. The Linux VM and image data are on drive D.
- SQL Server 2022 Developer 16.0.4335.5 ran in the SQL container. Migrations completed using an administrative connection. API and Worker use the restricted ledgerapp login.
- Built the containers with tools/local-images.ps1 using locally published .NET binaries and Angular build output. The full multi-stage image build and hosted Actions run were not executed.
- Corrected worker SQL error 650 by explicitly scoping outbox leases to READ COMMITTED and adding READCOMMITTEDLOCK. Bounded Redis reads and writes after the outage test exposed a timeout. The first SQL test run was interrupted by container recreation. All suites ran again on isolated databases.
- SQL Server 2022 functional suite passed 15 unit, 83 architecture/route and 49 integration tests. All 82 HTTP operations were observed successfully and compared with the reference. The separate real RabbitMQ test passed with both publisher and consumer interruptions.
- tools/broker-recovery.py passed with the real DLQ, stopped RabbitMQ and Redis, one dispatch on recovery, service log checks, full SQL/API/worker/web recreation, retained cookies and reference/intent checks. Two Playwright cases passed on the HTTPS Compose site.
- tools/stack-demo.py passed against the actual stack. The reference accounts had 6500000 and 2000000 available, no holds, zero clearing, Bank debit 8500000 and 24000000 on each side across 5 entries and 10 lines. Exact and altered statements produced two and one matches respectively.
- Verified a SQL Server 2022 COPY_ONLY backup, RESTORE VERIFYONLY, separate restore and DBCC CHECKDB. The restored journal had five entries, ten lines, equal totals of 24000000. No data volumes were deleted.

Final local acceptance passed 50 scenario groups. See [verification](verification.md), [acceptance](acceptance.md) and [load](load-sql2022.json).
After closing the temporary SQL and AMQP test ports, the normal Compose stack returned HTTP 200 on the panel, API readiness and worker readiness. SQL retained five entries, ten lines and 8500000 total posted minor units. Only 127.0.0.1:8443 is published.
 
## Panel follow-up
Angular production build and local Compose web replacement succeeded. Role and permission forms now load selectable options. MFA supports Persian and Arabic digits. Logout no longer replaces an unresolved financial request. Edge passed 3/3 tests against the local TLS stack including MFA activation and sign-in, owner isolation, and recovery after reload, logout and re-login with the same idempotency key. The prior backend acceptance run remains the baseline. Staff selection controls were build-checked only.

## Role-specific dashboard and operational checks
Added currency-specific daily aggregates, asset and liability balances, outgoing velocity warnings, per-role workspaces, table filters, audit alerts, health checks and a read-only reconciliation command. See [operations guide](operations-dashboard.md).

On SQL Server 2022 all 148 core tests passed with 82 HTTP operations. The broker interruption, restart, transport and five-minute load checks passed. The first restart exposed a race with database recovery. Compose now checks access to the existing database before migration. Angular compilation, TypeScript and eight browser cases passed on the deployed local stack. The last reconciliation found no accounting mismatches. Two synthetic payments had unknown outcomes and one discrepancy was open. See [verification](verification.md).

## 22 December 2026 UTC · Reconciliation review

The intentional one-rial statement mismatch was resolved through the finance API after matching the original statement to the applied provider event and both journal lines for 1,500,000 IRR. The latest read-only check shows zero open discrepancies, zero accounting mismatches and two unknown 500 IRR outage deposits without provider outcomes. Neither was posted. Both journal sides total 24,000,000 IRR.

The updated Angular build and all nine Edge cases passed together in 22.5 seconds, including simulator review and cancellation. The admin test now locates the detail field independently of table content. An immediate repeat encountered the one-minute rate limit. The final run retained the limiter. All four health probes returned 200. The backend, load and recovery results above belong to the previous run.
## Unified administration · 22 December 2026 UTC

Applied migration 20261222000100_SuperAdmin. Built Release and Angular production, checked TypeScript, then deployed API, worker and web from local artifacts. SQL Server 2022 passed 15 unit, 83 architecture and 51 integration checks. The HTTP harness covered all 82 operations. UnifiedDashboardKeepsFinancialSeparation verifies permission coverage, ordinary admin isolation, ownership, grant restrictions, independent settlement approval and sandbox-only access. Nine existing browser cases passed, plus a separate Edge run signed in using the delivered synthetic SuperAdmin account and navigated all 15 dashboard links, including preference changes and a mobile width check. Four readiness and liveness probes returned HTTP 200. Both journal totals remained 24000000 IRR, zero open differences and two prior unknown deposits. Load and outage tests were not repeated for this update.
