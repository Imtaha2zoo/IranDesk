# راهنمای مخزن گیت‌هاب ایران‌دسک

> مخزن رسمی پروژه: <https://github.com/Imtaha2zoo/IranDesk>
> فایل‌های این پروژه از طریق ابزار متصل گیت‌هاب روی شاخهٔ `main` پوش شده‌اند.

## کلون‌کردن و ساخت از مخزن

```powershell
git clone https://github.com/Imtaha2zoo/IranDesk.git
cd IranDesk
powershell -ExecutionPolicy Bypass -File scripts\fetch-fonts.ps1   # دریافت فونت‌های باینری وزیرمتن
dotnet build IranDesk.sln -c Release
```

## نکتهٔ فونت‌ها

فونت‌های وزیرمتن (`src/IranDesk.UI/Assets/Fonts/*.ttf`) فایل باینری هستند و در مخزن گیت‌هاب نگه‌داری نمی‌شوند؛
اما فایل `OFL.txt` (مجوز SIL Open Font License) در مخزن هست و اسکریپت `scripts/fetch-fonts.ps1`
آن‌ها را از مخزن رسمی [rastikerdar/vazirmatn](https://github.com/rastikerdar/vazirmatn) (نسخهٔ ۳۳.۰۰۳) دانلود می‌کند.
`IranDesk.UI.csproj` با الگوی `Assets\Fonts\*.ttf` فونت‌ها را خودکار شامل می‌شود؛ پس حتی اگر فونت‌ها دانلود نشده باشند
بیلد بدون خطا انجام می‌شود و برنامه با فونت سیستم (Segoe UI) بالا می‌آید.
در بستهٔ زیپ انتشار، فونت‌ها از قبل داخل پوشه قرار دارند و نیازی به اجرای اسکریپت نیست.
