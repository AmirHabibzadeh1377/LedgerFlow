# مدل منطقی SQL Server

این مدل در سطح طراحی است. Migration واقعی با EF و SQL اختصاصی ساخته شود. خط‌های زیر نام جدول و ستون‌های اصلی را فهرست می‌کنند. U یعنی UNIQUE، I یعنی index، ? یعنی nullable. تمام جداول دامنه به جز جداول اتصال با Id uniqueidentifier و CreatedAt datetime2(7) UTC، تغییرپذیرها با UpdatedAt و RowVersion. همه ارجاعات Id داخلی FK با NO ACTION، به جز شناسه‌های خارجی و ارجاع چندریختی صریح. وضعیت‌ها smallint با enum ثابت و CHECK، ارز char(3) با FK، سایر متن‌ها nvarchar با حداکثر طول صریح. email normalized، کلیدهای فنی با مقایسه ordinal. ایندکس یکتا برای ستون اختیاری فقط روی IS NOT NULL. داده مالی حذف فیزیکی نشود.

## Identity

ASP.NET Core Identity<Guid> با جداول استاندارد claims، logins، tokens، نقش‌ها و کلیدهای مرکب خودش. ستون‌های زیر تغییر یا افزوده شوند.

- Users(NormalizedEmail U, Status, SecurityVersion, TwoFactorEnabled)
- Roles(NormalizedName U, Family?, IsSystem)
- UserRoles(UserId,RoleId) PK جفت
- Permissions(Code U,Family)
- RolePermissions(RoleId,PermissionId) PK جفت
- Sessions(UserId,FamilyId U,ExpiresAt,RevokedAt?,SecurityVersion) I(UserId,RevokedAt)
- RefreshTokens(SessionId,TokenHash U,ExpiresAt,UsedAt?,ReplacedById?,RevokedAt?)
- MfaChallenges(UserId,ExpiresAt,UsedAt?,Attempts,Purpose)؛ secret با Data Protection، key ring پایدار و مشترک

## Wallet

- Currencies(Code U,Scale,Enabled)
- Wallets(UserId,Currency,Status,ClosedAt?) U(UserId,Currency)
- WalletBalances(WalletId U,PostedMinor,HeldMinor)؛ Available محاسباتی، CHECK مانده و hold طبق SPEC
- WalletLimits(WalletId U,PerTransferMinor,DailyMinor)؛ 0 < per ≤ daily
- BalanceHolds(WalletId,WithdrawalTransactionId? U,AmountMinor,Kind,Status,Reason,ExpiresAt?,EndedAt?) I(WalletId,Status) و I(Status,ExpiresAt). فقط hold برداشت FK تراکنش و فقط دستی انقضا دارد.
- DemoBeneficiaries(UserId,Currency,Label,Enabled)؛ هیچ داده بانکی واقعی

## Finance

- Transactions(Type,Status,ActorId,SourceWalletId?,DestinationWalletId?,AmountMinor,Currency,Reference,ParentId?,Reason?,PostedAt?,FinalAt?) U(ActorId,Type,Reference)، I(SourceWalletId,CreatedAt,Id) INCLUDE(AmountMinor,Status,Type)، مشابه برای مقصد، I(ParentId,Type,Status)، I(Status,Currency,PostedAt,Id). شرط نوع روی حضور مبدأ و مقصد و والد، U(ParentId) فیلترشده برای Reversal موفق. پرداخت خارجی تنها یک سمت دارد. همه تراکنش‌های داخلی در همین جدول هستند.
- PaymentAttempts(TransactionId U,Provider,ProviderRef? U,BeneficiaryId?,DispatchedAt?,LastCheckedAt?,NextCheckAt?)؛ تنها برای واریز یا برداشت و فقط یک هویت درگاه برای کل چرخه
- ProviderEvents(TransactionId,ProviderRef,Outcome,OccurredAt,ProcessingStatus,EventId U) U(TransactionId,ProviderRef,Outcome). رویداد متناقض هم ذخیره و جداگانه بررسی شود.
- TransactionEvents(TransactionId,OldStatus?,NewStatus,EventType,ActorId?,CorrelationId,Sequence) U(TransactionId,Sequence) فقط افزودن

## Accounting

- Accounts(Code U,Kind,Currency,WalletId? U)؛ برای هر (Currency,Kind) غیرکیفی یک ردیف یکتا. حساب کیف و کیف هم‌ارز با FK مرکب
- JournalEntries(TransactionId? U,SettlementId? U,Currency,PostedAt,CorrelationId)؛ دقیقاً یک FK پر، I(Currency,PostedAt,Id)
- JournalLines(EntryId,LineNo,AccountId,Currency,Side,AmountMinor) U(EntryId,LineNo)، U(EntryId,Side)، I(AccountId,EntryId) INCLUDE(Side,AmountMinor). FK مرکب با ارز به Entry و Account با alternate key لازم. محدودسازی به دو سطر با LineNo در ۱ و ۲. تضمین وجود هر دو و تساوی با procedure و منع DML مستقیم. برای محاسبه تاریخی از PostedAt سند استفاده کن.

## Settlement

- Batches(Currency,Cutoff,Status,NetMinor,CreatedBy,ApprovedBy?,ApprovedAt?,CompletedAt?,FailureCode?) CHECK تأییدکننده متفاوت
- Items(BatchId,TransactionId U,SignedMinor) I(BatchId,Id)؛ در حالت Failed هم تخصیص پابرجاست
- Runs(StatementId U,Currency,FromUtc,ToUtc,Status,MatchedCount,StartedAt?,CompletedAt?)
- StatementRows(RunId,RowNo,ProviderRef,Type,AmountMinor,Status,OccurredAt) U(RunId,RowNo)، I(RunId,ProviderRef,Type)
- Discrepancies(RunId?,ProviderEventId?,TransactionId?,GroupKey,Kind,ExpectedJson?,ActualJson?,Status,Reason?,Evidence?,ResolvedBy?,ResolvedAt?)؛ دقیقاً یکی از Run یا ProviderEvent، U(RunId,GroupKey) یا U(ProviderEventId,GroupKey) فیلترشده. اختلاف رویداد بدون Run از گزارش اختلافات قابل دسترس است. مجوز محدود گزارش برای finance نیز برای پیگیری همین موارد در نظر بگیر.

## Infrastructure و Notification

- IdempotencyKeys(ActorId,Operation,RequestKey,Fingerprint binary(32),ResponseStatus,ResponseJson,Location?,ResourceId?) U(ActorId,Operation,RequestKey)
- OutboxMessages(EventId U,AggregateId,Type,SchemaVersion,Payload,CorrelationId,Attempts,NextAttemptAt,LeaseToken?,LeaseUntil?,PublishedAt?,DeadAt?) I(PublishedAt,NextAttemptAt,LeaseUntil)
- InboxMessages(Consumer,EventId,ProcessedAt) U(Consumer,EventId)
- AuditLogs(ActorId?,Action,TargetType,TargetId?,Outcome,TraceId,Reason?,SafeChangesJson?) I(TraceId)، I(CreatedAt,Id)، append only، actor سیستم مجاز. شکست‌های audit بعد از rollback در تراکنش جداگانه و بدون متن حساس.
- Notification.Notifications(EventId,RecipientId,Kind,Status,RenderedText) U(EventId,RecipientId,Kind)
- Notification.NotificationAttempts(NotificationId,AttemptNo,Outcome,ErrorCode?) U(NotificationId,AttemptNo)

### ترتیب migration

Identity و ارز → کیف و حدود و مقصد → تراکنش، hold و درگاه → batch و مغایرت → حساب و اسناد → زیرساخت و اعلان → procedure، دسترسی‌ها و seed ثابت. هیچ FK دوطرفه اضافی مانند Transaction.EntryId نساز. در پاسخ API آن را با join به دست آور. سینک seedها با کلید طبیعی قابل تکرار. داده دمو opt-in و مستقل از migration. تعداد جداول فیزیکی عمداً از برآورد اولیه ۳۰ بیشتر است تا نشست، دریافت پیام، تاریخچه و سطرهای فایل مجزا بمانند.
