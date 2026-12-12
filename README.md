# DZ STREAM BOOST

![Preview](docs/assets/preview-dashboard.png)

> لقطات المعاينة أعلاه رسوم توضيحية للتصميم (PREVIEW) — الواجهة الحقيقية تعمل بالعربية RTL والإنجليزية والفرنسية.
> Preview images are design mockups labeled PREVIEW — the real UI ships in Arabic (RTL), English, and French.

## العربية

**DZ STREAM BOOST** برنامج Windows 10 و11 مجاني ومفتوح المصدر لتحسين أداء الألعاب والبث المباشر، بواجهة داكنة زجاجية متوهجة، بالعربية (RTL) والإنجليزية والفرنسية.

### المميزات
- **وضع بسيط ووضع متقدم**، و6 ملفات تحسين جاهزة: Gaming، Streaming، Gaming + Streaming، Daily، Privacy، Lite.
- تعديلات حقيقية مقروءة من النظام (سجل/خدمات/خطط طاقة) — لا أرقام وهمية ولا وعود كاذبة.
- **نقطة استعادة + نسخة احتياطية تلقائيًا وإلزاميًا قبل أي تطبيق، دون إمكانية تخطي.** عند الفشل يتوقف البرنامج ويشرح السبب دون تغيير أي شيء.
- التعديلات الخطيرة ظاهرة في الوضع المتقدم فقط مع تحذير واضح، ولا تدخل في أي ملف جاهز أبدًا.
- قياس FPS حقيقي عبر ETW، قياس قبل/بعد، منظّف RAM حقيقي مقاس قبل/بعد.
- تثبيت تطبيقات الألعاب والبث عبر winget، إصلاحات (SFC/DISM/Windows Update…)، أدوات شبكة (DNS/ping/HOSTS)، إدارة بدء التشغيل والخدمات.
- ملفات لكل لعبة تُطبَّق وتُلغى تلقائيًا، وضع جلسة بث (Stream Session)، وضع الأجهزة الضعيفة (Low-End)، معالج ويندوز جديد.
- تصدير/استيراد JSON وواجهة سطر أوامر (النسخ الاحتياطي إلزامي دائمًا).
- مشغّل سكربتات يعرض المحتوى وبصمة SHA-256 قبل التشغيل، بصلاحية مسؤول فقط، مع نسخة احتياطية وسجل كامل.
- **لا جمع بيانات إطلاقًا.** تقارير الأعطال محلية واختيارية ويراجعها المستخدم قبل أي مشاركة.
- النشر على GitHub فقط: مثبّت + نسخة محمولة.

### البناء
```powershell
dotnet build DZStreamBoost.sln -c Release
dotnet test DZStreamBoost.sln -c Release
dotnet publish src/DZStreamBoost.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### الأمان
اقرأ [docs/SAFETY.md](docs/SAFETY.md) و[docs/PRIVACY.md](docs/PRIVACY.md) و[docs/TWEAKS.md](docs/TWEAKS.md).
لا تفعيل مقرصن، لا تعطيل أعمى لـ HPET/IPv6، لا TrustedInstaller، لا تجاوز صامت للنسخ الاحتياطي.

### الشكر والتراخيص
استُلهمت الفكرة من مشاريع مفتوحة المصدر مع إعادة تنفيذ أصلية: hellzerg/optimizer (MIT)، Greedeks/GTweak، fps-boost-games-optimizer، ChrisTitusTech/winutil (MIT).
البرنامج مرخّص تحت **GPL-3.0** — انظر [LICENSE](LICENSE).

---

## English

**DZ STREAM BOOST** is a free, open-source Windows 10/11 optimizer for gaming and live streaming, with a dark glass glowing UI in Arabic (RTL), English, and French.

### Features
- **Simple + Advanced modes** and 6 profiles: Gaming, Streaming, Gaming + Streaming, Daily, Privacy, Lite.
- Real tweaks read back from the system (registry/services/power schemes) — no fake numbers, no false promises.
- **Mandatory automatic restore point + backup before ANY apply, with no skip.** On failure it stops and explains, changing nothing.
- Dangerous tweaks are visible in Advanced mode only, with clear warnings, and are never included in profiles.
- Real FPS measurement via ETW, before/after report, real measured RAM cleaner.
- winget app installs for gaming/streaming, Fixes (SFC/DISM/Windows Update…), network tools (DNS/ping/HOSTS), startup & service management.
- Per-game profiles with auto-revert, Stream Session mode, Low-End mode, fresh-Windows wizard.
- JSON export/import + CLI (backup always mandatory).
- Script runner showing content + SHA-256 before running, admin-only, with mandatory backup and full log.
- **No data collection at all.** Crash reports are local, optional, and reviewed by you before any sharing.
- GitHub-only distribution: installer + portable.

### Build
```powershell
dotnet build DZStreamBoost.sln -c Release
dotnet test DZStreamBoost.sln -c Release
dotnet publish src/DZStreamBoost.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### Safety
See [docs/SAFETY.md](docs/SAFETY.md), [docs/PRIVACY.md](docs/PRIVACY.md), and [docs/TWEAKS.md](docs/TWEAKS.md).
No pirated activation, no blind HPET/IPv6 disabling, no TrustedInstaller, no silent backup bypass.

### Credits & license
Inspired by open-source projects, reimplemented originally: hellzerg/optimizer (MIT), Greedeks/GTweak, fps-boost-games-optimizer, ChrisTitusTech/winutil (MIT).
Licensed under **GPL-3.0** — see [LICENSE](LICENSE).

Version: 1.0.0-beta.1 (full Beta; 1.0 stable after real-world testing).
