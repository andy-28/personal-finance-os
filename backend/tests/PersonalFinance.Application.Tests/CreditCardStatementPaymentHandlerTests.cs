using PersonalFinance.Application.Abstractions.Authentication;
using PersonalFinance.Application.Abstractions.Persistence;
using PersonalFinance.Application.Abstractions.Time;
using PersonalFinance.Application.CreditCards;
using PersonalFinance.Application.CreditCards.Models;
using PersonalFinance.Domain.Accounts;
using PersonalFinance.Domain.Categories;
using PersonalFinance.Domain.CreditCards;
using PersonalFinance.Domain.FinancialEvents;
using PersonalFinance.Domain.Recurring;
using PersonalFinance.Domain.StatementImports;
using PersonalFinance.Domain.Transactions;
using PersonalFinance.Domain.TransactionCaptures;
using PersonalFinance.Domain.Users;
using PersonalFinance.Domain.UserSettings;

namespace PersonalFinance.Application.Tests;

public sealed class CreditCardStatementPaymentHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 6, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Richart_Full_Statement_Payment_Preserves_Cash_Truth_Without_Overpaying_Card_Liability()
    {
        var fixture = Fixture.Create();
        var historicalTransactions = fixture.Db.TransactionItems.ToArray();

        var result = await fixture.Handler.Handle(new CreateCreditCardPaymentCommand(new CreditCardPaymentRequest(
            fixture.CardAccount.Id, fixture.Bank.Id, 21504m, new DateOnly(2026, 10, 6), "2026/09 statement", fixture.Statement.Id)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var payment = fixture.Db.TransactionItems.Single(transaction => transaction.Id == result.Value.Id);
        Assert.Equal(TransactionType.CreditCardPayment, payment.Type);
        Assert.Contains(payment.Entries, entry => entry.AccountId == fixture.Bank.Id && entry.Amount == -21504m);
        Assert.Contains(payment.Entries, entry => entry.AccountId == fixture.CardAccount.Id && entry.Amount == -13252m);
        Assert.Single(fixture.Db.StatementPaymentItems);
        Assert.Equal(8252m, fixture.Db.StatementPaymentItems[0].Amount - fixture.Db.StatementPaymentItems[0].LedgerLiabilityAppliedAmount);
        Assert.All(historicalTransactions, transaction => Assert.Contains(transaction, fixture.Db.TransactionItems));
        Assert.DoesNotContain(fixture.Db.TransactionItems, transaction => transaction.Type is TransactionType.Expense or TransactionType.OpeningBalance);
    }

    [Fact]
    public async Task Fully_Paid_Statement_Cannot_Create_Duplicate_Payment()
    {
        var fixture = Fixture.Create();
        var request = new CreditCardPaymentRequest(fixture.CardAccount.Id, fixture.Bank.Id, 21504m,
            new DateOnly(2026, 10, 6), null, fixture.Statement.Id);

        var first = await fixture.Handler.Handle(new CreateCreditCardPaymentCommand(request), CancellationToken.None);
        var duplicate = await fixture.Handler.Handle(new CreateCreditCardPaymentCommand(request), CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(duplicate.IsFailure);
        Assert.Single(fixture.Db.StatementPaymentItems);
        Assert.Single(fixture.Db.TransactionItems, transaction => transaction.Type == TransactionType.CreditCardPayment);
    }

    [Fact]
    public async Task Statement_And_Payment_Relation_Are_Owner_Scoped()
    {
        var fixture = Fixture.Create();
        var otherStatement = Fixture.CreateStatement(Guid.NewGuid(), fixture.CardAccount.Id);
        fixture.Db.StatementItems.Add(otherStatement);

        var result = await fixture.Handler.Handle(new CreateCreditCardPaymentCommand(new CreditCardPaymentRequest(
            fixture.CardAccount.Id, fixture.Bank.Id, 100m, new DateOnly(2026, 10, 6), null, otherStatement.Id)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Empty(fixture.Db.StatementPaymentItems);
        Assert.DoesNotContain(fixture.Db.TransactionItems, transaction => transaction.Type == TransactionType.CreditCardPayment);
    }

    [Fact]
    public async Task Ledger_Only_Payment_Cannot_Create_Negative_Card_Liability()
    {
        var fixture = Fixture.Create();

        var result = await fixture.Handler.Handle(new CreateCreditCardPaymentCommand(new CreditCardPaymentRequest(
            fixture.CardAccount.Id, fixture.Bank.Id, 21504m, new DateOnly(2026, 10, 6), null, null)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Amount", result.FirstError?.Code);
        Assert.DoesNotContain(fixture.Db.TransactionItems, transaction => transaction.Type == TransactionType.CreditCardPayment);
    }

    private sealed record Fixture(FakeDb Db, CreditCardsHandler Handler, Account Bank, Account CardAccount, StatementImportBatch Statement)
    {
        public static Fixture Create()
        {
            var userId = Guid.NewGuid();
            var db = new FakeDb();
            var bank = Account.Create(userId, "Richart", AccountType.Checking, "TWD", null, 0, Now);
            var cardAccount = Account.Create(userId, "Richart Go Go", AccountType.CreditCard, "TWD", null, 1, Now);
            db.AccountItems.AddRange([bank, cardAccount]);
            db.CardItems.Add(CreditCardAccount.Create(userId, cardAccount.Id, "Richart", "Go Go", "5801", 200000m, 2, 5, bank.Id, Now));
            db.AddLedger(Transaction.CreateCreditCardPurchase(userId, cardAccount.Id, Guid.NewGuid(), 13252m,
                new DateOnly(2026, 9, 10), "Existing ledger", null, Now));
            var statement = CreateStatement(userId, cardAccount.Id);
            db.StatementItems.Add(statement);
            return new Fixture(db, new CreditCardsHandler(db, new CurrentUser(userId), new Clock()), bank, cardAccount, statement);
        }

        public static StatementImportBatch CreateStatement(Guid userId, Guid cardId)
        {
            var statement = StatementImportBatch.Create(userId, cardId, "Richart", $"{Guid.NewGuid():N}.pdf", Guid.NewGuid().ToString("N"), "test", Now);
            statement.MarkParsed(new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30), new DateOnly(2026, 10, 5),
                null, null, null, 21504m, null, false, Now);
            statement.MarkPosted(false, Now);
            return statement;
        }
    }

    private sealed class CurrentUser(Guid id) : ICurrentUser { public Guid UserId { get; } = id; public bool IsAuthenticated => true; }
    private sealed class Clock : IDateTimeProvider { public DateTimeOffset UtcNow => Now; }

    private sealed class FakeDb : IApplicationDbContext
    {
        public List<Account> AccountItems { get; } = [];
        public List<CreditCardAccount> CardItems { get; } = [];
        public List<Transaction> TransactionItems { get; } = [];
        public List<TransactionEntry> EntryItems { get; } = [];
        public List<CreditCardTransactionMetadata> MetadataItems { get; } = [];
        public List<StatementImportBatch> StatementItems { get; } = [];
        public List<CreditCardStatementPayment> StatementPaymentItems { get; } = [];
        public IQueryable<User> Users => Array.Empty<User>().AsQueryable();
        public IQueryable<RefreshToken> RefreshTokens => Array.Empty<RefreshToken>().AsQueryable();
        public IQueryable<Account> Accounts => AccountItems.AsQueryable();
        public IQueryable<Category> Categories => Array.Empty<Category>().AsQueryable();
        public IQueryable<CreditCardAccount> CreditCardAccounts => CardItems.AsQueryable();
        public IQueryable<FinancialEvent> FinancialEvents => Array.Empty<FinancialEvent>().AsQueryable();
        public IQueryable<FinancialEventChecklistItem> FinancialEventChecklistItems => Array.Empty<FinancialEventChecklistItem>().AsQueryable();
        public IQueryable<FinancialEventActivity> FinancialEventActivities => Array.Empty<FinancialEventActivity>().AsQueryable();
        public IQueryable<FinancialEventCaptureLink> FinancialEventCaptureLinks => Array.Empty<FinancialEventCaptureLink>().AsQueryable();
        public IQueryable<CreditCardTransactionMetadata> CreditCardTransactionMetadata => MetadataItems.AsQueryable();
        public IQueryable<InstallmentPlan> InstallmentPlans => Array.Empty<InstallmentPlan>().AsQueryable();
        public IQueryable<InstallmentScheduleItem> InstallmentScheduleItems => Array.Empty<InstallmentScheduleItem>().AsQueryable();
        public IQueryable<StatementImportBatch> StatementImportBatches => StatementItems.AsQueryable();
        public IQueryable<StatementImportRow> StatementImportRows => Array.Empty<StatementImportRow>().AsQueryable();
        public IQueryable<CreditCardStatementPayment> CreditCardStatementPayments => StatementPaymentItems.AsQueryable();
        public IQueryable<RecurringTransactionTemplate> RecurringTransactionTemplates => Array.Empty<RecurringTransactionTemplate>().AsQueryable();
        public IQueryable<RecurringTransactionOccurrence> RecurringTransactionOccurrences => Array.Empty<RecurringTransactionOccurrence>().AsQueryable();
        public IQueryable<Transaction> Transactions => TransactionItems.AsQueryable();
        public IQueryable<TransactionEntry> TransactionEntries => EntryItems.AsQueryable();
        public IQueryable<TransactionCapture> TransactionCaptures => Array.Empty<TransactionCapture>().AsQueryable();
        public IQueryable<CaptureApiToken> CaptureApiTokens => Array.Empty<CaptureApiToken>().AsQueryable();
        public IQueryable<UserSetting> UserSettings => Array.Empty<UserSetting>().AsQueryable();
        public void AddLedger(Transaction transaction) { TransactionItems.Add(transaction); EntryItems.AddRange(transaction.Entries); }
        public void AddUser(User user) { }
        public void AddRefreshToken(RefreshToken refreshToken) { }
        public void AddAccount(Account account) => AccountItems.Add(account);
        public void AddCategory(Category category) { }
        public void AddCreditCardAccount(CreditCardAccount creditCardAccount) => CardItems.Add(creditCardAccount);
        public void AddFinancialEvent(FinancialEvent financialEvent) { }
        public void AddFinancialEventChecklistItem(FinancialEventChecklistItem item) { }
        public void AddFinancialEventActivity(FinancialEventActivity activity) { }
        public void AddFinancialEventCaptureLink(FinancialEventCaptureLink link) { }
        public void AddCreditCardTransactionMetadata(CreditCardTransactionMetadata metadata) => MetadataItems.Add(metadata);
        public void AddInstallmentPlan(InstallmentPlan installmentPlan) { }
        public void AddStatementImportBatch(StatementImportBatch batch) => StatementItems.Add(batch);
        public void AddStatementImportRows(IEnumerable<StatementImportRow> rows) { }
        public void AddCreditCardStatementPayment(CreditCardStatementPayment payment) => StatementPaymentItems.Add(payment);
        public void AddRecurringTransactionTemplate(RecurringTransactionTemplate template) { }
        public void AddRecurringTransactionOccurrence(RecurringTransactionOccurrence occurrence) { }
        public void AddTransaction(Transaction transaction) => AddLedger(transaction);
        public void AddTransactionEntries(IEnumerable<TransactionEntry> entries) => EntryItems.AddRange(entries);
        public void AddTransactionCapture(TransactionCapture capture) { }
        public void AddCaptureApiToken(CaptureApiToken token) { }
        public void AddUserSetting(UserSetting userSetting) { }
        public void RemoveTransactionEntries(IEnumerable<TransactionEntry> entries) { }
        public void RemoveFinancialEventCaptureLink(FinancialEventCaptureLink link) { }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(1);
        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken) => operation(cancellationToken);
    }
}
