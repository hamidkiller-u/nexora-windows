# نکسورا ویندوز ۰.۹.۱۸

این نسخه برای ارتقای نسخه‌های قبلی اجباری است. تنظیمات و کانفیگ‌ها هنگام آپدیت حفظ می‌شوند.

- اصلاح رتبه‌بندی پینگ تکی و گروهی؛ پینگ کمتر در بالا و انتخاب ترتیب نام یا سرور با کاربر.
- اصلاح ورود فایل WireGuard و جدا ماندن تک‌کانفیگ از اشتراک، اعتبارسنجی کلید و آدرس و حفظ keepalive و IPv6.
- اصلاح نام اشتراک، صف تست، اتصال مجدد و نمایش آی‌پی هنگام خطای موقت.
- اصلاح ترجمهٔ نام‌ها با حفظ ایمیل و لینک؛ کاهش تکرار توضیحات و cache محدود برای ترجمهٔ تکراری.
- اعتبارسنجی قبل از ذخیرهٔ ویرایش و بارگذاری فوری کانفیگ ویرایش‌شده.
- آماده‌سازی فایل‌ها پیش از جایگزینی نسخهٔ نصب‌شده و بازگردانی در صورت شکست فعال‌سازی.

نسخهٔ نهایی در بررسی محلی ۴۹۶ تست regression و ۹۸۳ بررسی ممیزی را گذراند. تست‌های TLS محلی VLESS، VMess و Trojan با sing-box و Xray موفق بودند. پیکربندی WireGuard، Shadowsocks، Hysteria2، TUIC و transportهای منتخب با هستهٔ همراه اعتبارسنجی شد. این آزمون‌ها تضمین دسترسی به همهٔ سرویس‌دهنده‌های اینترنتی نیستند.

WireGuard چند Peer و اسکریپت‌های مسیر پشتیبانی نمی‌شوند. OpenVPN به پیش‌نیاز جداگانه و حالت TUN نیاز دارد. اجرای کل کلاینت روی ویندوز ۳۲ بیتی واقعی انجام نشده؛ بستهٔ x86 از نظر ساخت، معماری، محتوا و جایگزینی فایل‌ها بررسی شده است.

---

# Nexora Windows 0.9.18

This release is mandatory for earlier clients. Updates preserve saved settings and configurations.

- Correct single and bulk ping ranking, with lower latency first and explicit name/server ordering.
- Validate WireGuard profiles and preserve keepalive and IPv6; keep manual configurations separate from subscriptions.
- Correct subscription titles, queued tests, reconnects and IP display during temporary lookup failures.
- Preserve email addresses and links during translation, reduce repeated hints and cache repeated translations within a bounded cache.
- Validate edits before saving and reload the updated configuration immediately.
- Prepare files before replacing an installed application and restore the previous folder if activation fails.

Local validation passed 496 regression checks and 983 audit checks. Real loopback VLESS, VMess and Trojan TLS/HTTP tests passed with both cores. Selected WireGuard, Shadowsocks, Hysteria2, TUIC and transport configurations passed the bundled cores' validation. These tests do not guarantee public provider availability.

Multi-peer WireGuard profiles and routing scripts are unsupported. OpenVPN requires a separate client and TUN mode. Full runtime testing on a real 32-bit Windows installation was not performed; the x86 build, architecture, payload and folder replacement were verified.
