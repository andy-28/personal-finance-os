using PersonalFinance.Application.CreditCards;
using PersonalFinance.Domain.StatementImports;

namespace PersonalFinance.Application.Tests;

public sealed class StatementPaymentCalculatorTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid CardId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 10, 6, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Richart_Statement_Exposes_Statement_Ledger_Difference_Without_Mutating_Either_Truth()
    {
        var statement = Statement();

        var summary = StatementPaymentCalculator.Create(statement, [], 13252m);

        Assert.Equal(21504m, summary.StatementAmount);
        Assert.Equal(0m, summary.PaidAmount);
        Assert.Equal(21504m, summary.RemainingAmount);
        Assert.Equal(StatementPaymentStatus.Unpaid, summary.PaymentStatus);
        Assert.Equal(13252m, summary.LedgerReferenceAmount);
        Assert.Equal(8252m, summary.ReconciliationDifference);
        Assert.True(summary.NeedsReconciliation);
    }

    [Fact]
    public void Partial_Payment_Updates_Remaining_And_Status()
    {
        var statement = Statement();
        var payment = CreditCardStatementPayment.Create(UserId, statement.Id, Guid.NewGuid(), 10000m, 10000m, 13252m, Now);

        var summary = StatementPaymentCalculator.Create(statement, [payment], 3252m);

        Assert.Equal(10000m, summary.PaidAmount);
        Assert.Equal(11504m, summary.RemainingAmount);
        Assert.Equal(StatementPaymentStatus.PartiallyPaid, summary.PaymentStatus);
        Assert.Equal(8252m, summary.ReconciliationDifference);
    }

    [Fact]
    public void Full_Statement_Payment_Preserves_Unreconciled_Amount()
    {
        var statement = Statement();
        var payment = CreditCardStatementPayment.Create(UserId, statement.Id, Guid.NewGuid(), 21504m, 13252m, 13252m, Now);

        var summary = StatementPaymentCalculator.Create(statement, [payment], 0m);

        Assert.Equal(21504m, summary.PaidAmount);
        Assert.Equal(0m, summary.RemainingAmount);
        Assert.Equal(StatementPaymentStatus.Paid, summary.PaymentStatus);
        Assert.Equal(8252m, summary.ReconciliationDifference);
        Assert.Equal(8252m, summary.UnreconciledPaymentAmount);
    }

    private static StatementImportBatch Statement()
    {
        var statement = StatementImportBatch.Create(UserId, CardId, "Richart", "statement.pdf", "hash", "test", Now);
        statement.MarkParsed(new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30), new DateOnly(2026, 10, 5),
            null, null, null, 21504m, null, false, Now);
        statement.MarkPosted(false, Now);
        return statement;
    }
}
