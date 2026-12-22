using FluentValidation;
namespace LedgerFlow.Application;

public sealed class InputValidator : AbstractValidator<Request>
{
    public InputValidator()
    {
        When(x => x.Data.ContainsKey("code"), () => RuleFor(x => x.S("code")).Matches(@"\A[0-9]{6}\z"));
        When(x => x.Op.Name == "Register", () =>
        {
            RuleFor(x => x.S("email")).EmailAddress().MaximumLength(256);
            RuleFor(x => x.S("password")).MinimumLength(12);
        });
        When(x => x.Op.Name == "ListTransactions", () =>
        {
            RuleFor(x => x.S("type")).Must(t => t is "" or "Transfer" or "Withdrawal" or "Deposit" or "Refund" or "Reversal");
            RuleFor(x => x.S("status")).Must(t => t is "" or "Pending" or "Processing" or "Posted" or "Failed" or "Cancelled" or "Unknown");
        });
    }
}
