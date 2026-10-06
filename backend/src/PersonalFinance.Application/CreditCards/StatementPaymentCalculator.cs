using PersonalFinance.Application.CreditCards.Models;
using PersonalFinance.Domain.StatementImports;

namespace PersonalFinance.Application.CreditCards;

public static class StatementPaymentCalculator
{
    public static CreditCardStatementSummaryDto Create(
        StatementImportBatch statement,
        IReadOnlyList<CreditCardStatementPayment> payments,
        decimal currentLedgerOutstanding)
    {
        var statementAmount = Math.Max(statement.StatementAmount ?? 0m, 0m);
        var paidAmount = Math.Min(payments.Sum(payment => payment.Amount), statementAmount);
        var remainingAmount = Math.Max(statementAmount - paidAmount, 0m);
        var ledgerAppliedAmount = payments.Sum(payment => payment.LedgerLiabilityAppliedAmount);
        var firstPayment = payments.OrderBy(payment => payment.CreatedAtUtc).FirstOrDefault();
        var ledgerReferenceAmount = firstPayment?.LedgerOutstandingBeforePayment ?? Math.Max(currentLedgerOutstanding, 0m);
        var difference = statementAmount - ledgerReferenceAmount;
        var status = remainingAmount <= 0.01m
            ? StatementPaymentStatus.Paid
            : paidAmount > 0m
                ? StatementPaymentStatus.PartiallyPaid
                : StatementPaymentStatus.Unpaid;

        return new CreditCardStatementSummaryDto(
            statement.Id,
            statement.StatementPeriodStart,
            statement.StatementPeriodEnd,
            statement.PaymentDueDate,
            statementAmount,
            paidAmount,
            remainingAmount,
            status,
            ledgerReferenceAmount,
            difference,
            Math.Abs(difference) > 0.01m,
            ledgerAppliedAmount,
            Math.Max(paidAmount - ledgerAppliedAmount, 0m));
    }
}
