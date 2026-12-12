# DZ STREAM BOOST

![Preview](docs/assets/preview-dashboard.png)

> لقطات المعاينة أعلاه رسوم توضيحية للتصميم (PREVIEW) — الواجهة الحقيقية تعمل بالعربية RTL والإنجليزية والفرنسية.
> Preview images are design mockups labeled PREVIEW — the real UI ships in Arabic (RTL), English, and French.

## العربية

**DZ STREAM BOOST** برنامج Windows 10 و11 مجاني ومفتوح المصدر لتحسين أداء الألعاب والبث المباشر، بواجهة داكنة زجاجية متوهجة، بالعربية (RTL) والإنجليزية والفرنسية.

### التوافق والتشغيل
- يستهدف التطبيق Windows 10 إصدار 1607 (Build 14393) وما بعده، وجميع إصدارات Windows 11 المدعومة من .NET 8، مع ضرورة اختبار وظائف كل تعديل على إصدار النظام نفسه. لا يمكن ضمان دعم Windows 10 1507/1511 أو أنظمة Windows الأقدم.
- تم إعداد CI لبناء حزم Portable مستقلة ذاتياً لمعالجات x64 وx86 وARM64؛ بعد نجاح البناء لا يحتاج المستخدم إلى تثبيت .NET أو تشغيل مُثبّت، بل يفك ضغط الحزمة ويشغّل `DZStreamBoost.exe` مباشرة.
- صلاحيات المسؤول تُطلب فقط عند تنفيذ عمليات تحتاجها، وليس عند فتح البرنامج أو فحص الجهاز.

### المميزات
- **وضع بسيط ووضع متقدم**، و6 ملفات تحسين جاهزة: Gaming، Streaming، Gaming + Streaming، Daily، Privacy، Lite.
- تعديلات حقيقية مقروءة من النظام (سجل/خدمات/خطط طاقة) — لا أرقام وهمية ولا وعود كاذبة.
- سجل عمليات محلي يعرض نجاح وفشل العمليات ونتائج التحقق، مع فتح مجلد السجلات وتصديرها.
- **نقطة استعادة + نسخة احتياطية تلقائيًا وإلزاميًا قبل أي تطبيق، دون إمكانية تخطي.** كل عمليات التعديل تتطلب تشغيل البرنامج كمسؤول حالياً بسبب شرط نقطة الاستعادة. عند فشل التجهيز يتوقف البرنامج قبل التغيير.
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

### Compatibility & portable use
- Targets Windows 10 version 1607 (Build 14393) and later, plus Windows 11 versions supported by .NET 8. Individual tweaks still require per-build validation. Windows 10 1507/1511 and older Windows releases are not claimed as supported.
- CI is configured to build self-contained portable packages for x64, x86, and ARM64. Once a Windows CI run succeeds, users will not need to install .NET or run setup: extract the archive and launch `DZStreamBoost.exe`.
- Administrator elevation is requested only for actions that require it, not for launching the app or inspecting the PC.

### Features
- **Simple + Advanced modes** and 6 profiles: Gaming, Streaming, Gaming + Streaming, Daily, Privacy, Lite.
- Real tweaks read back from the system (registry/services/power schemes) — no fake numbers, no false promises.
- Local operation history records per-operation success/failure and verification results, with log-folder access and export.
- **Mandatory automatic restore point + backup before ANY apply, with no skip.** All change operations currently require administrator launch because of the restore-point contract. If preparation fails, the app stops before changing settings.
- Dangerous tweaks are visible in Advanced mode only, with clear warnings, and are never included in profiles.
- Real FPS measurement via ETW, before/after report, real measured RAM cleaner.
- winget app installs for gaming/streaming, Fixes (SFC/DISM/Windows Update…), network tools (DNS/ping/HOSTS), startup & service management.
- Per-game profiles with auto-revert, Stream Session mode, Low-End mode, fresh-Windows wizard.
- JSON export/import + CLI (backup always mandatory).
- Script runner showing content + SHA-256 before running, admin-only, with mandatory backup and full log.
- **No data collection at all.** Crash reports are local, optional, and reviewed by you before any sharing.
- GitHub-only distribution: installer + portable (x64, x86, ARM64).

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

Version: 1.0.0-beta.2 (full Beta; 1.0 stable after real-world testing).
