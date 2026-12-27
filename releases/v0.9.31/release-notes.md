<div dir="rtl" lang="fa">

## نسخهٔ ۰.۹.۳۱

- نام اشتراک در فهرست گروه‌ها و کارت مصرف دیده می‌شود. در تب «همه» کارت اشتراک یا کانفیگ نمایش داده نمی‌شود.
- به‌روزرسانی خودکار بر اساس زمان آخرین دریافت هر اشتراک انجام می‌شود. در صورت دسترسی نداشتن به لینک، نکسورا مسیرهای دیگر را امتحان می‌کند و علت خطا را جداگانه نشان می‌دهد.
- وضعیت حساب پیدا نشد، انقضای اشتراک و اتمام حجم از یکدیگر متمایز شده‌اند. اگر چند تست گروهی با فاصلهٔ زمانی پاسخ‌های کمی داشته باشند، برنامه پیشنهاد تازه‌سازی اشتراک می‌دهد.
- WireGuard از DNS ثبت‌شده در پروفایل استفاده می‌کند. نکسورا برای اتصال اول و تغییر حالت منتظر آماده‌شدن پورت و مسیر شبکه می‌ماند.
- کیل‌سوییچ در هر دو حالت پروکسی و کل سیستم به‌صورت پیش‌فرض فعال است و هنگام تلاش مجدد برای اتصال یا تعویض حالت حفظ می‌شود.
- نتیجهٔ پینگ گروهی به‌تدریج نمایش داده می‌شود و تلاش دوباره برای سرورهای بی‌پاسخ زمان محدود دارد.

</div>

<details>
<summary>English</summary>

## 0.9.31

- Show subscription names on source tabs and usage cards. The All view hides subscription cards and configuration rows.
- Refresh each subscription when its own interval expires. Try alternate routes for unreachable subscription URLs and distinguish account, quota, expiration, and network failures.
- Offer a subscription refresh after repeated group tests with few responsive configurations.
- Use DNS from imported WireGuard profiles and wait for listener and route readiness on first connection and mode changes.
- Enable the kill switch by default in proxy and whole-system modes and retain protection through reconnects and mode changes.
- Stream group ping results and bound retries for unresponsive configurations.

</details>
