# تحلیل محصول و قرارداد مهندسی LedgerFlow v1

## ۱. مرز محصول

یک پلتفرم تک‌سازمانی آزمایشی. کاربر کیف پول باز می‌کند، با درگاه فرضی شارژ می‌کند، به کیف پول دیگر منتقل می‌کند و برداشت آزمایشی دارد. تیم مالی عملیات را تا سند و صورت‌حساب درگاه ردیابی می‌کند. معیار صحت این است که هر تغییر مالی به یک سند متوازن و یک درخواست کسب‌وکاری قابل ردیابی باشد. پول واقعی، شماره کارت و شبا، احراز هویت قانونی، مالیات، نرخ تبدیل، اتصال بانک و عملیات تولید خارج از دامنه‌اند. در UI و README برچسب «محیط آزمایشی» ثابت باشد.

۱۰ ماژول منطقی و ۱۵ کنترلر. Identity شامل Auth و Users، Authorization شامل Roles و Permissions، Wallet شامل Wallets و Balances، Payment شامل Deposits و Withdrawals، Transfer، Transaction، Ledger، Settlement شامل Settlements و Reconciliation، Reporting و Audit. هر عملیات API.txt یک اکشن دارد. worker، اعلان و health ماژول پشتیبان‌اند. هسته حسابداری مشترک و فقط یک مسیر نوشتن سند وجود دارد.

## ۲. معماری و مرز وابستگی

Modular Monolith، یک SQL Server و یک تراکنش محلی برای هر تغییر مالی. دو پردازه Api و Worker. پروژه‌ها در src با پیشوند LedgerFlow و پوشه داخلی بر اساس ماژول و سپس UseCase تقسیم شوند.

- Domain شامل Money، Wallet، Hold، Transfer، Journal و قواعد خالص. بدون EF، HTTP، broker یا ساعت سیستم.
- Contracts قرارداد HTTP و پیام نسخه‌دار مستقل. Application به Domain و Contracts وابسته است. Command و Query، validator، سیاست دسترسی، پورت‌ها، handler و واحد کار در آن هستند.
- Persistence پیاده‌سازی پورت‌ها با EF Core، یک DbContext و migration، Dapper پارامتری برای گزارش. Infrastructure شامل Redis، RabbitMQ، ساعت، درگاه fake و اعلان محلی. هر دو به Application وابسته‌اند. Api و Worker فقط در composition root به پیاده‌سازی‌ها وابسته باشند. کنترلر فقط ورودی، dispatch و نگاشت خروجی.
- .NET 10، C#، FluentValidation، DI داخلی، Serilog، OpenTelemetry، SQL Server 2022، Angular پایدار سازگار با Node LTS. نسخه دقیق SDK و وابستگی‌ها را پس از restore موفق در global.json، Directory.Packages.props، lockfile و package-lock ثبت کن. به مجوز پکیج‌ها توجه کن. CQRS با dispatcher داخلی کافی است. Redis فقط cache فهرست ارزها با TTL پنج دقیقه، بدون اثر روی صحت.
- tests شامل UnitTests، IntegrationTests، ArchitectureTests و LoadTests. web/admin برای Angular، deploy برای compose، docs برای ADR، ERD، قرارداد و Runbook. کد، شناسه و README انگلیسی، متن پنل فارسی.

## ۳. قرارداد API و دسترسی

پیشوند /api/v1/، JSON camelCase، نام Controller با پسوند Controller. علامت - یعنی بدون بدنه. فیلدهای GET در query و سایر فیلدها در JSON الزامی‌اند. هر {id} و نام پایان‌یافته به Id شناسه UUID غیرخالی است مگر statementId و traceId که رشته‌اند. reference و providerRef رشته ASCII با طول ۱ تا ۶۴ از حروف، رقم، خط تیره و زیرخط. request ناشناخته یا فیلد اضافه رد شود. زمان RFC3339 با Z. بازه [from,to) حداکثر ۳۱ روز، asOf شامل همان لحظه. حداکثر ۵ دقیقه اختلاف ساعت برای رویداد شبیه‌ساز. reason از ۵ تا ۴۰۰ کاراکتر، evidence متن ۱۰ تا ۱۰۰۰، name تا ۶۴، آرایه شناسه حداکثر ۱۰۰، خالی یعنی حذف همه انتساب‌های مجاز، تکراری یا null مردود.

خروجی [] به شکل {items,nextCursor} با limit پیش‌فرض ۲۵ و حداکثر ۱۰۰، cursor مبتنی بر (createdAt,id) نزولی یا کلید ثابت معادل، مقید به فیلتر و دامنه کاربر. فیلتر اختیاری تراکنش‌ها شامل نوع، وضعیت، walletId، reference، بازه و currency است. صفحه‌بندی نباید تعداد منابع غیرمجاز را افشا کند. گزارش مالی فقط یک ارز. CSV کامل همان فیلتر با سقف ۱۰۰۰۰ ردیف، در صورت تجاوز 422 و درخواست بازه کوچک‌تر، UTF-8 و خنثی‌سازی فرمول سلول.

|scope|قانون سرور|
|---|---|
|public / cookie|بدون access token یا با refresh cookie معتبر و CSRF معتبر طبق مسیر|
|self|کاربر فعال و نشست معتبر، فقط خودش|
|owner|مالک کیف پول یا مبدأ عملیات، بررسی دوباره هنگام نوشتن|
|participant|فرستنده یا گیرنده همان رکورد، در عملیات تک‌طرفه فقط مالک|
|recipient|فقط گیرنده انتقال اصلی از موجودی خودش|
|admin|مدیر هویت برای Users/Roles/Permissions، بدون اختیار مالی ضمنی|
|risk|مسئول ریسک برای وضعیت، حدود و hold دستی، بدون انتقال به جای کاربر|
|finance|کارشناس مالی برای اصلاح، تسویه و مغایرت با تفکیک وظایف|
|auditor / adminAudit|حسابرس فقط خواندنی دفتر و لاگ|
|analyst|تحلیلگر برای گزارش‌ها با شناسه‌های مستعار و دسترسی جدا به خروجی CSV|
|simulator|فقط نقش تست در محیط Development/Test با فعال‌سازی صریح، بیرون آن مسیر حذف شود|

هر OperationId حفاظت‌شده یک permission ثابت seed شده دارد. scope حد بالای دسترسی است و permission شرط اضافی است. نقش سفارشی فقط زیرمجموعه‌ای از یک خانواده است، خانواده از اولین انتساب permission تعیین و ثابت می‌شود. نقش‌های سیستمی تغییرناپذیر. ثبت‌نام فقط نقش Customer. grant به خود، حذف آخرین مدیر، نقش متعارض مالی و حسابرس، حذف نقش در استفاده یا ایجاد permission دلخواه ممنوع. داده‌های risk از پنل با شناسه کیف و پاسخ محدود عملیات ارائه شود. برای مشاهده بیرون مالکیت فقط گزارش مجاز یا DTO محدود در خود عملیات سازمانی، بدون گسترش ListWallets. شناسه مقصد transfer تنها اجازه اعتبارسنجی می‌دهد. مخاطب به ایمیل، سایر مانده‌ها یا اطلاعات خصوصی طرف مقابل دسترسی ندارد.

ورود با ASP.NET Core Identity و هش استاندارد، حداقل ۱۲ کاراکتر، محدودیت تلاش و خطای عمومی. JWT کوتاه ۱۰ دقیقه با بررسی امضا، issuer، audience، exp، sub، sid و نسخه امنیتی فعال در سرور. refresh تصادفی ۷ روزه فقط هش در DB، چرخش اتمیک، تشخیص reuse و لغو خانواده، HttpOnly Secure SameSite=Strict با کنترل Origin و CSRF، access فقط حافظه. همه نقش‌های سیستمی غیرمشتری MFA اجباری، TOTP با کتابخانه استاندارد و ذخیره محافظت‌شده. راه‌اندازی اولیه کارکنان از CLI محلی با تأیید TOTP قبل از اعطای نقش. login یا token می‌دهد یا challenge یک‌بارمصرف ۳ دقیقه‌ای بدون توکن. تغییر دسترسی، غیرفعالسازی و logout نشست‌های مربوط را باطل کنند. بازنشانی MFA در این نسخه فقط CLI محلی کنترل‌شده. محدودیت پیشنهادی ورود ۵ خطا در ۱۵ دقیقه برای کاربر و IP، سایر دستورات ۳۰ در دقیقه برای کاربر با Retry-After.

### شکل پاسخ

همه منابع پایدار id و createdAt دارند. DTOها را مستقیم از entity سریال نکن. حداقل فیلدهای اضافه زیر را در OpenAPI تایپ کن.

- User(email,status,roles,mfaEnabled)، Role(name,family,permissionIds)، Permission(code,family)، Session(expiresAt,current)، Token(accessToken,expiresAt)، LoginResult یکی از Token یا {challengeId,expiresAt,mfaRequired:true}، Setup(otpauthUri) فقط یک بار با Cache-Control no-store.
- Wallet(currency,status,version)، Currency(code,scale)، Balance(walletId,currency,postedMinor,heldMinor,availableMinor,asOf)، Limits(dailyMinor,perTransferMinor,version)، Hold(walletId,kind,amountMinor,currency,status,expiresAt)، Quote(amountMinor,feeMinor,totalMinor,currency,eligible) بدون تضمین رزرو.
- Transaction(type,status,currency,amountMinor,reference,sourceWalletId?,destinationWalletId?,parentId?,entryId?,updatedAt)، Receipt(eventId,status)، Event(type,at,status)، Account(code,kind,currency)، Entry(transactionId?,settlementId?,currency,postedAt,lines)، Line(accountId,side,amountMinor)، Trial(currency,asOf,accounts,totalDebitMinor,totalCreditMinor) با مانده افتتاحیه صفر از آغاز سیستم.
- Batch(status,currency,cutoff,netMinor,itemCount,createdBy,approvedBy?)، Item(transactionId,signedMinor)، Run(statementId,status,currency,from,to,counts)، Difference(kind,providerRef?,expected?,actual?,status,evidence?)، Summary(currency,byType,byStatus,postedVolumeMinor,netFlowMinor)، Audit(actorId,action,targetId,outcome,traceId,at). حجم ناخالص هر عملیات موفق یک بار، جریان خالص پلتفرم فقط واریز منهای برداشت موفق. گروه‌بندی موفق‌ها بر زمان ثبت سند و بقیه بر createdAt به‌وضوح برچسب بخورد.

201 دارای Location، برای 202 لینک وضعیت عملیات در پاسخ یا Location، 204 بدون بدنه. برای PUT و DELETE مدیریتی ETag و If-Match لازم، نسخه قدیمی 412 و غایب 428. خطاها application/problem+json با type,title,status,code,traceId,errors و بدون stack. 400 INVALID_REQUEST، 401 UNAUTHENTICATED، 403 FORBIDDEN، 404 NOT_FOUND برای منبع نامربوط، 409 INSUFFICIENT_FUNDS یا LIMIT_EXCEEDED یا INVALID_STATE یا IDEMPOTENCY_CONFLICT یا REFERENCE_EXISTS، 422 CURRENCY_MISMATCH یا INVALID_AMOUNT، 429 RATE_LIMITED، 503 RETRY_LATER. خطای ناشناخته 500 با traceId.

## ۴. قرارداد پول و موتور ثبت

IRR با scale=0 و USD با scale=2، هر کاربر یک کیف برای هر ارز، بدون تبدیل ارز یا کارمزد. مبلغ مثبت بر حسب کوچک‌ترین واحد، در JSON رشته ارقام لاتین بدون علامت، اعشار یا صفر ابتدایی، در C# long با checked و در SQL bigint. حداکثر هر عملیات 10^12، مانده هر کیف 10^15، جمع‌های گزارش و تسویه decimal(38,0) با کنترل محدوده در مرز، خروجی رشته. مانده صفر مجاز و مبلغ خالص تسویه می‌تواند علامت داشته باشد. ۵۰۰ هزار تومان در مثال قبلی برابر ۵ میلیون ریال است. هیچ محاسبه مالی با float انجام نشود.

```csharp
public sealed record CreateTransferRequest(
    Guid SourceWalletId, Guid DestinationWalletId,
    string AmountMinor, string Currency, string Reference);

public readonly record struct WalletSnapshot(long Posted, long Held)
{
    public long Available => checked(Posted - Held);
    public bool CanDebit(long amount) =>
        Held >= 0 && Posted >= Held && amount > 0 && amount <= Available;
}
```

این قطعه فقط محاسبه است. تصمیم نهایی پس از قفل و بازخوانی داخل transaction انجام شود. Posted برابر جمع بستانکار منهای بدهکار حساب بدهی کیف، Held مجموع hold فعال، Available=Posted−Held. در همه commitها 0 ≤ Held ≤ Posted. تغییر مستقیم مانده از API، seed موجودی بدون سند و حذف یا ویرایش سند قطعی ممنوع.

|رویداد موفق|بدهکار|بستانکار|
|---|---|---|
|Deposit|GatewayClearing|بدهی کیف مشتری|
|Withdrawal|بدهی کیف مشتری|GatewayClearing|
|Transfer|بدهی کیف مبدأ|بدهی کیف مقصد|
|Refund یا Reversal انتقال|بدهی کیف گیرنده اصلی|بدهی کیف فرستنده اصلی|
|Settlement خالص مثبت|Bank|GatewayClearing|
|Settlement خالص منفی|GatewayClearing|Bank|

Bank و GatewayClearing حساب‌های کنترلی آزمایشی به تفکیک ارز با امکان مانده علامت‌دار هستند. batch با خالص صفر فقط اقلام را تسویه می‌کند و سند صفر ندارد. همه اسناد دو سطر مثبت مساوی هم‌ارز با حساب‌های متفاوت و یک مرجع یکتا دارند. گردش وضعیت بدون اثر مالی سند ندارد.

### الگوریتم اتمیک و تکرار امن

۱. تمام POSTهای Wallets تا Reconciliation که تغییر ایجاد می‌کنند و SetLimits، هدر Idempotency-Key از نوع UUID غیرخالی لازم دارند. Quote مستثنا. درخواست canonical شامل OperationId، شناسه‌های مسیر، داده اعتبارسنجی‌شده و ارز است. ترتیب property مؤثر نیست. اثر انگشت SHA-256 و کلید منحصر (actor,operation,key) در SQL. reference شناسه تجاری مستقل برای تمام دستورات ایجاد تراکنش، یکتا به ازای actor و type حتی با کلید جدید. replay موفق همان status و payload و Location اولیه را با هدر Idempotent-Replay برگرداند. GET وضعیت فعلی را می‌دهد. استفاده مجدد با داده متفاوت 409. بدنه بدون توکن یا PII ذخیره شود. سوابق مالی در نسخه نمایشی منقضی نشوند.

۲. پس از احراز، transaction کوتاه SQL در ReadCommitted باز کن. همه نویسنده‌ها، از جمله Worker، از قفل انحصاری transaction-owned با sp_getapplock و نام استاندارد مشترک استفاده کنند. ترتیب سراسری کلید درخواست، مرجع تجاری/رویداد، منبع اصلی (batch یا تراکنش اصلی)، کاربران به ترتیب UUID، کیف‌ها به ترتیب UUID، حساب‌های دفتر به ترتیب UUID. مجموعه را ابتدا استخراج و پس از قفل دوباره اعتبارسنجی کن. نتیجه منفی قفل یعنی rollback. read قدیمی از EF را reuse نکن. تغییر نقش/وضعیت هم قفل همان کاربر را بگیرد. پس از بررسی مجوز فعلی ابتدا replay را حل کن، سپس قواعد تجاری. ایندکس یکتا آخرین دفاع است. شکست اعتبارسنجی یا کمبود موجودی rollback و کلید آزاد، عدم قطعیت پس از commit با همان کلید استعلام شود. retry محدود حداکثر ۳ تلاش با context تازه و jitter برای بن‌بست‌های گذرا، سپس 503. اجرای مجدد تمام واحد کار با execution strategy سازگار EF، بدون تماس شبکه داخل آن.

۳. stored procedure داخلی واحد Accounting.PostEntry در transaction فراخوان، دو سطر و حساب و ارز و مرجع متناظر را کنترل و ثبت کند، مانده‌های کیف را با شرط حد و کنترل rows affected به‌روز کند. در برداشت موفق hold مرتبط همزمان مصرف شود. وضعیت عملیات، hold، سند و مانده، رویداد outbox، audit و snapshot پاسخ یکجا commit شوند. در حالت برگشت خطا هیچ اثر مالی نماند. برای App دسترسی مستقیم نوشتن Journal و PostedMinor نده. گزارش چندجدولی با snapshot سازگار. nightly self-check مانده، hold، تراز و سند مفقود را گزارش کند، بدون اصلاح خودکار.

## ۵. گردش کامل عملیات

- کیف Active ⇄ Frozen با مسئول ریسک و دلیل. Frozen عملیات مالی جدید را مسدود می‌کند، تکمیل قطعی عملیات قبلی، رفع مسدودی و خواندن مجاز است. Active → Closed فقط با صفر بودن مانده، نبود hold و عملیات باز، بدون بازگشایی یا ساخت مجدد همان ارز. بستن با انتقال قابل استرداد تا پایان مهلت متوقف شود. ایجاد کیف، حساب بدهی، limits و مانده صفر اتمیک. hold دستی روی Active تا سقف Available با انقضای آینده حداکثر ۳۰ روز، فقط Active → Released یا Expired. Worker هر دقیقه؛ تا ثبت آزادسازی همچنان مسدود است. hold برداشت هرگز دستی یا زمان‌دار نیست.
- محدودیت مشترک انتقال خروجی، برداشت و refund روی هر کیف در روز UTC ثبت درخواست، شامل pending و نامعلوم و موفق، بدون موارد رد یا لغوشده. سقف پیش‌فرض هر عملیات IRR برابر 100000000 و USD برابر 100000، روزانه ۵ برابر. از SQL تحت قفل کیف محاسبه کن. کاهش حدود روی عملیات قبلی اعمال نشود. reversal اصلاحی مستثنا ولی نباید موجودی منفی ایجاد کند.
- واریز Pending با outbox و بدون افزایش مانده. برداشت Pending با beneficiaryId از فهرست ساختگی همان کاربر و ارز که در داده demo و پنل موجود است، ایجاد hold به اندازه کامل. فهرست مقصدهای آزمایشی مجاز را در GetMe با beneficiaryId,currency,label بده. لغو فقط برداشت Pending قبل از dispatch، اتمیک با release. Worker با قفل transaction، Pending → Processing و commit، سپس شبیه‌ساز محلی درخواست را با شناسه پایدار می‌گیرد. شبیه‌ساز پیش‌فرض منتظر simulate است. پیام تکراری dispatch نباید پرداخت دیگری بسازد.
- simulate فقط برای Processing یا Unknown، outcome یکی از Success، Failed، Timeout. دریافت رویداد را ماندگار کن و 202 بده. کلید dedup شامل providerRef و outcome با کنترل transactionId. Timeout → Unknown، بدون آزادسازی یا ثبت مجدد. Success → Posted طبق جدول، Failed → Failed و آزادسازی hold برداشت. پاسخ دیررس قطعی از Unknown مجاز. وضعیت نهایی تغییرناپذیر. پیام تکراری همسان no-op، نتیجه متناقض یا ref متعلق به عملیات دیگر به پرونده اختلاف و هشدار برود. در نبود پاسخ پس از ۵ دقیقه Unknown و بررسی وضعیت با همان شناسه، بدون ارسال مجدد کور. پایان شبیه‌سازی از طریق همان فرمان نتیجه قطعی. زمان‌ها با TimeProvider قابل تست.
- انتقال هم‌ارز دو کیف فعال متفاوت، مالکیت مبدأ، کافی بودن Available، سقف خروج و ظرفیت مقصد را همزمان بررسی کن. ایجاد مستقیم Posted پس از commit. مقصد نامعتبر پاسخ عمومی. Quote مانده یا هویت مقصد را برنگرداند. Refund فقط گیرنده انتقال Posted طی ۳۰ روز از postedAt، کامل یا جزئی، با قفل والد و موجودی کافی؛ مجموع موفق از اصل بیشتر نشود. Reversal فقط مسئول مالی غیرطرف در همان مهلت، یک بار تمام مبلغ، بدون refund قبلی. پس از reversal بازپرداخت ممنوع. والد Posted ثابت بماند، وضعیت نمایشی و مبلغ باقی از فرزندان موفق محاسبه شود. refund روی refund و اصلاح خودکار پرداخت خارجی ممنوع.
- تسویه یک درگاه فرضی و یک ارز. زیر قفل ایجاد batch همان ارز، واریز و برداشت Posted تا cutoff گذشته و بدون تخصیص را به ترتیب (postedAt,id) حداکثر ۱۰۰۰ مورد بردار. واریز مثبت و برداشت منفی. خالی 409. پس از ایجاد Draft اقلام ثابت‌اند. شخص مالی دیگری Approve می‌کند. فقط Approved → Processing با execute. Worker شبیه‌ساز کاملاً محلی و اتمیک را اجرا کند → Completed و سند خالص. خطای قطعی قبل از اثر → Failed، فقط Failed با همان batch و اقلام retry می‌شود. crash در Processing با lease و بررسی سند بازیابی می‌شود. اثر خارجی برای تسویه نداریم. مبلغ بالای سقف خط سند را به batchهای کوچک‌تر تفکیک کن، سقف 10^12 هر batch بر مبنای مجموع قدر مطلق اقلام، در اولین عبور متوقف شو.
- مغایرت مستقل از تسویه است. JSON rows آرایه حداکثر ۵۰۰۰ ردیف {providerRef,type,amountMinor,status,occurredAt}، type فقط Deposit یا Withdrawal، status فقط Success/Failed، زمان در بازه UTC. statementId یکتا، رد کل ورودی خراب. تکرار ref در فایل را حفظ کن. Imported → Matching → Completed یا Failed قابل اجرای مجدد. تطبیق snapshot داخلی با postedAt یا زمان نتیجه قطعی یا زمان درخواست برای موارد بی‌نتیجه، به تفکیک ارز، نوع و ref. هر گروه به ترتیب اولویت DuplicateExternal، OnlyExternal، OnlyInternal، AmountMismatch، StatusMismatch، Matched. موارد داخلی بدون ref با شناسه داخلی مستقل بمانند. اختلاف باز → Resolved با دلیل، شاهد و شناسه مسئول، بدون تغییر مالی. تکرار اجرا اختلاف تکراری نسازد.

## ۶. پیام، پنل و عملیات

ثبت outbox همزمان با تغییر. envelope شامل eventId، type، version، aggregateId، occurredAt، correlationId و payload حداقلی. رویدادهای PaymentRequested، ProviderResultReceived، TransactionPosted، PaymentFailed، HoldReleased، SettlementRequested، SettlementCompleted و DiscrepancyOpened. ارسال با صف durable، پیام persistent، mandatory و publisher confirms. lease اتمیک ۳۰ ثانیه‌ای، ثبت Published تنها پس از confirm و مسیریابی موفق. الگوی at-least-once. مصرف‌کننده در یک تراکنش Inbox(consumer,eventId) و اثر را ثبت و بعد ACK کند. خطای موقت با تأخیر ۵، ۳۰، ۱۲۰، ۶۰۰، ۱۸۰۰ ثانیه سپس DLQ، پیام ناسازگار مستقیم DLQ. بازپخش CLI با همان eventId و audit. اعلان رسید فقط در sink محلی یک‌بار به ازای رویداد و گیرنده، بدون ارسال بیرونی.

پنل Angular مستقل با router، reactive forms و API client تولیدشده. ورود و MFA، داشبورد، کیف‌های من با سه مانده، فرم واریز و برداشت، پیش‌نمایش انتقال و تأیید، جست‌وجو و جزئیات تراکنش و timeline، refund، ابزار تست درگاه، مدیریت کاربر و نقش، کنترل ریسک، دفتر و تراز، تسویه با تأیید مستقل، ورود JSON و بررسی اختلاف، گزارش و audit. منو بر اساس MyPermissions. صفحه‌های فهرست با جست‌وجو، فیلتر، صفحه بعد و بازگشت، loading/empty/error، خطای کنار فیلد، پشتیبانی صفحه‌کلید و موبایل. تاریخ نمایشی تهران، فیلتر به UTC، واحد ارز واضح. مبلغ در JS با string/BigInt. کلید و reference یک بار در تأیید نهایی تولید و تا تعیین تکلیف همان intent نگهداری، دکمه در حین ارسال غیرفعال، timeout پیام «نتیجه هنوز مشخص نیست»، retry همان داده و کلید. وضعیت 202 با polling دارای backoff و توقف هنگام ترک صفحه. هیچ توکن یا رمز در storage ماندگار نباشد.

Compose شامل sql، migrator تک‌اجرا، api، worker، rabbitmq، redis، web با reverse proxy هم‌مبدأ. تنظیمات نمونه بدون secret و اسکریپت bootstrap محلی برای تولید secrets و داده نمایشی. دو مشتری، دو کارشناس مالی، مدیر، ریسک، حسابرس، تحلیلگر و شبیه‌ساز. /health/live مستقل، /health/ready برای API وابسته به DB و migration، Worker وابسته به DB و broker. قطع broker یا Redis نباید commit مالی را از بین ببرد. trace سراسری، لاگ بدون بدنه حساس، شاخص عمر outbox، DLQ، Unknown، اختلاف، زمان پاسخ و خطا. CI شامل restore قفل‌شده، build، تست با کانتینر SQL واقعی و broker، lint و build وب، Playwright، کنترل drift قرارداد، ساخت image. راه‌اندازی مجدد بدون حذف volume و راهنمای restore روی DB جدا، بازسازی projection از دفتر با دسترسی تعمیراتی فقط پس از گزارش مغایرت.

## مراجع فنی

- [تراکنش EF Core](https://learn.microsoft.com/en-us/ef/core/saving/transactions)
- [قفل تراکنشی SQL Server](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql)
- [تأیید انتشار و دریافت RabbitMQ](https://www.rabbitmq.com/docs/confirms)
- [اعتبارسنجی JWT](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication)

## ۷. رفع ابهام‌های پیاده‌سازی

- مسیر audit فقط برای حسابرس است. کارشناس مالی در گزارش اختلافات فقط خواندن موارد مرتبط با مسئولیت خودش را با مجوز مستقل دارد. referenceها، statementId و traceId رشته هستند. roleIds و permissionIds آرایه UUID هستند. GET و پاسخ موفق PUTهای دارای نسخه ETag متناظر با RowVersion بدهند. برای نقش‌های فاقد نسخه در DTO نیز از ETag هدر استفاده کن.
- تغییر Frozen یا غیرفعال‌سازی کاربر روی تعهد قبلی درگاه اثر بازگشتی ندارد. برای جلوگیری از عبور از سقف مانده، هنگام ایجاد واریز یا اعتبار جدید زیر قفل، Posted به علاوه مجموع واریزهای در انتظار به علاوه افزایش جدید را بررسی کن. هنگام نهایی‌سازی، واریز جاری دوبار شمرده نشود. بررسی مجدد مالکیت برای replay بدون تکرار آزمون موجودی است.
- در عملیات عادی هر کاربر مجاز به یک نقش عملیاتی در هر نشست است. مجوزها با scope سمت سرور تقاطع دارند. دسترسی approval مالی برای شخص دوم seed شود. برای self، owner، recipient و participant مجوز پایه از نقش Customer می‌آید. فقط GetMe، MyPermissions و مدیریت نشست شخصی برای تمامی کاربران فعال مجازند. شناسه کاربر همواره از claims تأییدشده گرفته شود.
- شبیه‌ساز درگاه از PaymentAttempts برای بازیابی نتیجه استفاده کند. در محیط تست فهرست عملیات Processing و Unknown برای نقش simulator با مجوز صریح و فقط id، type، currency، amountMinor و status از همان ListDeposits و ListWithdrawals قابل خواندن است. پاسخ مالک محدود به حساب خودش باقی بماند. خارج محیط تست این استثنا حذف شود.
- درگاه آزمایشی به هر PaymentAttempt در dispatch یک providerRef یکتا و پایدار بدهد. در GetDeposit و GetWithdrawal و لیست simulator آن را برگردان. فایل مغایرت از همین مقدار استفاده کند. برای آزمون کنترل‌شده نتیجه متناقض یا ref اشتباه، ورودی را در ProviderEvents ثبت و در Worker جدا کن. تعیین مالک پرداخت از روی داده ارسالی شبیه‌ساز ممنوع است.
- کلید درخواست و داده لازم برای retry در sessionStorage با تفکیک کاربر و پاک‌سازی پس از پایان عملیات یا خروج، بدون اطلاعات ورود ذخیره شود. با بازیابی نشست پس از refresh ابتدا وضعیت عملیات قبلی را بررسی کن.
