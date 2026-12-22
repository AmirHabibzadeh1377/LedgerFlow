export const operations=[
 {
  "controller": "Auth",
  "verb": "POST",
  "path": "auth/register",
  "name": "Register",
  "scope": "public",
  "fields": [
   "email",
   "password"
  ],
  "status": 201,
  "dto": "User"
 },
 {
  "controller": "Auth",
  "verb": "POST",
  "path": "auth/login",
  "name": "Login",
  "scope": "public",
  "fields": [
   "email",
   "password"
  ],
  "status": 200,
  "dto": "LoginResult"
 },
 {
  "controller": "Auth",
  "verb": "POST",
  "path": "auth/mfa/verify",
  "name": "VerifyLogin",
  "scope": "public",
  "fields": [
   "challengeId",
   "code"
  ],
  "status": 200,
  "dto": "Token"
 },
 {
  "controller": "Auth",
  "verb": "POST",
  "path": "auth/refresh",
  "name": "Refresh",
  "scope": "cookie",
  "fields": [],
  "status": 200,
  "dto": "Token"
 },
 {
  "controller": "Auth",
  "verb": "POST",
  "path": "auth/logout",
  "name": "Logout",
  "scope": "cookie",
  "fields": [],
  "status": 204,
  "dto": "-"
 },
 {
  "controller": "Auth",
  "verb": "GET",
  "path": "auth/sessions",
  "name": "ListSessions",
  "scope": "self",
  "fields": [],
  "status": 200,
  "dto": "Session[]"
 },
 {
  "controller": "Auth",
  "verb": "DELETE",
  "path": "auth/sessions/{id}",
  "name": "RevokeSession",
  "scope": "self",
  "fields": [],
  "status": 204,
  "dto": "-"
 },
 {
  "controller": "Auth",
  "verb": "POST",
  "path": "auth/mfa/setup",
  "name": "SetupMfa",
  "scope": "self",
  "fields": [
   "password"
  ],
  "status": 200,
  "dto": "Setup"
 },
 {
  "controller": "Auth",
  "verb": "POST",
  "path": "auth/mfa/enable",
  "name": "EnableMfa",
  "scope": "self",
  "fields": [
   "code"
  ],
  "status": 204,
  "dto": "-"
 },
 {
  "controller": "Users",
  "verb": "GET",
  "path": "users",
  "name": "ListUsers",
  "scope": "admin",
  "fields": [],
  "status": 200,
  "dto": "User[]"
 },
 {
  "controller": "Users",
  "verb": "GET",
  "path": "users/me",
  "name": "GetMe",
  "scope": "self",
  "fields": [],
  "status": 200,
  "dto": "User"
 },
 {
  "controller": "Users",
  "verb": "GET",
  "path": "users/{id}",
  "name": "GetUser",
  "scope": "admin",
  "fields": [],
  "status": 200,
  "dto": "User"
 },
 {
  "controller": "Users",
  "verb": "PUT",
  "path": "users/{id}/status",
  "name": "SetUserStatus",
  "scope": "admin",
  "fields": [
   "status",
   "reason"
  ],
  "status": 200,
  "dto": "User"
 },
 {
  "controller": "Users",
  "verb": "PUT",
  "path": "users/{id}/roles",
  "name": "SetUserRoles",
  "scope": "admin",
  "fields": [
   "roleIds",
   "reason"
  ],
  "status": 200,
  "dto": "User"
 },
 {
  "controller": "Roles",
  "verb": "GET",
  "path": "roles",
  "name": "ListRoles",
  "scope": "admin",
  "fields": [],
  "status": 200,
  "dto": "Role[]"
 },
 {
  "controller": "Roles",
  "verb": "POST",
  "path": "roles",
  "name": "CreateRole",
  "scope": "admin",
  "fields": [
   "name"
  ],
  "status": 201,
  "dto": "Role"
 },
 {
  "controller": "Roles",
  "verb": "GET",
  "path": "roles/{id}",
  "name": "GetRole",
  "scope": "admin",
  "fields": [],
  "status": 200,
  "dto": "Role"
 },
 {
  "controller": "Roles",
  "verb": "PUT",
  "path": "roles/{id}/permissions",
  "name": "SetRolePermissions",
  "scope": "admin",
  "fields": [
   "permissionIds",
   "reason"
  ],
  "status": 200,
  "dto": "Role"
 },
 {
  "controller": "Roles",
  "verb": "DELETE",
  "path": "roles/{id}",
  "name": "DeleteRole",
  "scope": "admin",
  "fields": [],
  "status": 204,
  "dto": "-"
 },
 {
  "controller": "Permissions",
  "verb": "GET",
  "path": "permissions",
  "name": "ListPermissions",
  "scope": "admin",
  "fields": [],
  "status": 200,
  "dto": "Permission[]"
 },
 {
  "controller": "Permissions",
  "verb": "GET",
  "path": "permissions/me",
  "name": "MyPermissions",
  "scope": "self",
  "fields": [],
  "status": 200,
  "dto": "Permission[]"
 },
 {
  "controller": "Permissions",
  "verb": "GET",
  "path": "permissions/{id}",
  "name": "GetPermission",
  "scope": "admin",
  "fields": [],
  "status": 200,
  "dto": "Permission"
 },
 {
  "controller": "Wallets",
  "verb": "GET",
  "path": "wallets",
  "name": "ListWallets",
  "scope": "owner",
  "fields": [],
  "status": 200,
  "dto": "Wallet[]"
 },
 {
  "controller": "Wallets",
  "verb": "POST",
  "path": "wallets",
  "name": "CreateWallet",
  "scope": "self",
  "fields": [
   "currency"
  ],
  "status": 201,
  "dto": "Wallet"
 },
 {
  "controller": "Wallets",
  "verb": "GET",
  "path": "wallets/{id}",
  "name": "GetWallet",
  "scope": "owner",
  "fields": [],
  "status": 200,
  "dto": "Wallet"
 },
 {
  "controller": "Wallets",
  "verb": "POST",
  "path": "wallets/{id}/freeze",
  "name": "FreezeWallet",
  "scope": "risk",
  "fields": [
   "reason"
  ],
  "status": 200,
  "dto": "Wallet"
 },
 {
  "controller": "Wallets",
  "verb": "POST",
  "path": "wallets/{id}/unfreeze",
  "name": "UnfreezeWallet",
  "scope": "risk",
  "fields": [
   "reason"
  ],
  "status": 200,
  "dto": "Wallet"
 },
 {
  "controller": "Wallets",
  "verb": "POST",
  "path": "wallets/{id}/close",
  "name": "CloseWallet",
  "scope": "owner",
  "fields": [
   "reason"
  ],
  "status": 200,
  "dto": "Wallet"
 },
 {
  "controller": "Wallets",
  "verb": "GET",
  "path": "wallets/{id}/limits",
  "name": "GetLimits",
  "scope": "owner",
  "fields": [],
  "status": 200,
  "dto": "Limits"
 },
 {
  "controller": "Wallets",
  "verb": "PUT",
  "path": "wallets/{id}/limits",
  "name": "SetLimits",
  "scope": "risk",
  "fields": [
   "dailyMinor",
   "perTransferMinor",
   "reason"
  ],
  "status": 200,
  "dto": "Limits"
 },
 {
  "controller": "Wallets",
  "verb": "GET",
  "path": "wallets/currencies",
  "name": "ListCurrencies",
  "scope": "self",
  "fields": [],
  "status": 200,
  "dto": "Currency[]"
 },
 {
  "controller": "Balances",
  "verb": "GET",
  "path": "wallets/{id}/balance",
  "name": "GetBalance",
  "scope": "owner",
  "fields": [],
  "status": 200,
  "dto": "Balance"
 },
 {
  "controller": "Balances",
  "verb": "GET",
  "path": "wallets/{id}/holds",
  "name": "ListHolds",
  "scope": "owner",
  "fields": [],
  "status": 200,
  "dto": "Hold[]"
 },
 {
  "controller": "Balances",
  "verb": "POST",
  "path": "wallets/{id}/holds",
  "name": "PlaceHold",
  "scope": "risk",
  "fields": [
   "amountMinor",
   "currency",
   "reason",
   "expiresAt"
  ],
  "status": 201,
  "dto": "Hold"
 },
 {
  "controller": "Balances",
  "verb": "POST",
  "path": "wallets/{id}/holds/{holdId}/release",
  "name": "ReleaseHold",
  "scope": "risk",
  "fields": [
   "reason"
  ],
  "status": 200,
  "dto": "Hold"
 },
 {
  "controller": "Deposits",
  "verb": "POST",
  "path": "deposits",
  "name": "CreateDeposit",
  "scope": "owner",
  "fields": [
   "walletId",
   "amountMinor",
   "currency",
   "reference"
  ],
  "status": 202,
  "dto": "Transaction"
 },
 {
  "controller": "Deposits",
  "verb": "GET",
  "path": "deposits",
  "name": "ListDeposits",
  "scope": "owner",
  "fields": [],
  "status": 200,
  "dto": "Transaction[]"
 },
 {
  "controller": "Deposits",
  "verb": "GET",
  "path": "deposits/{id}",
  "name": "GetDeposit",
  "scope": "owner",
  "fields": [],
  "status": 200,
  "dto": "Transaction"
 },
 {
  "controller": "Deposits",
  "verb": "POST",
  "path": "deposits/{id}/simulate",
  "name": "SimulateDeposit",
  "scope": "simulator",
  "fields": [
   "outcome",
   "providerRef"
  ],
  "status": 202,
  "dto": "Receipt"
 },
 {
  "controller": "Withdrawals",
  "verb": "POST",
  "path": "withdrawals",
  "name": "CreateWithdrawal",
  "scope": "owner",
  "fields": [
   "walletId",
   "amountMinor",
   "currency",
   "reference",
   "beneficiaryId"
  ],
  "status": 202,
  "dto": "Transaction"
 },
 {
  "controller": "Withdrawals",
  "verb": "GET",
  "path": "withdrawals",
  "name": "ListWithdrawals",
  "scope": "owner",
  "fields": [],
  "status": 200,
  "dto": "Transaction[]"
 },
 {
  "controller": "Withdrawals",
  "verb": "GET",
  "path": "withdrawals/{id}",
  "name": "GetWithdrawal",
  "scope": "owner",
  "fields": [],
  "status": 200,
  "dto": "Transaction"
 },
 {
  "controller": "Withdrawals",
  "verb": "POST",
  "path": "withdrawals/{id}/cancel",
  "name": "CancelWithdrawal",
  "scope": "owner",
  "fields": [
   "reason"
  ],
  "status": 200,
  "dto": "Transaction"
 },
 {
  "controller": "Withdrawals",
  "verb": "POST",
  "path": "withdrawals/{id}/simulate",
  "name": "SimulateWithdrawal",
  "scope": "simulator",
  "fields": [
   "outcome",
   "providerRef"
  ],
  "status": 202,
  "dto": "Receipt"
 },
 {
  "controller": "Transfers",
  "verb": "POST",
  "path": "transfers",
  "name": "CreateTransfer",
  "scope": "owner",
  "fields": [
   "sourceWalletId",
   "destinationWalletId",
   "amountMinor",
   "currency",
   "reference"
  ],
  "status": 201,
  "dto": "Transaction"
 },
 {
  "controller": "Transfers",
  "verb": "GET",
  "path": "transfers",
  "name": "ListTransfers",
  "scope": "participant",
  "fields": [],
  "status": 200,
  "dto": "Transaction[]"
 },
 {
  "controller": "Transfers",
  "verb": "GET",
  "path": "transfers/{id}",
  "name": "GetTransfer",
  "scope": "participant",
  "fields": [],
  "status": 200,
  "dto": "Transaction"
 },
 {
  "controller": "Transfers",
  "verb": "POST",
  "path": "transfers/quote",
  "name": "QuoteTransfer",
  "scope": "owner",
  "fields": [
   "sourceWalletId",
   "destinationWalletId",
   "amountMinor",
   "currency"
  ],
  "status": 200,
  "dto": "Quote"
 },
 {
  "controller": "Transactions",
  "verb": "GET",
  "path": "transactions",
  "name": "ListTransactions",
  "scope": "participant",
  "fields": [],
  "status": 200,
  "dto": "Transaction[]"
 },
 {
  "controller": "Transactions",
  "verb": "GET",
  "path": "transactions/{id}",
  "name": "GetTransaction",
  "scope": "participant",
  "fields": [],
  "status": 200,
  "dto": "Transaction"
 },
 {
  "controller": "Transactions",
  "verb": "GET",
  "path": "transactions/{id}/timeline",
  "name": "GetTimeline",
  "scope": "participant",
  "fields": [],
  "status": 200,
  "dto": "Event[]"
 },
 {
  "controller": "Transactions",
  "verb": "POST",
  "path": "transactions/{id}/refunds",
  "name": "RefundTransfer",
  "scope": "recipient",
  "fields": [
   "amountMinor",
   "currency",
   "reference",
   "reason"
  ],
  "status": 201,
  "dto": "Transaction"
 },
 {
  "controller": "Transactions",
  "verb": "GET",
  "path": "transactions/{id}/refunds",
  "name": "ListRefunds",
  "scope": "participant",
  "fields": [],
  "status": 200,
  "dto": "Transaction[]"
 },
 {
  "controller": "Transactions",
  "verb": "POST",
  "path": "transactions/{id}/reversals",
  "name": "ReverseTransfer",
  "scope": "finance",
  "fields": [
   "reason",
   "reference"
  ],
  "status": 201,
  "dto": "Transaction"
 },
 {
  "controller": "Ledger",
  "verb": "GET",
  "path": "ledger/accounts",
  "name": "ListAccounts",
  "scope": "auditor",
  "fields": [],
  "status": 200,
  "dto": "Account[]"
 },
 {
  "controller": "Ledger",
  "verb": "GET",
  "path": "ledger/accounts/{id}",
  "name": "GetAccount",
  "scope": "auditor",
  "fields": [],
  "status": 200,
  "dto": "Account"
 },
 {
  "controller": "Ledger",
  "verb": "GET",
  "path": "ledger/accounts/{id}/lines",
  "name": "ListAccountLines",
  "scope": "auditor",
  "fields": [],
  "status": 200,
  "dto": "Line[]"
 },
 {
  "controller": "Ledger",
  "verb": "GET",
  "path": "ledger/entries",
  "name": "ListEntries",
  "scope": "auditor",
  "fields": [],
  "status": 200,
  "dto": "Entry[]"
 },
 {
  "controller": "Ledger",
  "verb": "GET",
  "path": "ledger/entries/{id}",
  "name": "GetEntry",
  "scope": "auditor",
  "fields": [],
  "status": 200,
  "dto": "Entry"
 },
 {
  "controller": "Ledger",
  "verb": "GET",
  "path": "ledger/trial-balance",
  "name": "TrialBalance",
  "scope": "auditor",
  "fields": [
   "currency",
   "asOf"
  ],
  "status": 200,
  "dto": "Trial"
 },
 {
  "controller": "Settlements",
  "verb": "POST",
  "path": "settlements",
  "name": "CreateSettlement",
  "scope": "finance",
  "fields": [
   "currency",
   "cutoff"
  ],
  "status": 201,
  "dto": "Batch"
 },
 {
  "controller": "Settlements",
  "verb": "GET",
  "path": "settlements",
  "name": "ListSettlements",
  "scope": "finance",
  "fields": [],
  "status": 200,
  "dto": "Batch[]"
 },
 {
  "controller": "Settlements",
  "verb": "GET",
  "path": "settlements/{id}",
  "name": "GetSettlement",
  "scope": "finance",
  "fields": [],
  "status": 200,
  "dto": "Batch"
 },
 {
  "controller": "Settlements",
  "verb": "GET",
  "path": "settlements/{id}/items",
  "name": "ListSettlementItems",
  "scope": "finance",
  "fields": [],
  "status": 200,
  "dto": "Item[]"
 },
 {
  "controller": "Settlements",
  "verb": "POST",
  "path": "settlements/{id}/approve",
  "name": "ApproveSettlement",
  "scope": "finance",
  "fields": [
   "reason"
  ],
  "status": 200,
  "dto": "Batch"
 },
 {
  "controller": "Settlements",
  "verb": "POST",
  "path": "settlements/{id}/execute",
  "name": "ExecuteSettlement",
  "scope": "finance",
  "fields": [],
  "status": 202,
  "dto": "Batch"
 },
 {
  "controller": "Settlements",
  "verb": "POST",
  "path": "settlements/{id}/retry",
  "name": "RetrySettlement",
  "scope": "finance",
  "fields": [
   "reason"
  ],
  "status": 202,
  "dto": "Batch"
 },
 {
  "controller": "Reconciliation",
  "verb": "POST",
  "path": "reconciliation/imports",
  "name": "ImportStatement",
  "scope": "finance",
  "fields": [
   "statementId",
   "currency",
   "from",
   "to",
   "rows"
  ],
  "status": 201,
  "dto": "Run"
 },
 {
  "controller": "Reconciliation",
  "verb": "GET",
  "path": "reconciliation/runs",
  "name": "ListRuns",
  "scope": "finance",
  "fields": [],
  "status": 200,
  "dto": "Run[]"
 },
 {
  "controller": "Reconciliation",
  "verb": "GET",
  "path": "reconciliation/runs/{id}",
  "name": "GetRun",
  "scope": "finance",
  "fields": [],
  "status": 200,
  "dto": "Run"
 },
 {
  "controller": "Reconciliation",
  "verb": "POST",
  "path": "reconciliation/runs/{id}/match",
  "name": "MatchStatement",
  "scope": "finance",
  "fields": [],
  "status": 202,
  "dto": "Run"
 },
 {
  "controller": "Reconciliation",
  "verb": "GET",
  "path": "reconciliation/runs/{id}/discrepancies",
  "name": "ListDiscrepancies",
  "scope": "finance",
  "fields": [],
  "status": 200,
  "dto": "Difference[]"
 },
 {
  "controller": "Reconciliation",
  "verb": "POST",
  "path": "reconciliation/discrepancies/{id}/resolve",
  "name": "ResolveDifference",
  "scope": "finance",
  "fields": [
   "reason",
   "evidence"
  ],
  "status": 200,
  "dto": "Difference"
 },
 {
  "controller": "Reports",
  "verb": "GET",
  "path": "reports/summary",
  "name": "Summary",
  "scope": "analyst",
  "fields": [
   "currency",
   "from",
   "to"
  ],
  "status": 200,
  "dto": "Summary"
 },
 {
  "controller": "Reports",
  "verb": "GET",
  "path": "reports/transactions",
  "name": "TransactionReport",
  "scope": "analyst",
  "fields": [
   "currency",
   "from",
   "to"
  ],
  "status": 200,
  "dto": "Transaction[]"
 },
 {
  "controller": "Reports",
  "verb": "GET",
  "path": "reports/wallets",
  "name": "WalletReport",
  "scope": "analyst",
  "fields": [
   "currency",
   "asOf"
  ],
  "status": 200,
  "dto": "Balance[]"
 },
 {
  "controller": "Reports",
  "verb": "GET",
  "path": "reports/settlements",
  "name": "SettlementReport",
  "scope": "analyst",
  "fields": [
   "currency",
   "from",
   "to"
  ],
  "status": 200,
  "dto": "Batch[]"
 },
 {
  "controller": "Reports",
  "verb": "GET",
  "path": "reports/discrepancies",
  "name": "DifferenceReport",
  "scope": "analyst",
  "fields": [
   "currency",
   "from",
   "to"
  ],
  "status": 200,
  "dto": "Difference[]"
 },
 {
  "controller": "Reports",
  "verb": "GET",
  "path": "reports/transactions.csv",
  "name": "ExportTransactions",
  "scope": "analyst",
  "fields": [
   "currency",
   "from",
   "to"
  ],
  "status": 200,
  "dto": "CSV"
 },
 {
  "controller": "AuditLogs",
  "verb": "GET",
  "path": "audit-logs",
  "name": "ListAudit",
  "scope": "adminAudit",
  "fields": [
   "from",
   "to"
  ],
  "status": 200,
  "dto": "Audit[]"
 },
 {
  "controller": "AuditLogs",
  "verb": "GET",
  "path": "audit-logs/{id}",
  "name": "GetAudit",
  "scope": "adminAudit",
  "fields": [],
  "status": 200,
  "dto": "Audit"
 },
 {
  "controller": "AuditLogs",
  "verb": "GET",
  "path": "audit-logs/trace/{traceId}",
  "name": "TraceAudit",
  "scope": "adminAudit",
  "fields": [],
  "status": 200,
  "dto": "Audit[]"
 }
];
