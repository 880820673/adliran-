# راهنمای انتشار عدل‌ایران روی Plesk

## ساختار بسته‌ی انتشار

پوشه‌ی `publish` شامل کل برنامه است (بک‌اند + فرانت) و به‌صورت **Self-contained** برای `win-x64` و `net8.0` ساخته می‌شود؛ یعنی نیازی به نصب .NET روی سرور نیست:

```
publish/
├── AdlIran.Api.exe          ← فایل اجرایی (Kestrel + runtime .NET 8)
├── AdlIran.Api.dll
├── coreclr.dll              ← runtime همراه بسته
├── web.config               ← تنظیمات IIS (AspNetCoreModuleV2)
├── appsettings.json         ← JWT + مسیر SQLite
├── wwwroot/
│   ├── index.html           ← خروجی Angular
│   ├── main-*.js + chunk-*.js
│   ├── fonts/               ← فونت وزیرمتن (RTL)
│   ├── favicon.svg          ← آیکون برند
│   └── uploads/             ← فایل‌های آپلودی کاربران
├── Data/                    ← دیتابیس SQLite (در اولین اجرا ساخته و seed می‌شود)
└── logs/                    ← لاگ‌های IIS (در صورت فعال‌سازی)
```

## ساخت مجدد بسته

```powershell
# ۱) بیلد فرانت
cd client
npm run build

# ۲) انتشار بک‌اند
dotnet publish server/AdlIran.Api/AdlIran.Api.csproj -c Release -r win-x64 --self-contained true -o publish

# ۳) کپی فرانت داخل wwwroot
Copy-Item client/dist/client/browser/* publish/wwwroot -Recurse -Force
New-Item -ItemType Directory publish/wwwroot/uploads -Force | Out-Null

# ۴) ساخت زیپ برای آپلود
Compress-Archive publish/* adliran-publish.zip -Force
```

## آپلود روی Plesk

1. فایل `adliran-publish.zip` را از **Files → File Manager** آپلود کنید.
2. داخل File Manager، روی زیپ **Extract** بزنید (مقصد: `httpdocs`).
3. اگر فایل‌های نسخه‌ی قبلی وجود دارند (`index.html`، `web.config`، پوشه‌های `wwwroot` و `Data`)، ابتدا آن‌ها را پاک کنید تا فایل‌های قدیمی باقی نمانند.
4. از بخش **.NET** در Plesk مطمئن شوید Application Pool روی **No Managed Code** است.
5. سایت را ری‌استارت کنید و آدرس را باز کنید.

> **مهم:** IIS برای اجرای برنامه به ماژول **ANCM (AspNetCoreModuleV2)** نیاز دارد. اگر این ماژول روی سرور نصب نباشد، IIS خطای **503** برمی‌گرداند. در آن صورت باید از پشتیبانی هاست بخواهید **ASP.NET Core Hosting Bundle** (نسخه ۸) را نصب کند.

## نکات فنی

- مسیرهای SPA با `MapFallbackToFile("index.html")` پشتیبانی می‌شوند؛ باز کردن مستقیم آدرس‌هایی مثل `/office/pool` هم درست کار می‌کند.
- دیتابیس SQLite در اولین اجرا در `Data/adliran.db` ساخته و با داده‌های نمونه پر می‌شود. برای شروع از صفر، پوشه‌ی `Data` را حذف کنید.
- کلید JWT در `appsettings.json` مقدار پیش‌فرض نمایشی دارد؛ قبل از استفاده‌ی واقعی آن را عوض کنید.
- حساب‌های نمونه:
  - شهروند: `09121234567` / `123456`
  - مدیر دفتر: `09120000000` / `123456`
