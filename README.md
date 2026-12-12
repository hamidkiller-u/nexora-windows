> Windows 0.9.23: full installers and verified in-app updates, with bundled OpenVPN prerequisites.

<div dir="rtl">

# نکسورا برای ویندوز

مدیریت کانفیگ و اشتراک، تست پینگ و اتصال با ظاهر دلخواه. **نسخهٔ ۰.۹.۲۳** برای ویندوز ۱۰ و ۱۱، در دو معماری ۶۴ و ۳۲ بیتی.

[دانلود از سایت](https://hamidgogoli.ir/?lang=fa#windows-download) · [انتشارها](https://github.com/hamidkiller-u/nexora-windows/releases) · [English](#english)

## دانلود

| سیستم شما | فایل نصب |
|---|---|
| ویندوز ۶۴ بیتی، مناسب بیشتر کامپیوترها | [دانلود x64](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.23/Nexora-Setup-0.9.23-x64.exe) |
| ویندوز ۳۲ بیتی | [دانلود x86](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.23/Nexora-Setup-0.9.23-x86.exe) |

[دریافت سورس همین نسخه](https://github.com/hamidkiller-u/nexora-windows/archive/refs/tags/v0.9.23.zip). پیش‌نیاز دات‌نت همراه نصب‌کننده است.

## قابلیت‌ها

- **ورود کانفیگ و اشتراک:** لینک تکی، فایل WireGuard و OpenVPN و فرمت‌های پشتیبانی‌شدهٔ Clash، sing-box و Xray؛ کانفیگ دستی از اشتراک اینترنتی جدا می‌ماند.
- **پینگ و ترتیب نمایش:** تست تکی یا گروهی، نمایش نتیجهٔ هر سرور هنگام پایان، لغو صف و مرتب‌سازی بر اساس پینگ، نام یا ترتیب سرورها. پینگ کمتر پیش‌فرض بالاتر است.
- **حفظ اتصال:** انتخاب سرور، اتصال فعلی را قطع نمی‌کند؛ اتصال مجدد از کانفیگ ذخیره‌شده استفاده می‌کند.
- **حالت اتصال:** پروکسی سیستم یا تونل برای کل سیستم، همراه با تنظیمات دی‌ان‌اس و مسیر.
- **انتقال:** جابه‌جایی کانفیگ‌ها، گروه‌ها یا لینک اصلی اشتراک با کد QR، لینک یا فایل بین کلاینت‌های سازگار؛ بدون نیاز به شبکهٔ مشترک.
- **ظاهر و زبان:** تم‌های متنوع، شش چیدمان سرور و رابط فارسی و انگلیسی. ترجمهٔ نام‌ها، ایمیل و لینک را تغییر نمی‌دهد.
- **اطلاعات اشتراک و آی‌پی:** نمایش نام واقعی اشتراک، مصرف و انقضا در صورت ارائهٔ سرویس‌دهنده؛ حفظ آخرین آی‌پی تأییدشده هنگام خطای موقت.
- **آپدیت داخل برنامه:** بسته‌های بررسی‌شده با SHA-256، حفظ تنظیمات و کانفیگ‌ها و دریافت فایل‌های تغییرکرده برای نسخه‌های سازگار. ارتقا به این نسخه برای نسخه‌های قبلی اجباری است.

![رابط نکسورا با داده‌های نمایشی](docs/assets/windows-ocean.png)

## شروع استفاده

۱. نصب‌کنندهٔ مناسب ویندوزت را اجرا کن. ۲. کانفیگ یا اشتراک خودت را وارد کن. ۳. سرور را انتخاب کن و «اتصال» را بزن.

نکسورا کلاینت است و اشتراک یا سرور شخصی همراه ندارد. فایل WireGuard باید یک Interface و یک Peer داشته باشد؛ چند Peer و اسکریپت‌های مسیریابی پشتیبانی نمی‌شوند. نصب نکسورا، OpenVPN Community و درایور TAP را هم آماده می‌کند؛ نسخه‌های بروزشده در اولین اتصال OpenVPN این وابستگی را نصب می‌کنند. اتصال OpenVPN در حالت تونل کل سیستم انجام می‌شود.

[پروتکل‌ها](docs/PROTOCOLS.md) · [تغییرات](CHANGELOG.md) · [راهنمای ساخت](docs/BUILD.md) · [گزارش مشکل](https://github.com/hamidkiller-u/nexora-windows/issues/new) · [تماشای معرفی](https://hamidgogoli.ir/?lang=fa#windows)

مالک پروژه هنوز مجوز استفاده از سورس را انتخاب نکرده است. اجزای شخص ثالث مجوزهای خود را دارند؛ [اطلاعیه‌ها](THIRD_PARTY_NOTICES.md).

</div>

---

<a id="english"></a>
<div dir="ltr">

# Nexora for Windows

Manage configurations and subscriptions, test ping and connect with your preferred appearance. **Version 0.9.23** supports Windows 10 and 11 on x64 and x86.

[Download from the website](https://hamidgogoli.ir/?lang=en#windows-download) · [Releases](https://github.com/hamidkiller-u/nexora-windows/releases) · [فارسی](#نکسورا-برای-ویندوز)

## Download

| Windows PC | Installer |
|---|---|
| 64-bit Windows — most PCs | [Download x64](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.23/Nexora-Setup-0.9.23-x64.exe) |
| 32-bit Windows | [Download x86](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.23/Nexora-Setup-0.9.23-x86.exe) |

[Download the source for this version](https://github.com/hamidkiller-u/nexora-windows/archive/refs/tags/v0.9.23.zip). The .NET desktop runtime is bundled with setup.

## Features

- **Configuration and subscription imports:** individual links, WireGuard and OpenVPN profiles, and supported Clash, sing-box and Xray formats. Manual configurations stay separate from online subscriptions.
- **Ping and display order:** test one server or a selected group, see each result immediately, cancel the queue and sort by ping, name or server order. Lower ping comes first by default.
- **Connection continuity:** browsing another server preserves the active tunnel; reconnect uses the saved configuration.
- **Connection modes:** System Proxy or whole-system TUN, with DNS and routing settings.
- **Transfers:** move selected configurations, groups or original subscription links with a QR code, link or file between compatible clients. No shared network is required.
- **Appearance and languages:** multiple themes, six server layouts, Persian and English interfaces. Server-name translation preserves email addresses and links.
- **Subscription and IP details:** provider titles, usage and expiry when supplied; the last confirmed IP stays visible during temporary lookup failures.
- **In-app updates:** SHA-256 verification, retained settings and configurations, and changed-file packages for compatible versions. This release is mandatory for earlier versions.

## Get started

1. Run the installer for your Windows architecture.
2. Import your configuration or subscription.
3. Select a server and press Connect.

Nexora is a client and includes no personal subscription or VPN service. WireGuard profiles support one Interface and one Peer; multiple peers and routing scripts are not supported. Nexora setup includes and installs the verified OpenVPN Community client and TAP driver. Existing installations prepare them on the first OpenVPN connection. OpenVPN operates in whole-system TUN mode.

[Protocol details](docs/PROTOCOLS.md) · [Changes](CHANGELOG.md) · [Build guide](docs/BUILD.md) · [Report an issue](https://github.com/hamidkiller-u/nexora-windows/issues/new) · [Watch the introduction](https://hamidgogoli.ir/?lang=en#windows)

The owner has not selected a source-code licence. Third-party components retain their own licences; see [notices](THIRD_PARTY_NOTICES.md).

</div>
