namespace LedgerFlow.Domain;

public readonly record struct WalletSnapshot(long Posted, long Held)
{
    public long Available => checked(Posted - Held);
    public bool CanDebit(long amount) => Held >= 0 && Posted >= Held && amount > 0 && amount <= Available;
}
