"use strict";
const translations = { en: {
  "navFeatures": "Features",
  "navHow": "Getting started",
  "navWindows": "Windows",
  "navDownload": "Download",
  "eyebrow": "NEXORA FOR ANDROID & WINDOWS",
  "heroOne": "Your connection.",
  "heroTwo": "Your way.",
  "heroDescription": "Manage your configurations and subscriptions in one place. Choose a server and connect on Android or Windows.",
  "downloadAndroid": "Download for Android",
  "windowsHero": "Download for Windows",
  "heroProof": "Your servers. Your choice.\nOne simple home for every connection.",
  "androidHeroTag": "Your configurations. Your choice.",
  "protocolLabel": "One home for your configurations",
  "featureOverline": "SMALL DETAILS. A BETTER EXPERIENCE.",
  "featureTitle": "Everything you need.\nRight where you expect it.",
  "featureIntro": "From your first configuration to your next server. Make the everyday feel effortless.",
  "f1Title": "Every connection, together",
  "f1Body": "Paste many configurations into one automatic group. Browse large lists in pages, search, rename and keep favourites.",
  "f2Title": "Import it your way",
  "f2Body": "Import from clipboard, QR, file or a subscription. Multi-profile transfers stay together in one configuration group.",
  "f3Title": "Choose with a little more clarity",
  "f3Body": "Test response time through each configuration and see the result in milliseconds. Choose a reachable connection with a lower ping.",
  "f4Title": "Decide what goes where",
  "f4Body": "Choose direct routes for specific apps and domains, select your DNS, and optionally route Iranian destinations directly.",
  "f5Title": "More control over privacy",
  "f5Body": "Configurations stay on your device. Manage always-on VPN and blocking connections without VPN through Android’s own settings.",
  "privacyLink": "A few things before you start ↙",
  "syncTitle": "From phone to Windows.\nFrom Windows to phone.",
  "syncBody": "Transfer subscriptions and configurations you select with a QR code, Nexora link or file, even when your devices use different networks.",
  "syncNote": "Original subscription URLs stay intact. Offline receiving, preview before adding, and no change to your active connection. No cloud account required.",
  "syncTag1": "Selective and bidirectional",
  "syncTag2": "QR · Link · File",
  "syncTag3": "Built for Nexora",
  "howOverline": "START HERE",
  "howTitle": "Three steps to your next connection.",
  "s1Title": "Make yourself at home",
  "s1Body": "Download and open the APK. Allow installation from your browser or file manager if Android asks.",
  "s2Title": "Bring your configuration",
  "s2Body": "Get a valid subscription or configuration from your provider, then import it with your clipboard, a QR code, or a file.",
  "s3Title": "Connect your way",
  "s3Body": "Choose a server, tap the connection button, and approve Android’s VPN permission request.",
  "androidStoryTitle": "Your connection tools,\nin your hands.",
  "androidStoryIntro": "From adding a subscription to choosing a server, keep your everyday tools close.",
  "a222ImportTitle": "Add your configurations",
  "a222Import": "Import a subscription link, QR code or file, and preview its contents before adding.",
  "a222ControlTitle": "Find your server",
  "a222Control": "Search your server list, save favourites and check latency for one server or a group.",
  "a222RouteTitle": "Choose your route",
  "a222Route": "Choose apps outside the VPN, direct domains and your preferred DNS in settings.",
  "a222StyleTitle": "Your look. Your language.",
  "a222Style": "Choose from eleven themes and light or dark modes, with Persian and English, connection widgets and traffic statistics.",
  "a222SyncTitle": "Move between devices",
  "a222Sync": "Transfer selected configurations and subscription links with QR Sync between compatible versions.",
  "androidFilmTitle": "A closer look at Nexora",
  "winTitle": "Your connection.\nNow on your desktop.",
  "winIntro": "One home for configurations, subscriptions and connections. Make it yours with themes, HTTP ping testing, and QR, link or file transfers.",
  "winGet": "Download for Windows",
  "winWatch": "45 seconds with Nexora for Windows",
  "winQrTitle": "Take your configs with you",
  "winQrBody": "Move selected configurations, groups or subscriptions between compatible devices with a QR code, link or file. No shared network needed.",
  "winPingTitle": "Test ping",
  "winPingBody": "Test one server or a selection, see results immediately and cancel the queue. Choose lower-ping-first, name or server order.",
  "winThemeTitle": "Make it yours",
  "winThemeBody": "Multiple themes and six server layouts, with Persian and English interfaces. Server-name translation preserves links and email addresses.",
  "winBatchTitle": "Manual configurations, separate from subscriptions",
  "winBatchBody": "Import a single link or WireGuard/OpenVPN file. Manual configurations stay separate from online subscriptions, and WireGuard profiles are validated before saving.",
  "winUpdateTitle": "Small updates, inside Nexora",
  "winUpdateBody": "Upgrade to 0.9.25 is required for earlier versions. Compatible updates download verified changed files and preserve settings and configurations.",
  "winModeTitle": "Choose your connection mode",
  "winModeBody": "Use System Proxy or whole-system TUN, with DNS settings and routing rules for your connection.",
  "winStart": "FROM INSTALLATION TO CONNECTION",
  "winStep1": "Install the right version for your Windows PC.",
  "winStep2": "Import your configuration or subscription link.",
  "winStep3": "Select a server and press Connect.",
  "downloadOverline": "READY FOR YOUR NEXT CONNECTION",
  "downloadTitle": "Take Nexora with you.",
  "downloadIntro": "Download Nexora for Android and Windows.",
  "androidRelease": "Version 2.5.12",
  "androidDetails": "Android 7 and later",
  "androidArchitectures": "One APK for ARM64 and ARMv7",
  "directDownload": "Download for Android · APK",
  "githubDownload": "Get it on GitHub",
  "windowsReady": "Available · 0.9.25",
  "windowsDetails": "Windows 10 and 11",
  "windowsX64": "Download 64-bit",
  "windowsX86": "Download 32-bit",
  "faqOverline": "BEFORE YOUR FIRST CONNECTION",
  "faqTitle": "A few quick answers.",
  "q1": "What do I need to connect?",
  "a1": "Import a valid configuration or subscription link, choose a server and connect. Nexora does not include servers or a subscription.",
  "q2": "How do I update Nexora?",
  "a2": "On Android, use the in-app updater or the APK on this page and confirm installation. On Windows, update from inside the app.",
  "q3": "What does ping measure?",
  "a3": "Ping shows response time in milliseconds. A lower number means a faster response at that moment. The test depends on the protocol. OpenVPN TCP or ICMP checks only server reachability and does not verify the VPN tunnel.",
  "q4": "Which Windows version should I download?",
  "a4": "For Windows 10 and 11, choose the 64-bit or 32-bit download that matches your system.",
  "footer": "Your connection. Your way."
} };
const persian = {};
document.querySelectorAll("[data-i18n]").forEach(el => { persian[el.dataset.i18n] = el.innerHTML; });
function setLanguage(language) {
  const english = language === "en";
  document.documentElement.lang = english ? "en" : "fa";
  document.documentElement.dir = english ? "ltr" : "rtl";
  document.querySelectorAll("[data-i18n]").forEach((el) => {
    const key = el.dataset.i18n;
    if (english) {
      const value = translations.en[key];
      if (value !== undefined) {
        el.replaceChildren();
        String(value)
          .split("\n")
          .forEach((line, i) => {
            if (i) el.append(document.createElement("br"));
            el.append(document.createTextNode(line));
          });
      }
    } else {
      el.innerHTML = persian[key];
    }
  });
  const button = document.getElementById("language");
  button.querySelector("span").textContent = english ? "فارسی" : "English";
  button.setAttribute(
    "aria-label",
    english ? "تغییر زبان به فارسی" : "Switch to English",
  );
  document.querySelector('meta[name="description"]').content = english
    ? "Nexora Android 2.5.12 and Windows. Direct downloads, QR Sync, custom DNS, server ping checks and personal themes."
    : "نکسورا برای اندروید و ویندوز؛ مدیریت کانفیگ و اشتراک، انتقال با QR، تست پینگ و DNS دلخواه.";
  document.title = english
    ? "Nexora — Your connection. Your way."
    : "Nexora — اتصال، به سبک تو";
  try {
    localStorage.setItem("nexora-language", language);
  } catch (_) {}
}
document.getElementById("language").addEventListener("click", () => setLanguage(document.documentElement.lang === "fa" ? "en" : "fa"));
const queryLanguage = new URLSearchParams(location.search).get("lang");
let savedLanguage = null;
try {
  savedLanguage = localStorage.getItem("nexora-language");
} catch (_) {}
setLanguage(
  queryLanguage === "en" || queryLanguage === "fa"
    ? queryLanguage
    : savedLanguage === "en"
      ? "en"
      : "fa",
);
document.getElementById("year").textContent = new Date().getFullYear();
