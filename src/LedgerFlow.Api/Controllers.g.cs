using Microsoft.AspNetCore.Mvc;
namespace LedgerFlow.Api;
[ApiController,Route("api/v1")] public sealed class AuthController(EndpointService service): Gateway(service){
 [HttpPost("auth/register", Name="Register")] public Task<IActionResult> Register()=>Dispatch("Register");
 [HttpPost("auth/login", Name="Login")] public Task<IActionResult> Login()=>Dispatch("Login");
 [HttpPost("auth/mfa/verify", Name="VerifyLogin")] public Task<IActionResult> VerifyLogin()=>Dispatch("VerifyLogin");
 [HttpPost("auth/refresh", Name="Refresh")] public Task<IActionResult> Refresh()=>Dispatch("Refresh");
 [HttpPost("auth/logout", Name="Logout")] public Task<IActionResult> Logout()=>Dispatch("Logout");
 [HttpGet("auth/sessions", Name="ListSessions")] public Task<IActionResult> ListSessions()=>Dispatch("ListSessions");
 [HttpDelete("auth/sessions/{id}", Name="RevokeSession")] public Task<IActionResult> RevokeSession()=>Dispatch("RevokeSession");
 [HttpPost("auth/mfa/setup", Name="SetupMfa")] public Task<IActionResult> SetupMfa()=>Dispatch("SetupMfa");
 [HttpPost("auth/mfa/enable", Name="EnableMfa")] public Task<IActionResult> EnableMfa()=>Dispatch("EnableMfa");
}
[ApiController,Route("api/v1")] public sealed class UsersController(EndpointService service): Gateway(service){
 [HttpGet("users", Name="ListUsers")] public Task<IActionResult> ListUsers()=>Dispatch("ListUsers");
 [HttpGet("users/me", Name="GetMe")] public Task<IActionResult> GetMe()=>Dispatch("GetMe");
 [HttpGet("users/{id}", Name="GetUser")] public Task<IActionResult> GetUser()=>Dispatch("GetUser");
 [HttpPut("users/{id}/status", Name="SetUserStatus")] public Task<IActionResult> SetUserStatus()=>Dispatch("SetUserStatus");
 [HttpPut("users/{id}/roles", Name="SetUserRoles")] public Task<IActionResult> SetUserRoles()=>Dispatch("SetUserRoles");
}
[ApiController,Route("api/v1")] public sealed class RolesController(EndpointService service): Gateway(service){
 [HttpGet("roles", Name="ListRoles")] public Task<IActionResult> ListRoles()=>Dispatch("ListRoles");
 [HttpPost("roles", Name="CreateRole")] public Task<IActionResult> CreateRole()=>Dispatch("CreateRole");
 [HttpGet("roles/{id}", Name="GetRole")] public Task<IActionResult> GetRole()=>Dispatch("GetRole");
 [HttpPut("roles/{id}/permissions", Name="SetRolePermissions")] public Task<IActionResult> SetRolePermissions()=>Dispatch("SetRolePermissions");
 [HttpDelete("roles/{id}", Name="DeleteRole")] public Task<IActionResult> DeleteRole()=>Dispatch("DeleteRole");
}
[ApiController,Route("api/v1")] public sealed class PermissionsController(EndpointService service): Gateway(service){
 [HttpGet("permissions", Name="ListPermissions")] public Task<IActionResult> ListPermissions()=>Dispatch("ListPermissions");
 [HttpGet("permissions/me", Name="MyPermissions")] public Task<IActionResult> MyPermissions()=>Dispatch("MyPermissions");
 [HttpGet("permissions/{id}", Name="GetPermission")] public Task<IActionResult> GetPermission()=>Dispatch("GetPermission");
}
[ApiController,Route("api/v1")] public sealed class WalletsController(EndpointService service): Gateway(service){
 [HttpGet("wallets", Name="ListWallets")] public Task<IActionResult> ListWallets()=>Dispatch("ListWallets");
 [HttpPost("wallets", Name="CreateWallet")] public Task<IActionResult> CreateWallet()=>Dispatch("CreateWallet");
 [HttpGet("wallets/{id}", Name="GetWallet")] public Task<IActionResult> GetWallet()=>Dispatch("GetWallet");
 [HttpPost("wallets/{id}/freeze", Name="FreezeWallet")] public Task<IActionResult> FreezeWallet()=>Dispatch("FreezeWallet");
 [HttpPost("wallets/{id}/unfreeze", Name="UnfreezeWallet")] public Task<IActionResult> UnfreezeWallet()=>Dispatch("UnfreezeWallet");
 [HttpPost("wallets/{id}/close", Name="CloseWallet")] public Task<IActionResult> CloseWallet()=>Dispatch("CloseWallet");
 [HttpGet("wallets/{id}/limits", Name="GetLimits")] public Task<IActionResult> GetLimits()=>Dispatch("GetLimits");
 [HttpPut("wallets/{id}/limits", Name="SetLimits")] public Task<IActionResult> SetLimits()=>Dispatch("SetLimits");
 [HttpGet("wallets/currencies", Name="ListCurrencies")] public Task<IActionResult> ListCurrencies()=>Dispatch("ListCurrencies");
}
[ApiController,Route("api/v1")] public sealed class BalancesController(EndpointService service): Gateway(service){
 [HttpGet("wallets/{id}/balance", Name="GetBalance")] public Task<IActionResult> GetBalance()=>Dispatch("GetBalance");
 [HttpGet("wallets/{id}/holds", Name="ListHolds")] public Task<IActionResult> ListHolds()=>Dispatch("ListHolds");
 [HttpPost("wallets/{id}/holds", Name="PlaceHold")] public Task<IActionResult> PlaceHold()=>Dispatch("PlaceHold");
 [HttpPost("wallets/{id}/holds/{holdId}/release", Name="ReleaseHold")] public Task<IActionResult> ReleaseHold()=>Dispatch("ReleaseHold");
}
[ApiController,Route("api/v1")] public sealed class DepositsController(EndpointService service): Gateway(service){
 [HttpPost("deposits", Name="CreateDeposit")] public Task<IActionResult> CreateDeposit()=>Dispatch("CreateDeposit");
 [HttpGet("deposits", Name="ListDeposits")] public Task<IActionResult> ListDeposits()=>Dispatch("ListDeposits");
 [HttpGet("deposits/{id}", Name="GetDeposit")] public Task<IActionResult> GetDeposit()=>Dispatch("GetDeposit");
 [HttpPost("deposits/{id}/simulate", Name="SimulateDeposit")] public Task<IActionResult> SimulateDeposit()=>Dispatch("SimulateDeposit");
}
[ApiController,Route("api/v1")] public sealed class WithdrawalsController(EndpointService service): Gateway(service){
 [HttpPost("withdrawals", Name="CreateWithdrawal")] public Task<IActionResult> CreateWithdrawal()=>Dispatch("CreateWithdrawal");
 [HttpGet("withdrawals", Name="ListWithdrawals")] public Task<IActionResult> ListWithdrawals()=>Dispatch("ListWithdrawals");
 [HttpGet("withdrawals/{id}", Name="GetWithdrawal")] public Task<IActionResult> GetWithdrawal()=>Dispatch("GetWithdrawal");
 [HttpPost("withdrawals/{id}/cancel", Name="CancelWithdrawal")] public Task<IActionResult> CancelWithdrawal()=>Dispatch("CancelWithdrawal");
 [HttpPost("withdrawals/{id}/simulate", Name="SimulateWithdrawal")] public Task<IActionResult> SimulateWithdrawal()=>Dispatch("SimulateWithdrawal");
}
[ApiController,Route("api/v1")] public sealed class TransfersController(EndpointService service): Gateway(service){
 [HttpPost("transfers", Name="CreateTransfer")] public Task<IActionResult> CreateTransfer()=>Dispatch("CreateTransfer");
 [HttpGet("transfers", Name="ListTransfers")] public Task<IActionResult> ListTransfers()=>Dispatch("ListTransfers");
 [HttpGet("transfers/{id}", Name="GetTransfer")] public Task<IActionResult> GetTransfer()=>Dispatch("GetTransfer");
 [HttpPost("transfers/quote", Name="QuoteTransfer")] public Task<IActionResult> QuoteTransfer()=>Dispatch("QuoteTransfer");
}
[ApiController,Route("api/v1")] public sealed class TransactionsController(EndpointService service): Gateway(service){
 [HttpGet("transactions", Name="ListTransactions")] public Task<IActionResult> ListTransactions()=>Dispatch("ListTransactions");
 [HttpGet("transactions/{id}", Name="GetTransaction")] public Task<IActionResult> GetTransaction()=>Dispatch("GetTransaction");
 [HttpGet("transactions/{id}/timeline", Name="GetTimeline")] public Task<IActionResult> GetTimeline()=>Dispatch("GetTimeline");
 [HttpPost("transactions/{id}/refunds", Name="RefundTransfer")] public Task<IActionResult> RefundTransfer()=>Dispatch("RefundTransfer");
 [HttpGet("transactions/{id}/refunds", Name="ListRefunds")] public Task<IActionResult> ListRefunds()=>Dispatch("ListRefunds");
 [HttpPost("transactions/{id}/reversals", Name="ReverseTransfer")] public Task<IActionResult> ReverseTransfer()=>Dispatch("ReverseTransfer");
}
[ApiController,Route("api/v1")] public sealed class LedgerController(EndpointService service): Gateway(service){
 [HttpGet("ledger/accounts", Name="ListAccounts")] public Task<IActionResult> ListAccounts()=>Dispatch("ListAccounts");
 [HttpGet("ledger/accounts/{id}", Name="GetAccount")] public Task<IActionResult> GetAccount()=>Dispatch("GetAccount");
 [HttpGet("ledger/accounts/{id}/lines", Name="ListAccountLines")] public Task<IActionResult> ListAccountLines()=>Dispatch("ListAccountLines");
 [HttpGet("ledger/entries", Name="ListEntries")] public Task<IActionResult> ListEntries()=>Dispatch("ListEntries");
 [HttpGet("ledger/entries/{id}", Name="GetEntry")] public Task<IActionResult> GetEntry()=>Dispatch("GetEntry");
 [HttpGet("ledger/trial-balance", Name="TrialBalance")] public Task<IActionResult> TrialBalance()=>Dispatch("TrialBalance");
}
[ApiController,Route("api/v1")] public sealed class SettlementsController(EndpointService service): Gateway(service){
 [HttpPost("settlements", Name="CreateSettlement")] public Task<IActionResult> CreateSettlement()=>Dispatch("CreateSettlement");
 [HttpGet("settlements", Name="ListSettlements")] public Task<IActionResult> ListSettlements()=>Dispatch("ListSettlements");
 [HttpGet("settlements/{id}", Name="GetSettlement")] public Task<IActionResult> GetSettlement()=>Dispatch("GetSettlement");
 [HttpGet("settlements/{id}/items", Name="ListSettlementItems")] public Task<IActionResult> ListSettlementItems()=>Dispatch("ListSettlementItems");
 [HttpPost("settlements/{id}/approve", Name="ApproveSettlement")] public Task<IActionResult> ApproveSettlement()=>Dispatch("ApproveSettlement");
 [HttpPost("settlements/{id}/execute", Name="ExecuteSettlement")] public Task<IActionResult> ExecuteSettlement()=>Dispatch("ExecuteSettlement");
 [HttpPost("settlements/{id}/retry", Name="RetrySettlement")] public Task<IActionResult> RetrySettlement()=>Dispatch("RetrySettlement");
}
[ApiController,Route("api/v1")] public sealed class ReconciliationController(EndpointService service): Gateway(service){
 [HttpPost("reconciliation/imports", Name="ImportStatement")] public Task<IActionResult> ImportStatement()=>Dispatch("ImportStatement");
 [HttpGet("reconciliation/runs", Name="ListRuns")] public Task<IActionResult> ListRuns()=>Dispatch("ListRuns");
 [HttpGet("reconciliation/runs/{id}", Name="GetRun")] public Task<IActionResult> GetRun()=>Dispatch("GetRun");
 [HttpPost("reconciliation/runs/{id}/match", Name="MatchStatement")] public Task<IActionResult> MatchStatement()=>Dispatch("MatchStatement");
 [HttpGet("reconciliation/runs/{id}/discrepancies", Name="ListDiscrepancies")] public Task<IActionResult> ListDiscrepancies()=>Dispatch("ListDiscrepancies");
 [HttpPost("reconciliation/discrepancies/{id}/resolve", Name="ResolveDifference")] public Task<IActionResult> ResolveDifference()=>Dispatch("ResolveDifference");
}
[ApiController,Route("api/v1")] public sealed class ReportsController(EndpointService service): Gateway(service){
 [HttpGet("reports/summary", Name="Summary")] public Task<IActionResult> Summary()=>Dispatch("Summary");
 [HttpGet("reports/transactions", Name="TransactionReport")] public Task<IActionResult> TransactionReport()=>Dispatch("TransactionReport");
 [HttpGet("reports/wallets", Name="WalletReport")] public Task<IActionResult> WalletReport()=>Dispatch("WalletReport");
 [HttpGet("reports/settlements", Name="SettlementReport")] public Task<IActionResult> SettlementReport()=>Dispatch("SettlementReport");
 [HttpGet("reports/discrepancies", Name="DifferenceReport")] public Task<IActionResult> DifferenceReport()=>Dispatch("DifferenceReport");
 [HttpGet("reports/transactions.csv", Name="ExportTransactions")] public Task<IActionResult> ExportTransactions()=>Dispatch("ExportTransactions");
}
[ApiController,Route("api/v1")] public sealed class AuditLogsController(EndpointService service): Gateway(service){
 [HttpGet("audit-logs", Name="ListAudit")] public Task<IActionResult> ListAudit()=>Dispatch("ListAudit");
 [HttpGet("audit-logs/{id}", Name="GetAudit")] public Task<IActionResult> GetAudit()=>Dispatch("GetAudit");
 [HttpGet("audit-logs/trace/{traceId}", Name="TraceAudit")] public Task<IActionResult> TraceAudit()=>Dispatch("TraceAudit");
}
