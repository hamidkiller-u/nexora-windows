# نکسورا ویندوز ۰.۹.۱۹

رفع گیرکردن دانلود آپدیت در نسخه‌های قبلی. تنظیمات و کانفیگ‌ها هنگام ارتقا حفظ می‌شوند.

- بررسی خودکار نسخه هنگام اجرا و هر دو دقیقه هنگام بازبودن برنامه، اعلان ویندوز و پنجره بروزرسانی.
- آپدیت اجباری دانلود را خودکار شروع می‌کند؛ خروج از بروزرسانی به معنی بستن برنامه قدیمی است.
- انتشار این نسخه فقط بسته کوچک است؛ ستاپ اولیه ۰.۹.۱۸ باقی می‌ماند و سپس به ۰.۹.۱۹ ارتقا می‌یابد.

- لغو بروزرسانی اشتراک‌ها بدون پاک‌شدن لیست و نتایج پینگ موجود.
- یکسان‌سازی سنجش تأخیر لیست و اتصال؛ درخواست آماده‌سازی جدا از عدد نمایش‌داده‌شده.
- فرم ورود دستی و ویرایش مخصوص SSH، OpenVPN، DNSTT، TUIC و Hysteria2؛ پروفایل کامل OpenVPN و نام کاربری/رمز جدا.
- اتصال واقعی محلی و عبور HTTP برای TUIC و Hysteria2؛ این نتیجه به معنی تست سرور اینترنتی کاربر نیست.
- ۵۱۲ بررسی رگرسیون در هر معماری x64 و x86. اتصال واقعی SSH، OpenVPN و DNSTT در این نوبت تأیید نشده است.

- مهلت جداگانه برای دریافت پاسخ و توقف دریافت بدنهٔ فایل؛ حداکثر سه تلاش به‌جای انتظار بی‌پایان.
- ادامهٔ دانلود از آخرین بایت و بررسی محدوده، اندازه و SHA-256 کامل؛ اگر سرور ادامهٔ دانلود را نپذیرد، فایل از ابتدا دریافت می‌شود.
- دکمهٔ لغو هنگام دانلود و پیام روشن هنگام تلاش مجدد و بررسی فایل.
- دریافت بسته‌های کوچک در سایت با محدوده‌های مشخص و بررسی هش پیش از ارسال، برای کمک به آپدیتر نسخه‌های قدیمی.

دانلود همان بستهٔ متوقف‌شدهٔ ۰.۹.۱۵ به ۰.۹.۱۸ پس از اصلاح سایت، در مسیر مستقیم و پروکسی فعال با اندازه و هش صحیح موفق بود. تست‌های توقف پس از هدر، ادامهٔ دانلود، رد محدودهٔ اشتباه، فایل ناقص، لغو، شکست دائمی و هش نامعتبر اجرا شدند. این بررسی‌ها تضمین دسترسی در همهٔ شبکه‌ها نیستند.

---

# Nexora Windows 0.9.19

Fix stalled in-app update downloads while retaining saved settings and configurations.

- Bound response-header waits and stalled response bodies; stop after at most three transfer attempts.
- Resume at the last received byte and validate ranges, length and the complete SHA-256 digest. Restart safely when a server ignores Range.
- Add a visible download Cancel button and separate retry/verification status messages.
- Serve small update packages through bounded upstream ranges with digest verification, including downloads requested by older clients.

The previously stalled 0.9.15-to-0.9.18 package downloaded successfully over the current direct and proxy routes after the website correction. Tests cover stalled headers and bodies, resume, incorrect ranges, truncation, cancellation, persistent failure and digest rejection. Network availability can still vary.
