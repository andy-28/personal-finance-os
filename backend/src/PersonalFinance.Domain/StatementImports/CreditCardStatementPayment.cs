using PersonalFinance.Domain.Common;

namespace PersonalFinance.Domain.StatementImports;

public sealed class CreditCardStatementPayment : Entity
{
    private CreditCardStatementPayment() { }

    private CreditCardStatementPayment(
        Guid id,
        Guid userId,
        Guid statementImportBatchId,
        Guid transactionId,
        decimal amount,
        decimal ledgerLiabilityAppliedAmount,
        decimal ledgerOutstandingBeforePayment,
        DateTimeOffset utcNow)
    {
        Id = id == Guid.Empty ? throw new ArgumentException("Payment relation id is required.", nameof(id)) : id;
        UserId = userId == Guid.Empty ? throw new ArgumentException("User id is required.", nameof(userId)) : userId;
        StatementImportBatchId = statementImportBatchId == Guid.Empty ? throw new ArgumentException("Statement id is required.", nameof(statementImportBatchId)) : statementImportBatchId;
        TransactionId = transactionId == Guid.Empty ? throw new ArgumentException("Transaction id is required.", nameof(transactionId)) : transactionId;
        Amount = Positive(amount, nameof(amount));
        LedgerOutstandingBeforePayment = NonNegative(ledgerOutstandingBeforePayment, nameof(ledgerOutstandingBeforePayment));
        LedgerLiabilityAppliedAmount = NonNegative(ledgerLiabilityAppliedAmount, nameof(ledgerLiabilityAppliedAmount));
        if (LedgerLiabilityAppliedAmount > Amount)
            throw new ArgumentException("Ledger liability applied amount cannot exceed the statement payment amount.", nameof(ledgerLiabilityAppliedAmount));
        if (LedgerLiabilityAppliedAmount > LedgerOutstandingBeforePayment)
            throw new ArgumentException("Ledger liability applied amount cannot exceed the outstanding liability.", nameof(ledgerLiabilityAppliedAmount));
        CreatedAtUtc = utcNow;
    }

    public Guid UserId { get; private set; }
    public Guid StatementImportBatchId { get; private set; }
    public Guid TransactionId { get; private set; }
    public decimal Amount { get; private set; }
    public decimal LedgerLiabilityAppliedAmount { get; private set; }
    public decimal LedgerOutstandingBeforePayment { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static CreditCardStatementPayment Create(
        Guid userId,
        Guid statementImportBatchId,
        Guid transactionId,
        decimal amount,
        decimal ledgerLiabilityAppliedAmount,
        decimal ledgerOutstandingBeforePayment,
        DateTimeOffset utcNow) =>
        new(Guid.NewGuid(), userId, statementImportBatchId, transactionId, amount, ledgerLiabilityAppliedAmount, ledgerOutstandingBeforePayment, utcNow);

    private static decimal Positive(decimal value, string name)
    {
        if (value <= 0) throw new ArgumentException($"{name} must be greater than zero.", name);
        return decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    }

    private static decimal NonNegative(decimal value, string name)
    {
        if (value < 0) throw new ArgumentException($"{name} cannot be negative.", name);
        return decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
