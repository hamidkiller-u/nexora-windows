"use strict";
const translations = {
  en: {
    androidPlatformTitle: "Android version",
    androidUpdateNote: "Structured profile editing without disconnecting, a recycled fast server list, and right-side country flags. Builds206 and207 update in-app with a small changes package.",
    teaserTitle: "Nexora in 30 seconds",
    teaserBody: "QR Sync, server ping, app routing and themes. See Nexora Android in action.",
    navFeatures: "Features",
    navHow: "Getting started",
    navDownload: "Download",
    eyebrow: "NEXORA FOR ANDROID & WINDOWS",
    heroOne: "Your connection.",
    heroTwo: "Your way.",
    heroDescription:
      "Manage your connections with Nexora. On your phone today, and soon on your desktop. Add your configuration, choose a server, and connect with one tap.",
    downloadAndroid: "Download for Android",
    windowsHero: "Windows · Coming soon",
    githubDownload: "Download Android from GitHub ↗",
    releaseNote: "Version 2.5.1 · Android 7+ · ARM",
    heroProof:
      "Your servers. Your choice.\nOne simple home for every connection.",
    tagControl: "Control in one tap",
    phoneMode: "VPN mode",
    phoneSub: "My subscription",
    phoneServers: "24 servers · Just now",
    phoneDays: "22 days left",
    phoneConnect: "Tap to connect",
    phonePrivate: "A private connection, one tap away",
    phoneActive: "Selected server",
    tagSimple: "Just you and your connection",
    tagSimpleSub: "Considered. Clear. Simple.",
    previewCaption: "Interface preview · Illustrative data",
    protocolLabel: "One home for your configurations",
    featureOverline: "SMALL DETAILS. A BETTER EXPERIENCE.",
    featureTitle: "Everything you need.\nRight where you expect it.",
    featureIntro:
      "From your first configuration to your next server. Make the everyday feel effortless.",
    f1Title: "Every connection, together",
    f1Body:
      "Paste many configurations into one automatic group. Browse large lists in pages, search, rename and keep favourites.",
    f2Title: "Import it your way",
    f2Body:
      "Import from clipboard, QR, file or a subscription. Multi-profile transfers stay together in one configuration group.",
    f3Title: "Choose with a little more clarity",
    f3Body:
      "Test response time through each configuration and see the result in milliseconds. Choose a reachable connection with a lower ping.",
    f4Title: "Decide what goes where",
    f4Body:
      "Choose direct routes for specific apps and domains, select your DNS, and optionally route Iranian destinations directly.",
    f5Title: "More control over privacy",
    f5Body:
      "Configurations stay on your device. Manage always-on VPN and blocking connections without VPN through Android’s own settings.",
    privacyLink: "A few things before you start ↙",
    howOverline: "START HERE",
    howTitle: "Three steps to your next connection.",
    s1Title: "Make yourself at home",
    s1Body:
      "Download the Android APK and allow your browser or file manager to install the application.",
    s2Title: "Bring your configuration",
    s2Body:
      "Get a valid subscription or configuration from your provider, then import it with your clipboard, a QR code, or a file.",
    s3Title: "Connect your way",
    s3Body:
      "Choose a server, tap the connection button, and approve Android’s VPN permission request.",
    downloadOverline: "READY FOR YOUR NEXT CONNECTION",
    downloadTitle: "Take Nexora with you.",
    downloadIntro: "Android for now. A Windows version is in the works.",
    androidRelease: "Version 2.5.1",
    androidDetails:
      "Version 2.5.1 · Android 7 or newer\nARM64 & ARMv7 · APK package",
    directDownload: "Download APK directly",
    androidInstallNote:
      "One APK for ARM64 and ARMv7. Confirm installation with Android.",
    comingSoon: "Coming soon",
    windowsDetails:
      "The same Nexora, on your desktop.\nThe Windows version is in development.",
    windowsPreparing: "In the works",
    windowsNote: "The download will appear here when the release is ready.",
    faqOverline: "BEFORE YOUR FIRST CONNECTION",
    faqTitle: "A few quick answers.",
    q1: "Does Nexora include VPN servers?",
    a1: "Nexora is a connection management client. It does not include ready-made servers or sell subscriptions. You will need a valid configuration or subscription link from your own provider.",
    q2: "Can I update my old installation directly?",
    a2: "Builds203 and later share the signing certificate. Builds206,207,208 and209 must update to210 using an exact changes package. Verified downloads are reused. Android may still require installation or scan confirmation; unattended installation is not guaranteed.",
    q3: "What does the latency number actually measure?",
    a3: "Ping the list concurrently, then try successful endpoints in ascending latency order. Failed connection checks move to the next candidate. UDP-only configurations require a real connection check; TCP ping alone does not prove internet access.",
    q4: "Are other platforms on the way?",
    a4: "The Android download is available on this page for now. A Windows version is being prepared and will be added here when it is ready.",
    syncTitle: "From phone to Windows.\nFrom Windows to phone.",
    syncBody:
      "Transfer subscriptions and configurations you select with a QR code, Nexora link or file, even when your devices use different networks.",
    syncNote:
      "Original subscription URLs stay intact. Offline receiving, preview before adding, and no change to your active connection. No cloud account required.",
    syncTag1: "Selective and bidirectional",
    syncTag2: "QR · Link · File",
    syncTag3: "Built for Nexora",
    footer: "Your connection. Your way.",
  },
};
Object.assign(translations.en, {
  "windowsVersion": "NEXORA FOR WINDOWS / 0.9.25",
  "windowsSource": "Download Windows source",
  "winBatchTitle": "Manual configurations, separate from subscriptions",
  "winBatchBody": "Import a single link or WireGuard/OpenVPN file. Manual configurations stay separate from online subscriptions, and WireGuard profiles are validated before saving.",
  "winUpdateTitle": "Small updates, inside Nexora",
  "winUpdateBody": "Upgrade to 0.9.25 is required for earlier versions. Compatible updates download verified changed files and preserve settings and configurations.",
  "navWindows": "Windows",
  "windowsHero": "Download for Windows",
  "downloadIntro": "Download Nexora for Android and Windows.",
  "heroDescription": "Your configurations and subscriptions, in one place. Choose a server and connect your way — on your phone, and now on Windows.",
  "q4": "Is the Windows version available?",
  "a4": "Yes. Nexora for Windows 0.9.25 is available for Windows 10 and 11, with separate 64-bit and 32-bit installers.",
  "windowsReady": "Available · 0.9.25",
  "windowsDetails": "Windows 10 and 11",
  "windowsX64": "Download 64-bit",
  "windowsX86": "Download 32-bit",
  "windowsGithub": "Features and guide on GitHub ↗",
  "windowsNote": "Choose 64-bit for most PCs. Run the EXE and follow the installation steps.",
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
  "winModeTitle": "Choose your connection mode",
  "winModeBody": "Use System Proxy or whole-system TUN, with DNS settings and routing rules for your connection.",
  "winStart": "FROM INSTALLATION TO CONNECTION",
  "winStep1": "Install the right version for your Windows PC.",
  "winStep2": "Import your configuration or subscription link.",
  "winStep3": "Select a server and press Connect."
});
const persian = {};
document.querySelectorAll("[data-i18n]").forEach((el) => {
  persian[el.dataset.i18n] = el.innerHTML;
});
Object.assign(translations.en, {"androidFeatureTitle": "See the features inside the app", "androidFeatureIntro": "Actual Android screens with demo data. Bring your own valid configurations and servers.", "afImportTitle": "Preview subscriptions and files", "afImport": "Import links, QR, WireGuard/OpenVPN files and mixed protocol sources. Preview and confirm before adding.", "afManageTitle": "Manage and edit profiles", "afManage": "Search, favourites, groups and individual or batch latency checks. Edit without interrupting the current connection.", "afEngineTitle": "Built-in engines", "afEngine": "Built-in WireGuard, OpenVPN, SSH, TUIC and AnyTLS, alongside Xray and DNSTT. No separate VPN client installation.", "afRouteTitle": "Apps and custom DNS", "afRoute": "Exclude selected apps from VPN and configure DNS or direct domains for the next connection.", "afSyncTitle": "QR Sync and subscription info", "afSync": "Transfer selected items between compatible clients. View provider quota and expiry when supplied.", "afStyleTitle": "Eleven themes and connection controls", "afStyle": "Persian and English, light and dark. Connect with a widget or notification and view traffic counters.",    "androidRelease": "Version 2.5.12 · build213", "androidDetails": "Version 2.5.12 · Android 7 or newer\nARM64 & ARMv7 · complete APK", "androidUpdateNote": "Subscription/file preview, built-in WireGuard/OpenVPN/SSH, QR Sync, complete editing, widget controls and eleven themes. Version 2.5.12 / build213.", "releaseNote": "Version 2.5.12 · Android 7+ · ARM", "teaserTitle": "Real Nexora features", "teaserBody": "Actual interface: import, editing, QR Sync, app routing, DNS and themes. 50 seconds with labelled demo data.", "a2": "Compatible builds use an exact verified changes package; otherwise download the complete APK. Android may require installation confirmation. The release uses the same signing certificate as previous versions."});

Object.assign(translations.en, {"windowsDetails": "Windows 10 and 11", "q1": "What do I need to connect?", "a1": "Import a valid configuration or subscription link, choose a server and connect. Nexora does not include servers or a subscription.", "q2": "How do I update Nexora?", "a2": "On Windows, Nexora checks at startup and every two minutes while open. Updating to 0.9.25 is required. On Android, use the in-app updater or the APK in the download section; Android may ask you to confirm installation.", "q3": "What does ping measure?", "a3": "Ping shows response time in milliseconds. A lower number means a faster response at that moment. The test depends on the protocol. OpenVPN TCP or ICMP checks only server reachability and does not verify the VPN tunnel.", "q4": "Which Windows version should I download?", "a4": "For Windows 10 and 11, choose the 64-bit or 32-bit download that matches your system."});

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
    : "نکسورا برای اندروید و ویندوز؛ دانلود ویندوز ۰.۹.۲۵ در نسخه‌های ۳۲ و ۶۴ بیتی و تماشای تیزر معرفی.";
  document.title = english
    ? "Nexora — Your connection. Your way."
    : "Nexora — اتصال، به سبک تو";
  try {
    localStorage.setItem("nexora-language", language);
  } catch (_) {}
}
document
  .getElementById("language")
  .addEventListener("click", () =>
    setLanguage(document.documentElement.lang === "fa" ? "en" : "fa"),
  );
Object.assign(translations.en, {
  androidRelease: "Ready to download · 2.5.12",
  androidDetails: "Android 7 and later",
  androidArchitectures: "One APK for ARM64 / ARMv8 and ARMv7",
  directDownload: "Download for Android · APK",
  githubDownload: "Get it on GitHub"
});

Object.assign(translations.en, {"androidHeroTag": "Your configurations. Your choice.", "androidFilmTitle": "Connection, in motion.", "androidFilmBody": "A closer look at Nexora. Your configurations, QR, app routing and personal style.", "androidStoryTitle": "Small on your phone.\nBig on possibilities.", "androidStoryIntro": "From your first configuration to your next server. Your connection tools, in one familiar place.", "a222ImportTitle": "Every way in. One home.", "a222Import": "Preview and import links, subscriptions, QR codes and files. Keep your configurations organised and close.", "a222ControlTitle": "The choice is yours.", "a222Control": "Search, favourites, individual and batch ping checks, country names and real subscription titles. Find your servers faster.", "a222RouteTitle": "Make your own route.", "a222Route": "Apps outside the VPN, direct domains and your choice of DNS. More control over your next connection.", "a222StyleTitle": "Your colours. Your language.", "a222Style": "Eleven themes, light and dark modes, Persian and English, connection widgets and traffic statistics.", "a222SyncTitle": "Take your configurations along.", "a222Sync": "Share selected configurations and subscription links with QR Sync between compatible versions.", "a222NewTitle": "Familiar Nexora. A smoother flow.", "a222New": "Better country and subscription names, instant server lists, and DNS through the internal TCP proxy. Small updates retain the app signature; Android confirms installation.", "androidRelease": "Ready to download · 2.5.12", "releaseNote": "Version 2.5.12 · Android 7+ · ARM64 / ARMv7", "androidSource222": "Download Android source ↗"});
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
