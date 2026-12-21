<div dir="rtl" lang="fa">

## نسخهٔ ۰.۹.۳۰

- پنجرهٔ تأیید تغییر زبان با تم فعال باز می‌شود. نام تم‌ها و دسته‌بندی روشن و تیره بلافاصله با زبان جدید هماهنگ می‌شوند.
- اتصال کل سیستم برای Xray و sing-box زمانی تأیید می‌شود که آزمون HTTPS از آداپتور همان نشست عبور کند.
- شناسایی آداپتور TAP در OpenVPN ۲.۷ اصلاح شده است.
- فایروال قطع اضطراری در نسخهٔ x86 روی ویندوز ۶۴ بیتی با PowerShell خود سیستم اجرا می‌شود.
- لغو اتصال بلافاصله وضعیت قطع شدن را نشان می‌دهد. انتظار برای آزاد شدن آداپتور به آداپتور همان نشست محدود شده است.
- تست پینگ سرور فعال روی همان اتصال انجام می‌شود و نتیجهٔ آن در فهرست و پنل اتصال یکسان است.
- پراکسی در تنظیمات پیش‌فرض برای پیدا کردن دامنهٔ سرور از DNS ویندوز استفاده می‌کند. تست‌های موازی پینگ از پورت‌های محلی جدا استفاده می‌کنند و در نسخهٔ x86 حداکثر هشت هسته همزمان اجرا می‌شوند. خطای اشغال پورت جداگانه نمایش داده می‌شود و تست HTTPS پس از بی‌پاسخ ماندن یک بار تکرار می‌شود.

</div>

<details>
<summary>English</summary>

## 0.9.30

- Use the active theme for the language confirmation dialog and refresh theme labels immediately when the language changes.
- Verify whole-system HTTPS traffic using the adapter created by the active Xray or sing-box session.
- Recognize the TAP adapter used by OpenVPN 2.7 after the tunnel initializes.
- Use native Windows PowerShell for the kill switch when the x86 app runs on 64-bit Windows.
- Show the disconnecting state immediately and wait only for the session's own adapter to release.
- Measure an active server through its live connection and display that measurement in the list and connection panel.
- Resolve named sing-box proxy endpoints through Windows DNS with the default resolver settings. Keep parallel ping listeners on separate local ports, limit the x86 build to eight simultaneous cores, identify binding failures specifically, and retry one missing HTTPS response.

</details>
