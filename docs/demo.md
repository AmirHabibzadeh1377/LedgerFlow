# Five-minute walkthrough

Prepare separate sessions for customer1, customer2, simulator9, finance3, finance4 and auditor7. Show the sandbox banner throughout. Use fresh IRR wallets and a clean demo database. Do not display credentials or MFA setup.

1. **0–1 minute** Open the two wallets. Copy the wallet identifiers. Create a 10000000 IRR deposit for A. Open the simulator deposit queue and confirm Success using its generated provider reference. Show the new balance.
2. **1–2 minutes** Preview and confirm a 3000000 transfer to B. Read the timeline and demonstrate the same receipt on refresh. Show balances of 7000000 and 3000000.
3. **2–3 minutes** From B refund 1000000 against the transfer. From A request a 1500000 withdrawal to the synthetic IRR beneficiary. Show posted 8000000, held 1500000 and available 6500000. Confirm Success in the simulator.
4. **3–4 minutes** Create a batch with a past cutoff after the last result. Demonstrate rejection of self-approval. Approve with the other finance account and execute. Inspect a net of 8500000.
5. **4–5 minutes** Show five journals and ten lines, debit and credit totals of 24000000 and zero clearing. Import the two provider references using the statement fields in the API schema. Match once with accurate amounts and again with a distinct statement ID and one modified amount. Show the discrepancy without changing the wallets.

The automated reference fixture is ReferenceDemo in tests/LedgerFlow.IntegrationTests/Demo.cs.
