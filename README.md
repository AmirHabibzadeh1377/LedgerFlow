# LedgerFlow

LedgerFlow models wallet payments, double-entry accounting, independent settlement approval and statement reconciliation in a Persian RTL administration panel. The stack uses ASP.NET Core 10, Angular, SQL Server 2022, RabbitMQ and Redis.

[Persian walkthrough](docs/LedgerFlow-Guide-fa.html) · [Dashboard guide](docs/operations-dashboard.md) · [Verification record](docs/verification.md)

برای مطالعهٔ راهنمای فارسی تعاملی، پس از دریافت پروژه فایل `docs/LedgerFlow-Guide-fa.html` را در مرورگر باز کنید.

LedgerFlow is a single-organization accounting sandbox. Use synthetic identities and simulated balances exclusively. There are no card fields, live payment credentials, bank calls or external notification destinations. The Bank account is a local control account. Never expose this demonstration stack to the public internet.

## Follow a payment through settlement

Start with the [five-minute demo](docs/demo.md) or read its [C# integration test](tests/LedgerFlow.IntegrationTests/Demo.cs). A customer deposits 10 million IRR, transfers 3 million and receives a 1 million refund. A 1.5 million withdrawal leaves 8.5 million across both wallets. A second finance user must approve the settlement.

* **Accounting** — Five journals produce ten lines. Debits and credits each total 24 million IRR and the clearing balance returns to zero. See the [SQL reconciliation checks](tools/reconcile.sql).
* **Reconciliation** — Changing one amount on the imported statement produces an amount mismatch. The test follows the discrepancy through resolution.
* **Retries** — A [five-minute HTTP and SQL run](docs/load-sql2022.json) with 20 virtual users recorded 1,982 posted transfers, 200 replays and 200 expected conflicts across 2,382 requests. The final destination balance was 1,982 units. The timing excludes broker delivery.

[Architecture and transaction boundaries](docs/architecture.md) · [Test scope and limitations](docs/verification.md)

## Operations and reporting

See the [role-specific dashboard guide](docs/operations-dashboard.md) for financial metrics, permission boundaries, audit signals and monitoring. After starting the local stack, run `./tools/reconcile.ps1` in PowerShell 7 to cross-check journals, wallet projections, holds, payment postings and settlement totals. The check runs in a read-only transaction against LedgerFlowSynthetic and returns a failure when an accounting check fails. It reports open operational cases separately. Review unknown outcomes before retrying any simulation.

## Start the demo

Use Docker Compose v2 with Linux containers, PowerShell 7 and enough memory for SQL Server 2022 and the Angular build. The Compose file accepts the SQL Server container EULA. From the repository root run

```powershell
./deploy/bootstrap.ps1
```

For an existing running stack, use the HTTPS panel directly. Register a customer from the sign-in page. To enroll named employees on the running stack, use `docker compose -f deploy/compose.yaml exec api dotnet LedgerFlow.Api.dll demo`. Use a terminal you control for the TOTP setup.

The script generates local passwords in ignored `deploy/.env` once, builds the services, runs migrations and starts interactive demo enrollment. Keep that file and the volumes together. Use a distinct synthetic password of at least 12 characters for each account. Import each staff TOTP URI privately into a local authenticator and verify the current code. Do not copy secrets into tickets or recordings. The CLI skips accounts that already exist. Demo addresses use the reserved example.invalid domain.

|Account prefix|Purpose|
|---|---|
|customer1, customer2|Create wallets and make simulated payments|
|finance3, finance4|Create and independently approve settlements|
|admin5, risk6|Manage access and wallet controls|
|auditor7, analyst8|Read journals, audit trails and reports|
|simulator9|Apply local provider outcomes|

Open [the RTL panel](https://localhost:8443) using the local development certificate. The web container generates a self-signed certificate for localhost. Verify that the host is your local demo. The [OpenAPI document](https://localhost:8443/openapi/v1.json) reflects the active simulator flag. Use separate browser profiles for each concurrent account because refresh cookies are same-origin. Reopen with `docker compose -f deploy/compose.yaml up -d`. Stop with `docker compose -f deploy/compose.yaml stop`. No volume deletion is required.

## Work locally

The Persian panel and HTML guide share IRANYekanX FaNum. Run `./tools/install-font.ps1 -Archive "path/to/IRANYekanX(Pro).zip"` with a licensed local package before building the web app. The six proprietary WOFF2 files are excluded from Git. Without them the interface falls back to system fonts. Check the project license before distributing images or documents with embedded fonts.

SDK 10.0.103, Node 24, npm, Python 3 and a dedicated SQL Server database are needed. Windows uses LocalDB by default. Override `Sql` and `TestSql` independently for SQL Server. Never point either at a real system. The tests create financial records and inject a temporary trigger in their database.

```powershell
python docs/ledgerflow/verify.py
python tools/openapi.py
dotnet restore --locked-mode
dotnet build --no-restore
$env:LedgerHttp='1'
dotnet test --no-build
cd web/admin
npm ci
npm run lint
npm run build
cd ../..
./tools/check-ui.ps1
```

The last script runs Kestrel on localhost with a separate LocalDB database and Playwright against installed Edge. The integration suite can run with LedgerHttp unset to exercise handlers directly. The contention tests use dedicated connections even in HTTP mode. The normal suite excludes the five-minute workload. Run it explicitly against an isolated TestSql database.

```powershell
$env:LoadReport="$pwd/docs/load.json"
dotnet test tests/LedgerFlow.IntegrationTests --filter Category=Load -p:RunSettingsFilePath=
```

For standalone development run `dotnet run --project src/LedgerFlow.Api -- migrate` with a dedicated database owner connection. Configure a random SigningKey of at least 32 characters before running the API, use a persistent KeyRing directory and set Origin to the exact HTTPS web origin. Set Broker to the local RabbitMQ URI in the worker process. Set Redis to a local Redis endpoint for the five-minute currency cache. Simulator requires Development or Test and an explicit Simulator=true. For a single local staff enrollment run `dotnet run --project src/LedgerFlow.Api -- enroll Finance finance@example.invalid` in Development. The API and worker both serve /health/live and /health/ready on their respective ports.

## Project guide

- [Reference contract](docs/ledgerflow/API.txt), [HTTP requests](docs/ledgerflow.http), [OpenAPI](src/LedgerFlow.Contracts/sandbox.json) and [coverage](docs/coverage.md).
- [Architecture and decisions](docs/architecture.md), [operations](docs/runbook.md), [five-minute demo](docs/demo.md).
- [Progress and limits](docs/progress.md), [additional acceptance cases](docs/acceptance.md), [measured SQL workload](docs/load.json).

## Docker acceptance

The regular stack binds only HTTPS to loopback. The acceptance overlay additionally exposes SQL, RabbitMQ and its management API on loopback. On an isolated synthetic workspace use `pwsh -File tools/accept-stack.ps1`. The test deliberately stops and restarts the stack. Do not run during interactive use. The tool expects the web dependencies and Edge to be installed. The standalone `tools/stack-demo.py` runs the five-journal flow against the sandbox using ephemeral credentials. It expects no pre-existing unsettled payments or concurrent activity. The script generates no credentials for human login.

For a local build using the restored SDK, first build the Angular bundle and restore the locked .NET packages. Then run `tools/local-images.ps1` and `docker compose -f deploy/compose.yaml up -d --no-build` after provisioning deploy/.env. This path reuses compiled host artifacts with Linux runtime images. The normal Dockerfiles also support multi-stage builds.

The GitHub workflow builds and verifies the demo and packages container images as a short-lived artifact. It does not publish to any external registry or deploy to a production environment.
