## نسخهٔ ۰.۹.۲۷

- اجرای همزمان تست واقعی کانفیگ‌ها با حداکثر ۱۶ تست موازی، نمایش فوری هر نتیجه و زمان محدود برای سرورهای بی‌پاسخ.
- اندازه‌گیری پاسخ HTTPS از مسیر خود کانفیگ؛ پاسخ صرفاً میزبان اوپن‌وی‌پی‌ان همچنان با برچسب جدا مشخص است.
- انتقال فوری سرور ناموفق یا بدون پینگ به انتهای ترتیب پینگ، با حفظ انتخاب‌های کاربر و امکان لغو همه تست‌ها.
- نمایش پروتکل‌های واقعی اشتراک یا گروه، از جمله وایرگارد، و کشورهایی که در کانفیگ‌ها مشخص شده‌اند.
- استفاده دوباره از اولین شماره خالی پس از حذف اشتراک؛ جلوگیری از شماره یا لینک تکراری در اضافه‌کردن همزمان و انتقال گروهی.
- بروزرسانی اجباری با حفظ تنظیمات و اشتراک‌ها.

<details>
<summary>English</summary>

## 0.9.27 — 2026-12-16

- Run up to sixteen isolated configuration probes concurrently and publish each completed response immediately, with bounded timeouts and cancellation.
- Measure real HTTPS responses through each configuration, including its initial handshake. OpenVPN host-only checks remain explicitly labelled.
- Rank failed or unanswered configurations below untested servers in ping order without losing selection.
- Show actual subscription/group protocols, including WireGuard, and countries declared by its configurations.
- Reuse the first available subscription number after deletion and allocate names and duplicate checks atomically for concurrent imports and transfers.
- Require the update while preserving saved settings and subscriptions.

</details>
