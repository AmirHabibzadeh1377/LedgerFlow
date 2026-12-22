# Acceptance evidence

Tests live under tests/LedgerFlow.IntegrationTests unless otherwise identified. Evidence covers SQL Server 2022, the Compose services, the local HTTP harness and Playwright. The case numbers are acceptance scenarios, not a count of individual xUnit methods. See [the HTTP matrix](coverage.md) for all 82 operations.

**50 of 50 scenario groups passed on the local sandbox.** See [the evidence summary](verification.md).

|Case|Result|Fixture|Evidence and limitations|
|---|---|---|---|
|T01|Pass|MoneyTests/Amounts, Validation.T01Json | JSON and text boundaries|
|T02|Pass|Wallets.T02UniqueWallet | Parallel creation|
|T03|Pass|Wallets.T03OwnerAndReplay, customer.spec.ts | Ownership|
|T04|Pass|Flow.T04CustomerCannotListUsers, AcceptanceEdges.T04ExpiredAccessTokenWithLiveSession | Missing grant, expired JWT, refresh and live session|
|T05|Pass|AccessTests.T05T09RoleAndVersion | Session invalidated|
|T06|Pass|Flow.T06ReuseRevokesFamily | Reuse after rotation|
|T07|Pass|AccessTests.T07Mfa | Replay and expiry|
|T08|Pass|Flow.T08AdminCannotDisableSelf, AcceptanceEdges.T08DelegatedAdminCannotRemoveLastSystemAdmin | Self protection plus delegated role and last admin|
|T09|Pass|AccessTests.T05T09RoleAndVersion | Stale tag|
|T10|Pass|Validation.T10InvalidDestination | Same, different currency and frozen|
|T11|Pass|MoneyTests.T11, Spendable.T11T30SpendOnlyAvailable | Unit boundary and full debit|
|T12|Pass|Transfers.T12T13ConcurrentTransfers | Independent keys|
|T13|Pass|Transfers.T12T13ConcurrentTransfers | 50 contenders on one key|
|T14|Pass|Corrections.T14T15ReversalAndReads | Altered amount|
|T15|Pass|Corrections.T14T15ReversalAndReads | tools/broker-recovery.py rejected the same business reference after container recreation|
|T16|Pass|Corrections.T16RollbackAfterJournalInsert | INSTEAD OF trigger fails immediately after first journal line|
|T17|Pass|Wallets.T03OwnerAndReplay, customer.spec.ts | Lost response, same receipt|
|T18|Pass|Races.T18OppositeDirections | Opposite transfers|
|T19|Pass|Races.T19T20DailyLimit | Last daily capacity|
|T20|Pass|Races.T19T20DailyLimit, AcceptanceEdges.T20UnknownWithdrawalChargedToRequestDay | Midnight rollover with held unknown withdrawal|
|T21|Pass|Races.T21ExpiryRace | Concurrent release and expiration|
|T22|Pass|Races.T22DispatchVersusCancel | Dispatch race|
|T23|Pass|Withdrawals.T22T23T24Reserve | Late success|
|T24|Pass|Withdrawals.T22T23T24Reserve | Failure releases reservation|
|T25|Pass|Races.T25T26Conflicts | Duplicate and contradictory callbacks|
|T26|Pass|Races.T25T26Conflicts | Incorrect provider reference|
|T27|Pass|Withdrawals.T27ConcurrentRefunds | Two partial refunds|
|T28|Pass|Races.T28T29CorrectionWindow | Reversal race|
|T29|Pass|Races.T28T29CorrectionWindow, AcceptanceEdges.T29NoChildRefundOrUnfundedCorrection | Expiry, child rejection and insufficient balance|
|T30|Pass|Races.T30PendingBlocksClose, Spendable.T11T30SpendOnlyAvailable | Pending deposit and manual hold|
|T31|Pass|Permissions.T31RuntimePermissions, Writer.T31CurrencyMismatchCannotPost | Impersonated role, direct DML denied, cross-currency procedure rollback|
|T32|Pass|Reporting.T32T34SignedSettlement | Concurrent allocation|
|T33|Pass|Demo.ReferenceDemo, Reporting.T32T34SignedSettlement | Creator and approval gates|
|T34|Pass|Reporting.T32T34SignedSettlement | Negative and zero batches|
|T35|Pass|Demo.ReferenceDemo | SQL trigger failure, five retry delays, original allocations, single posting|
|T36|Pass|Reporting.T36T37Kinds | Duplicate rows retained|
|T37|Pass|Reporting.T36T37Kinds, Demo.ReferenceDemo | All match categories, resolution and balance verification|
|T38|Pass|Races.T38T39NotificationsOnce, Validation.T40LeaseExpiresWithoutConfirm | Transport.T38T39PublisherAndConsumerRecovery confirmed the publish twice with an expired lease. One receipt per recipient|
|T39|Pass|Transfers.Pump | Transport.T38T39PublisherAndConsumerRecovery closed the channel before ACK and verified broker redelivery and one inbox row|
|T40|Pass|Validation.T40LeaseExpiresWithoutConfirm, tools/broker-recovery.py | Real broker interruption, offline acceptance and exactly one dispatch|
|T41|Pass|Races.T38T39NotificationsOnce | tools/broker-recovery.py verified ledger.dead growth and healthy follow-up dispatch|
|T42|Pass|tools/broker-recovery.py | Stopped Redis container and verified currency fallback, payment request and balance|
|T43|Pass|Reporting.T43T44Boundaries, Demo.ReferenceDemo | Half-open range and net flow|
|T44|Pass|Reporting.T43T44Boundaries | Cross-actor cursor and CSV formula|
|T45|Pass|web/admin/e2e/customer.spec.ts | Double click, interrupted response, reload and receipt|
|T46|Pass|Validation.T46NoSecretInAudit | Audit and generic errors, API/worker/web log scan before and after restart|
|T47|Pass|EnvironmentTests.T47HiddenSimulation | Routing and schema exclusion|
|T48|Pass|Sql.CanStartTwice, tools/recovery.ps1 | Repeated migration, tools/broker-recovery.py recreated services with persistent volumes, separate SQL Server 2022 restore verified|
|T49|Pass|ArchitectureTests.Isolation and Routes | Assembly references and controller constructor, field, method and local variable dependencies|
|T50|Pass|Load.T50SharedDestinations | Five-minute Kestrel HTTP workload with SQL Server 2022. Broker delivery covered separately|
