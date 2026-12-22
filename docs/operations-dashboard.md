# LedgerFlow operations dashboard

Sign in on the local TLS endpoint with a synthetic account. The issuer is LedgerFlow. Staff enrollment and sign-in each require a code from the authenticator. Never put the enrollment URI, passwords, signing keys or generated tokens into screenshots, tickets or build artifacts.

## Access model

The application reads MyPermissions after sign-in. Every query is separately authorized by the dispatcher. There is no cross-role administrator token. Custom roles see only their permitted reports.

|Role|Workspace|Review path|
|---|---|---|
|Admin|Recently registered users, MFA and account state, roles|Search the current page by email. Open details for a row and review the current status before changing it. The system prevents self-administration and changes to system roles.|
|Analyst|Currency-specific balances, daily flows, transaction status, reconciliation and settlement summaries|Choose IRR or USD. Review posted movements and download the same time interval as CSV. Narrow the period if the export exceeds 10,000 rows.|
|Auditor|Trial balance and recent audit events|Review unexpected access failures and look up the event trace. Escalate any nonzero trial balance difference.|
|Finance|Draft, approved and failed settlements, scoped discrepancies|Open the batch and check items before approval or retry. Maker and approver remain distinct.|
|Risk|Permitted wallet interventions|Use a verified wallet identifier and document the reason. Risk does not have global customer or ledger access.|
|Simulator|Unfinished synthetic deposits and withdrawals|Review the amount and provider reference. Register an outcome only when the scenario defines one. Return without submitting if there is no evidence.|
|Customer|Personal wallets and payment history|Review the saved request before retrying a payment with an uncertain result.|

## Measurement rules

* One, seven or thirty calendar days including today, starting at midnight in Tehran. The dashboard uses the current UTC+03:30 offset. The API accepts UTC instants with an exclusive upper bound. Posted movements use posting time. Other statuses use creation time.
* IRR figures are rials. USD figures are cents. Amounts remain decimal integer strings on the wire and BigInt in the client. The chart normalizes bar height against the largest visible movement. Focus a day for exact figures.
* Assets are net bank and gateway clearing debits. Wallet liabilities are net credits. Both accumulate from inception to the end of the period. Volume sums posted transaction amounts including internal movements. Net flow counts deposits less withdrawals. A settlement journal moves assets between accounts and does not increase transaction volume.
* Velocity counts the fifth and every subsequent outgoing withdrawal or transfer by the same actor and currency within a rolling five-minute window. The query reads five minutes before the reporting boundary. It counts attempts independently of final outcome. Investigate high counts alongside transfers, withdrawals and discrepancy reports. This is an aggregate signal. It neither identifies a person to analysts nor blocks funds.
* Preview panels display up to six matches from the first twenty rows. Admin and audit preview counts use those twenty rows only. Follow the report link for paged review. Refresh to request current amounts. Each report has its own request and concurrent updates can appear between requests.
* Operational checks refresh every minute. API liveness checks the process. SQL readiness checks connectivity and migrations. Worker readiness depends on both SQL and RabbitMQ. Redis readiness uses PING. A failed probe indicates an investigation is needed and does not alone identify the cause. Redis is optional for transaction correctness.

## Validation

The simulator review browser test expects an outstanding simulated deposit. The broker recovery scenario prepares one by interrupting dispatch before a provider result is supplied. The review test leaves this fixture unchanged. Allow one rate-limit window between consecutive full browser runs.

Run tools/accept-stack.ps1 only on an isolated synthetic stack. It restarts containers and creates test identities and databases. For targeted browser testing set BASE_URL to https://localhost:8443 and LEDGER_STAFF_TEST to 1, then run npm test -- --workers=1 from web/admin. The staff cases provision disposable synthetic identities using the local Compose enrollment CLI. Credentials exist only in test process memory. Account records remain in the sandbox. On Windows set EDGE to 1 to use installed Edge.

The sandbox relies on local TLS and local key storage. Real bank connectivity and external notifications are outside its scope. Independent financial review, risk threshold calibration, production secret management, disaster recovery objectives and operational ownership require review before any real deployment.
## Unified sandbox role

The sixth EF migration creates a protected SuperAdmin role without modifying existing memberships. Enrollment uses the local enrollment command, a synthetic email and mandatory TOTP. Use the same enrollment procedure as other staff with SuperAdmin as the role. No password or MFA seed is checked into the project. This role requires simulation mode at sign-in and during every authorized operation. The user management endpoints cannot grant or modify its membership.

The unified home page combines the financial dashboard, personal synthetic wallets, system health and 15 navigation links. Global read access includes payment history, transaction details and identified wallet reports. ListWallets remains personal. Risk actions are available from the wallet report. Payment initiation still checks the owner's wallet. A batch creator must obtain approval from another finance-capable account. The settings page saves report currency and period per user in the current browser. It cannot disable MFA or alter deployment secrets.
