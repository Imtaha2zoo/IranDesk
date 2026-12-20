# 05 — نقشهٔ راه آداپتر سروش پلاس (Adapter Roadmap)

وضعیت فعلی: **ورود حساب شخصی کامل است** (شماره ← کد ← رمز دوم SRP ← نشست رمزنگاری‌شده ← بازیابی بی‌صدا).
لایه‌های گفت‌وگو/پیام/رسانه/مخاطبین روی همین زیرساخت اتصال اضافه می‌شوند.

قاعدهٔ ثابت پروژه: تا وقتی یک قابلیت واقعاً کار نکند، Adapter به‌جای دادهٔ نمایشی، خطای شفاف
`ProtocolNotReadyException` برمی‌گرداند (نقطهٔ فعلی: `SoroushPlusAdapter.ThrowMessagesNotReady`).

## فاز ۲ — لایهٔ messages.*

| گام | متد/کار پروتکل | متد قرارداد (`IMessengerAdapter`) | نقطهٔ اتصال UI |
|---|---|---|---|
| ۲.۱ فهرست گفت‌وگوها | درخواست dialogs از سرور | `GetConversationsAsync` | `ShellViewModel.LoadConversationsAsync` (هم‌اکنون آماده) |
| ۲.۲ تاریخچهٔ پیام | صفحات پیام هر گفت‌وگو (with paging) | `GetMessagePageAsync` | لیست پیام‌های `ShellViewModel` |
| ۲.۳ ارسال متن | متد sendMessage + وضعیت ارسال | `SendTextAsync` | فرمان `SendMessageAsync` (هم‌اکنون آماده) |
| ۲.۴ به‌روزرسانی زنده | جریان updates روی اتصال باز → رویدادها | `MessageReceived` / `ConversationUpdated` | `MessengerClient` (ذخیره در SQLite + اعلان Toast) |

**معیار پذیرش فاز ۲**: پس از ورود، گفت‌وگوهای واقعی دیده شوند؛ ارسال متن به یک چت خصوصی کار کند؛
پیام ورودی با Toast و ذخیرهٔ محلی همزمان شود؛ و بستن/باز کردن برنامه تاریخچه را از SQLite بازخوانی کند.

## فاز ۳ — رسانه‌ها، مخاطبین، خوانده‌شده‌ها

| گام | متد/کار پروتکل | متد قرارداد |
|---|---|---|
| ۳.۱ ارسال فایل/تصویر | لایهٔ upload (chunked) | `SendFileAsync` |
| ۳.۲ دانلود رسانه | `upload.getFile` با کش در `cache\media` | `DownloadAttachmentAsync` |
| ۳.۳ مخاطبین | contacts.getContacts | `GetContactsAsync` |
| ۳.۴ خوانده‌شدن | readHistory / readMessages | `MarkSeenAsync` (امضای فعلی no-op) |

## فاز ۴ — جست‌وجو و گروه/کانال

- جست‌وجوی سمت سرور + فعال‌سازی قابلیت `AdapterCapabilities.SearchServerSide`
- ساخت/مدیریت گروه و کانال؛ فعال‌سازی `Groups` و `Channels` در Capabilities

## فاز ۵ — توزیع

- نصب‌کننده، امضای کد (رفع هشدار SmartScreen)، پایدارسازی ARM64

## فاز ۶ به بعد — پیام‌رسان‌های دیگر

هر پیام‌رسان یک Adapter مستقل روی همان قرارداد `IMessengerAdapter`:
بله، ایتا، روبیکا، آی‌گپ، گپ. هستهٔ ایران‌دسک (Core/Infrastructure/UI) بدون تغییر بزرگ باقی می‌ماند؛
فقط ترکیب اولیه در `App.OnStartup` گسترش می‌یابد.

## یادداشت برای توسعه‌دهندهٔ فاز ۲

- همهٔ متدهای `IMessengerAdapter` باید Thread-safe و Async بمانند (قرارداد فعلی همین را الزام می‌کند).
- وضعیت پیام‌ها (`MessageState`) را از پاسخ‌های سرور و updates نگه‌دارید؛ `MessengerClient` آن را در SQLite همگام می‌کند.
- Capabilities آداپتر را با هر فاز به‌روز کنید (`Text` فعلاً روشن است چون ارسال متن در نقشهٔ بلافاصلهٔ فاز ۲ است).
- خطاهای جدید RPC را به جدول `SoroushPhoneAuthFlow.MapRpcError` اضافه کنید تا پیام فارسی بگیرند.
