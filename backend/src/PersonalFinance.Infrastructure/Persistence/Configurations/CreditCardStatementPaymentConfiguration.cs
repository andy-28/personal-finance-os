using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PersonalFinance.Domain.StatementImports;
using PersonalFinance.Domain.Transactions;

namespace PersonalFinance.Infrastructure.Persistence.Configurations;

public sealed class CreditCardStatementPaymentConfiguration : IEntityTypeConfiguration<CreditCardStatementPayment>
{
    public void Configure(EntityTypeBuilder<CreditCardStatementPayment> builder)
    {
        builder.ToTable("credit_card_statement_payments");
        builder.HasKey(payment => payment.Id);
        builder.Property(payment => payment.Id).HasColumnName("id");
        builder.Property(payment => payment.UserId).HasColumnName("user_id");
        builder.Property(payment => payment.StatementImportBatchId).HasColumnName("statement_import_batch_id");
        builder.Property(payment => payment.TransactionId).HasColumnName("transaction_id");
        builder.Property(payment => payment.Amount).HasColumnName("amount").HasPrecision(18, 2);
        builder.Property(payment => payment.LedgerLiabilityAppliedAmount).HasColumnName("ledger_liability_applied_amount").HasPrecision(18, 2);
        builder.Property(payment => payment.LedgerOutstandingBeforePayment).HasColumnName("ledger_outstanding_before_payment").HasPrecision(18, 2);
        builder.Property(payment => payment.CreatedAtUtc).HasColumnName("created_at_utc");
        builder.HasIndex(payment => payment.TransactionId).IsUnique();
        builder.HasIndex(payment => new { payment.UserId, payment.StatementImportBatchId });
        builder.HasOne<StatementImportBatch>().WithMany().HasForeignKey(payment => payment.StatementImportBatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Transaction>().WithMany().HasForeignKey(payment => payment.TransactionId).OnDelete(DeleteBehavior.Restrict);
    }
}
