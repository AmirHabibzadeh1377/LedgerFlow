# Verification record

Local execution on 21 December 2026 UTC. The [acceptance matrix](acceptance.md) maps grouped scenarios to evidence. These are not fifty independent test processes.

|Suite|Observed result|
|---|---|
|Core tests with SQL Server 2022|15 unit, 83 architecture and contract checks, 50 integration tests passed including the outgoing velocity window|
|HTTP coverage|82 distinct successful operations matched API.txt|
|RabbitMQ publisher and consumer interruptions|1 transport test passed against RabbitMQ and SQL Server 2022|
|HTTPS web panel|8 Edge / Playwright cases passed via nginx including five staff roles, mobile width, admin search, CSV and MFA|
|Docker recovery|Malformed payload dead-lettered. Broker and Redis stopped and restarted. One dispatch. Recreated SQL, API, worker, migrator and web with persisted state. No tested secrets found in service log scans.|
|Financial demo|Five journals, ten lines, both sides 24000000, net clearing zero, no active reservation on either demo wallet|
|Backup rehearsal|SQL Server 2022 restored to a new database with VERIFYONLY, CHECKDB, entry count and balanced totals verified|
|Load|1 five-minute HTTP run passed, details below|

## Load measurement

The timed workload used a Kestrel test host, SQL Server 2022 in Docker, synthetic customer sessions and a common destination. It measured HTTP and SQL, excluding AMQP latency. Recipient notifications and broker re-delivery were tested separately. The resulting latency reflects a shared development machine and concurrent test activity. This is not a capacity guarantee.

20 virtual users sent 2382 requests in 302.88 seconds. The API posted 1982 transfers, replayed 200 requests and rejected 200 duplicate references. Zero unexpected failures and zero 5xx responses. Final target balance 1982. Ledger invariants held. p50 80.96 ms, p95 278.08 ms, p99 905.98 ms. Throughput 7.86 requests per second. See [measurements](load-sql2022.json).

## Dashboard verification

The final read-only reconciliation reported zero entry, wallet, posting and settlement mismatches. The simulation contained one open discrepancy and two unknown payments after outage tests. They remain available for review. The backup rehearsal above predates the dashboard update. SQL readiness now waits for database access during restart. After restoring private ports all four health routes returned HTTP 200.

## Scope

All runs were local. The GitHub Actions workflow was not dispatched. The container builds used local precompiled output. Acceptance covers the documented synthetic sandbox only. The HTTPS certificate is self-signed. A development key ring persists on the Docker keys volume without an external key-encryption service. No bank or external notification provider is connected.

## 22 December 2026 UTC · Reconciliation review

The intentional one-rial statement mismatch was resolved through the finance API after matching the original statement to the applied provider event and both journal lines for 1,500,000 IRR. The latest read-only check shows zero open discrepancies, zero accounting mismatches and two unknown 500 IRR outage deposits without provider outcomes. Neither was posted. Both journal sides total 24,000,000 IRR.

The updated Angular build and all nine Edge cases passed together in 22.5 seconds, including simulator review and cancellation. The admin test now locates the detail field independently of table content. An immediate repeat encountered the one-minute rate limit. The final run retained the limiter. All four health probes returned 200. The backend, load and recovery results above belong to the previous run.
## Unified administration · 22 December 2026 UTC

Applied migration 20261222000100_SuperAdmin. Built Release and Angular production, checked TypeScript, then deployed API, worker and web from local artifacts. SQL Server 2022 passed 15 unit, 83 architecture and 51 integration checks. The HTTP harness covered all 82 operations. UnifiedDashboardKeepsFinancialSeparation verifies permission coverage, ordinary admin isolation, ownership, grant restrictions, independent settlement approval and sandbox-only access. Nine existing browser cases passed, plus a separate Edge run signed in using the delivered synthetic SuperAdmin account and navigated all 15 dashboard links, including preference changes and a mobile width check. Four readiness and liveness probes returned HTTP 200. Both journal totals remained 24000000 IRR, zero open differences and two prior unknown deposits. Load and outage tests were not repeated for this update.
