# Sandbox operations

## Startup and monitoring

Check the health routes from inside the service network. API readiness checks connectivity and pending migrations. Worker readiness additionally requires its broker channel. Keep the data-protection key ring with the SQL volume so TOTP secrets survive restarts. Stop the worker and API before changing a database connection. Preserve the environment file outside version control.

Worker Checks reads pending outbox age, dead messages, unknown payments and open differences each minute. A serializable check on startup and each UTC day reports missing entries, unequal lines and differences between ledger, holds and balances. It never writes repairs. An unknown withdrawal continues to reserve its full amount. Check the original provider reference in the sandbox queue before confirming any result.

To replace a lost authenticator on the local demo, run `docker compose exec api dotnet LedgerFlow.Api.dll reset-mfa user@example.invalid` in deploy. The CLI requires the account password and confirmation from the new authenticator. It invalidates existing sessions and records the reset.

## Redelivery

1. Inspect outbox EventId, Type, Attempts, LeaseUntil, PublishedAt and DeadAt and compare InboxMessages by EventId. Inspect the ledger.dead queue without deleting the original record.
2. Resolve connectivity or schema errors locally. Confirm that the event belongs to this synthetic database. A duplicate consumer delivery must find its existing inbox row.
3. From deploy run `docker compose exec api dotnet LedgerFlow.Api.dll replay EVENT_UUID` to requeue the same envelope with an audit record. Never manufacture a replacement financial request or a different provider reference.
4. Check inbox uniqueness, journal uniqueness, receipt recipients and current business status. A failed batch uses RetrySettlement after the failure cause is understood.

## Restore rehearsal

Run tools/check-ui.ps1 first to create the isolated browser fixture. Then use tools/recovery.ps1 for LocalDB. It creates a copy-only backup and a distinct restore target and runs VERIFYONLY and DBCC CHECKDB. Keep its files while the restored database is attached. For Docker perform the equivalent operation with a fresh database and container paths, using RESTORE FILELISTONLY to determine logical names. Do not use REPLACE.

Keep restored applications offline until the journal, holds and outbox have been compared. For a projection mismatch take another backup and review the affected wallets with the auditor. Recompute the expected posted amount as credits less debits on liability accounts joined by WalletId. Recompute held from active holds only. A maintenance operator may apply the reviewed differences in an isolated copy using a separate privileged transaction, inspect all checks again and document approval before cutover. The application role has no permission to update posted amounts directly. Never edit journal lines or send a corrective provider event as a repair.
