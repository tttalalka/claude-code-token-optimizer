# Claude Code Token & Speed Optimizer (Opus 5.6 & Sonnet 5.6 Edition + Setup Wizard)

![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D6?logo=windows)
![Installer](https://img.shields.io/badge/Setup%20Wizard-v1.1.1%20Standalone%20EXE%20(~135%20KB)-10B981)
![Models](https://img.shields.io/badge/Models-Opus%205.6%20%2B%20Sonnet%205.6%20%2B%20Haiku%205.5-8B5CF6)
![Claude Code](https://img.shields.io/badge/Claude%20Code-v2.1.354%2B-D97757)
![Schema](https://img.shields.io/badge/settings.json-SchemaStore%20Validated-38BDF8)
![License](https://img.shields.io/badge/License-MIT-F59E0B)

**Claude Code Token & Speed Optimizer (`v1.1.0`)**, Claude Code (`VS Code Eklentisi v2.1.354+`, `Claude Desktop` ve `CLI`) kullanıcılarının **5 saatlik** ve **haftalık** abonelik kotalarını en az tüketecek, aynı zamanda **Claude Opus 5.6** ve **Claude Sonnet 5.6** modellerinin yeni nesil görsel/mekansal zeka, derin doküman sentezi ve paralel araç çağırma yeteneklerini hiç kısıtlamadan çalışma hızını katlayacak şekilde tasarlanmış **fiziksel kanca (`PreToolUse` hook) tabanlı 3 katmanlı optimizasyon paketi** ve **tek dosya Windows Kurulum Sihirbazıdır (`ClaudeCodeOptimizerSetup.exe`)**.

> **Tek Tıkla Kurulum:** Depodaki veya [Releases](../../releases) sayfasındaki **`ClaudeCodeOptimizerSetup.exe`** dosyasını indirip çalıştırmanız yeterlidir. Herhangi bir ek `.NET SDK` kurulumu gerektirmez; mevcut ayarlarınızı otomatik yedekler, eski şişkinliği güvenle sıfırlar (**oturum girişinizi ve sohbet geçmişinizi korur**), tüm `5.6` yapılandırmasını kurar ve **5 aşamalı canlı kanca doğrulaması** yapar.

---

## İçindekiler

1. [Neden Bu Mimari? (1M Bağlamlı 5.6 Modellerinde Kotayı Asıl Yakan Şey Nedir?)](#1-neden-bu-mimari-1m-bağlamlı-56-modellerinde-kotayı-asıl-yakan-şey-nedir)
2. [Opus 5.6 & Sonnet 5.6 Nelerde Güçlendi ve Kancalar Nasıl Tam Kapasite Uyumlandı? (`v1.1.0`)](#2-opus-56--sonnet-56-nelerde-güçlendi-ve-kancalar-nasıl-tam-kapasite-uyumlandı-v110)
3. [Gerçek Üretim Telemetrisi (Çoklu Proje & Binlerce API Çağrısı)](#3-gerçek-üretim-telemetrisi-çoklu-proje--binlerce-api-çağrısı)
4. [3 Katmanlı Fiziksel Kilit Mimarisi (`Opus 5.6 → Sonnet 5.6 → Haiku 5.5`)](#4-3-katmanlı-fiziksel-kilit-mimarisi-opus-56--sonnet-56--haiku-55)
5. [Kurulum Sihirbazı (`ClaudeCodeOptimizerSetup.exe`) Kullanımı](#5-kurulum-sihirbazı-claudecodeoptimizersetupexe-kullanımı)
6. [Komut Satırı (Headless CLI) ve Tek Tık Geri Yükleme (Rollback)](#6-komut-satırı-headless-cli-ve-tek-tık-geri-yükleme-rollback)
7. [Önerilen Güç Çarpanı: Graphify (Yapısal Kod Grafiği & MCP)](#7-önerilen-güç-çarpanı-graphify-yapısal-kod-grafiği--mcp)
8. [Bileşenlerin Teknik Detayları (`config/`)](#8-bileşenlerin-teknik-detayları-config)
9. [Global vs. Proje-Özel Katman Ayrımı (`.claude/rules/`)](#9-global-vs-proje-özel-katman-ayrımı-clauderules)
10. [Kaynaktan Derleme (`build.ps1`) ve Manuel Kurulum](#10-kaynaktan-derleme-buildps1-ve-manuel-kurulum)
11. [Sık Karşılaşılan Tuzaklar ve Çözümleri](#11-sık-karşılaşılan-tuzaklar-ve-çözümleri)

---

## 1. Neden Bu Mimari? (1M Bağlamlı 5.6 Modellerinde Kotayı Asıl Yakan Şey Nedir?)

`Claude Opus 5.6` ve `Claude Sonnet 5.6` token birim fiyatlarını sabit tutarken (`Opus 5.6: $4/$20`, `Sonnet 5.6: $2/$10`, önbellek okuma `$0.20` ve `$0.10`/MTok) varsayılan bağlam penceresini **1 Milyon tokena** çıkarmıştır. Bu büyük bir güç olsa da varsayılan ayarlarda **4 kritik kota kaçağına** yol açar:

1. **1M Penceresinde Kartopu Bağlam Şişmesi (`750k+` Riski):** Otomatik sıkıştırma tavanı sınırlandırılmazsa oturum bağlamı yüz binlerce tokena şişer; attığınız her kısa mesajda bile devasa önbellek blokları tekrar okunarak 5 saatlik ve haftalık limitinizi eritir. `CLAUDE_CODE_AUTO_COMPACT_WINDOW=180000` + `%75` eşiği, 1M destekli 5.6 modellerinde bile bağlamı **`~120k`** bandında otomatik sıkıştırarak `~20k`'ya indirir.
2. **Sözlü `CLAUDE.md` Kurallarının Dinlenmemesi:** `CLAUDE.md` içine *"geniş aramayı Haiku'ya, çoklu dosya kodlamayı Sonnet'e devret"* yazmak yalnızca tavsiyedir. Ana model (`Opus 5.6`) düzenleme aracına doğrudan sahipken işi bırakmaz veya `Bash` üzerinden `python - <<EOF` / `sed -i` ile dosya yamamaya çalışır.
3. **Tam Dosya ve Tekrar Okuma Kaçakları:** Binlerce satırlık kaynak dosyaların `offset`/`limit` olmadan okunması ve aynı bağlamda değişmemiş dosyaların tekrar okunması kotayı boşa harcar.
4. **Sabit Sistem İstem Şişkinliği (MCP & Skill Bloat):** Kullanılmayan senkronize eklentiler, ofis/tarayıcı skill'leri, otomatik açık sekme ekleme (`attachOpenFile`) ve arka plan öneri çağrıları (`promptSuggestions`) her turda sabit yük bindirir.

---

## 2. Opus 5.6 & Sonnet 5.6 Nelerde Güçlendi ve Kancalar Nasıl Tam Kapasite Uyumlandı? (`v1.1.0`)

21 Aralık 2026'da yayınlanan **Claude Opus 5.6** (`claude-opus-5-6`) ve **Claude Sonnet 5.6** (`claude-sonnet-5-6`) modellerinin öne çıkan yetenek sıçramaları ve `v1.1.0` kancalarımızın bu güçleri **sıfır kısıtlamayla** serbest bırakmak için yaptığı özel ayarlamalar:

| 5.6 Model Güçlenmesi | Teknik Etki | `v1.1.0` Kanca & Ayar Uyumu (Tam Kapasite Kilidi Açık) |
| :--- | :--- | :--- |
| **1. Görsel, Mekansal Zeka & 3D Üretim (`Vision`, `3D Builds`, `Three.js`, `Blender`, `CAD/Shader`)** | Opus 5.6; UI ekran görüntüleri, taranmış evraklar, GLSL/WGSL shader matematiği, prosedürel 3D geometri ve STL/3MF/STEP `3D Builds` çıktılarında büyük sıçrama yaptı. | **Tam 3D & Görsel Serbestliği (`v1.1.1`):** `.png`/`.pdf`/`.svg` görselleri, `.glb`/`.fbx`/`.3mf`/`.blend` ikili 3D formatları ve tüm `.glsl`/`.wgsl`/`.scad`/`/3d/`/`*Mesh*` dosyaları kancadan muaftır (doğrudan Opus 5.6 yazar ve çok açılı render ile denetler). `Artifact` (`3D Builds`) desteği açık bırakıldı ve yalnız 3D projelerde otomatik devreye giren **`3d-spatial-assets`** skill paketi (~32 token boşta yük) eklendi. |
| **2. Derin Bilgi, Hukuk, Finans ve Mimari Doküman Sentezi** | Opus 5.6 kaynak belgeleri çapraz doğrulayarak kapsamlı teknik spesifikasyon, hukuki/finansal analiz ve mimari plan üretmede önemli sıçrama yaptı (`FrontierCode 2.0: %57.6`, `Terminal-Bench 4.1: %73.0`). | **`.md` / `.txt` Sentez Muafiyeti:** Tüm `.md` ve `.txt` dosyaları (mimari planlar, ADR'ler, hukuk/araştırma raporları, PR gövdeleri) Sonnet 2. dosya kod kilidinden muaf tutuldu; derin doküman sentezini bizzat **Opus 5.6** yürütür. |
| **3. Her İstek Açık Adaptif Düşünme (`Always-On Adaptive Thinking`) & `medium` Varsayılanı** | 5.6 serisinde düşünme her istekte aktiftir ve düşük/orta efor seviyelerinde bile 5.5'in en yüksek (`xHigh`) ayarını geride bırakır. Ancak Claude Code `2.1.354`, eski `5.5` model ayarlarını `5.6`'ya otomatik taşımaz. | **`modelSettings` 5.6 Tanımı:** `settings.json` içine hem `claude-opus-5-6` hem `claude-sonnet-5-6` için `effortLevel: "medium"` açıkça tanımlandı (aşırı düşünme token israfı önlenirken tam analitik derinlik korunur; oturum içinde `/effort high` serbesttir). |
| **4. Sonnet 5.6 Yüksek Paralel Araç Çağırma & PR Kalitesi** | Sonnet 5.6 tek turda 20+ paralel `Read` ve 50+ paralel `Edit` çağrısını hatasız gruplayarak çoklu dosya kodlamayı çok az turda bitirir. | **Ajan Bazlı İzole Okuma Önbelleği (`token-guard-read.py`):** Önbellek anahtarı `(session_id, agent_id)` olarak izole edildi; ana Opus oturumunun okuduğu bir dosya, ayrı bağlamda açılan `Sonnet 5.6` (`coder`) alt ajanını **asla yanlışlıkla bloklamaz**. `coder.md` paralel grup çağrılarını teşvik eder ve Claude `2.1.354` `sleep >= 15s` engelini önler. |
| **5. Derin Çapraz Kod Okuma & Yoğun UTF-8 Dilimleri** | Opus 5.6 yama üretmeden önce modül sınırlarını daha titiz çapraz kontrol eder (`conscientiousness`). | Doğrudan kod okuma/arama tavanı `8 → 10` dosyaya, tek kod dosyasındaki cerrahi düzenleme hakkı `3 → 5` adıma, tek okuma token tavanı (`CLAUDE_CODE_FILE_READ_MAX_OUTPUT_TOKENS`) ise `8000 → 12000` değerine yükseltildi (200–250 satırlık yoğun Türkçe/JSON/SQL dilimlerinde tekrar turu israfı sıfırlandı). |

> **Önemli Sürüm Notu (`Claude Code v2.1.354+`):** `Opus 5.6` ve `Sonnet 5.6` yönlendirmesi Claude Code **`v2.1.354`** sürümüyle açılmıştır. VS Code eklentiniz `2.1.353` veya altındaysa oturumlarınız `5.5` modellerinde kalır; Kurulum Sihirbazı (`v1.1.0`) mevcut eklenti sürümünüzü otomatik kontrol edip `5.6` uyumluluğunu ilk ekranda gösterir.

---

## 3. Gerçek Üretim Telemetrisi (Çoklu Proje & Binlerce API Çağrısı)

Bu yapılandırma aktif üretim projelerinde (`~97 MB+` kesintisiz oturum günlükleri, `Opus 5.6` + `Sonnet 5.6` + `Haiku 5.5` karma iş yükleri) uçtan uca ölçülmüştür:

| Metrik | Optimizasyon Öncesi | Optimizasyon Sonrası | Kazanım / Etki |
| :--- | :---: | :---: | :--- |
| **Ana Bağlam Tepesi (1M Pencereli Opus 5.6 Dahil)** | `367.000+` token | **`119.667 – 119.863` token** | **`~3.1×` daha küçük tepe bağlam** (27 ardışık auto-compactta sıfır taşma) |
| **Çağrı Başına Birleşik Maliyet** | `$0.0722 / çağrı` | **`$0.0258 / çağrı`** | **-%64.3 birim maliyet düşüşü** |
| **1.000 Net Yeni Kod Satırı Maliyeti** | `$15.54` | **`$4.26`** | **-%72.6 kod üretim maliyeti düşüşü** |
| **Alt Ajanlara Devredilen API Çağrısı** | `%0` (Tamamı Opus) | **`%65.4`** (`%50.2` Sonnet + `%15.2` Haiku) | Ağır kodlama ve tarama işçiliği ucuz modellere aktı |
| **Keşif (`Explore` / Haiku 5.5) Maliyeti** | Inline Opus (`$13.39`) | **`$0.21`** (`186` çağrı, `8.55M` cache okuma) | **-%98.4 keşif tasarrufu** |
| **Sonnet 5.6 Paralel Çoklu Düzenleme Hızı** | Tek tek sıralı düzenleme | **`4` API çağrısında `20 Read + 52 Edit` (`0` hata)** | Çok düşük gecikme ve minimum önbellek tekrarı |

---

## 4. 3 Katmanlı Fiziksel Kilit Mimarisi (`Opus 5.6 → Sonnet 5.6 → Haiku 5.5`)

```mermaid
flowchart TD
    U["Kullanıcı İstemi / Otonom Görev"] --> ARM["token-guard-delegate.py (--arm)<br/>Tur Sayaçlarını Sıfırla"]
    ARM --> OPUS["Ana Beyin: Claude Opus 5.6 (effortLevel: medium)<br/>Mimari Tasarım • Görsel/Mekansal Zeka • Derin Sentez • Son Denetim"]

    OPUS -->|".png / .jpg / .svg / .pdf & .md / .txt"| UNLOCK["5.6 Tam Yetenek Muafiyeti (Kilit Yok)<br/>Görsel UI/Belge Denetimi & Derin Doküman/Plan Yazımı Doğrudan Opus 5.6'da"]
    OPUS -->|"Önce Yapısal Sorgu (Varsa)"| GRAPH["Graphify MCP (AST Çağrı & Bağımlılık Grafiği)<br/>graphify_find • callers • impact • tests_for"]
    GRAPH -->|"Tam Hedef Dosya:Satır"| INLINE_R
    OPUS -->|"1..10 Kod Dosyası Okuma / Arama"| INLINE_R["Doğrudan Hızlı Dilim Okuma & PR İnceleme<br/>(token-guard-read.py: <=500 satır & İzole Ajan Önbelleği)"]
    OPUS -->|"11. Kod Dosyası / 11. Arama"| LOCK_H["Fiziksel Haiku Kilidi (DENY)"]
    LOCK_H --> HAIKU["Agent: Explore (Haiku 5.5)<br/>Salt-Okunur (Read, Grep, Glob) • ~40x Ucuz Paralel Tarama"]
    HAIKU -->|"Net Dosya:Satır Özeti (<200 kelime)"| OPUS

    OPUS -->|"1 Kod Dosyası, <=5 Cerrahi Edit"| INLINE_E["Doğrudan Tek Kod Dosyası Düzeltmesi"]
    OPUS -->|"2. Kod Dosyası veya Bash python/sed Yaması"| LOCK_S["Fiziksel Sonnet 5.6 Kilidi (DENY)"]
    LOCK_S --> SONNET["Agent: coder (Sonnet 5.6)<br/>Paralel Batch Read/Edit • <45 Adım Faz • Yalnız Hedef Test"]
    SONNET -->|"Mimari Çelişki / 2x Aynı Hata"| ESC["ESCALATE_TO_OPUS:<br/>Uydurma Yama Yapmadan Dur & Opus 5.6'ya Dön"]
    ESC --> OPUS
    SONNET -->|"Faz Tamamlandı"| REVIEW["Opus 5.6: git diff Denetimi + 2 Kod Dosyası Rötuş Hakkı + Tek Son Test Kapısı"]
```

---

## 5. Kurulum Sihirbazı (`ClaudeCodeOptimizerSetup.exe`) Kullanımı

`ClaudeCodeOptimizerSetup.exe` (`v1.1.0`, ~92 KB), Windows 10 ve Windows 11'de yerleşik bulunan `.NET Framework 4.x` ile çalışır ve **tüm yapılandırma dosyalarını kendi içinde gömülü (embedded resource) olarak taşır**.

### Adım Adım Sihirbaz Akışı
1. **Sistem ve `5.6` Uyum Kontrolü:** Hedef `%USERPROFILE%\.claude` dizinini, `Python 3`, `Git Bash`, `RTK CLI`, mevcut Claude Code eklenti sürümünün **`v2.1.354+` (Opus/Sonnet 5.6 hazır)** olup olmadığını ve önceki yedekleri otomatik tespit eder.
2. **Sıfırlama & Seçenekler:**
   - **Tam Yedekleme (Zorunlu):** Mevcut `settings.json`, `CLAUDE.md`, `hooks/`, `agents/`, `output-styles/`, `commands/`, kullanıcı `skills/` klasörleri ve VS Code `settings.json` dosyasını `~/.claude/backups/wizard-backup-YYYYMMDD-HHmmss/` altına `manifest.json` ile yedekler.
   - **Güvenli Sıfırlama (Varsayılan Açık):** Eski ayar ve kancaları temizler; sabit bağlam yükü yaratan gevşek skill klasörlerini silmeden `~/.claude/skills-archive/wizard-reset-*/` altına arşivler. **Abonelik girişiniz (`.credentials.json`) ve tüm proje sohbet geçmişiniz / hafızanız (`projects/`, `memory/`) %100 korunur.**
   - **VS Code Optimizasyonu:** Mevcut tema/yazı tipi ayarlarınıza dokunmadan (JSONC yorumlarını koruyarak) yalnızca `claudeCode.promptSuggestions: false`, `claudeCode.attachOpenFile: false`, `claudeCode.contextUsageThreshold: 25` anahtarlarını işler.
   - **Dil Seçimi:** Global `CLAUDE.md` ve yanıt dilini **Türkçe** (varsayılan) veya **English** olarak kurabilir.
3. **Canlı Kurulum & 5 Aşamalı Otomatik Doğrulama (`5/5 PASS`):**
   - `PASS 1/5`: `settings.json` JSON geçerliliği, `5.6` `modelSettings` ve yer tutucu çözümlemesi
   - `PASS 2/5`: `CLAUDE.md`, `Explore.md`, `coder.md`, `caveman.md` bütünlük kontrolü
   - `PASS 3/5`: `token-guard-read.py` `>500` satır tam dosya okuma engeli ve ajan bazlı önbellek testi
   - `PASS 4/5`: `token-guard-delegate.py` **Opus 5.6 görsel (`.png`) ve doküman (`.md`) muafiyeti** + 2. kod dosyasında **Sonnet 5.6 devir kilidi** testi
   - `PASS 5/5`: `token-guard-bash.py` Bash `sed` okuma bypass engeli (Auto-Mode güvenli) testi

---

## 6. Komut Satırı (Headless CLI) ve Tek Tık Geri Yükleme (Rollback)

```powershell
# Etkileşimli Windows arayüzünü (GUI) başlat
.\ClaudeCodeOptimizerSetup.exe

# Arayüz açmadan tam yedekle + sıfırla + kur + 5 aşamalı doğrulama koş (Türkçe)
.\ClaudeCodeOptimizerSetup.exe --headless

# İngilizce global CLAUDE.md ve yanıt dili ile kur
.\ClaudeCodeOptimizerSetup.exe --headless --lang English

# Mevcut dosyaları sıfırlamadan üzerine güncelle
.\ClaudeCodeOptimizerSetup.exe --headless --no-reset

# İzole bir test dizininde (canlı ~/.claude klasörüne dokunmadan) dene
.\ClaudeCodeOptimizerSetup.exe --headless --target-home "C:\Temp\claude-sandbox"

# Önceki bir yedeğe tek komutla geri dön
.\ClaudeCodeOptimizerSetup.exe --restore "C:\Users\<KULLANICI>\.claude\backups\wizard-backup-YYYYMMDD-HHmmss"
```

---

## 7. Önerilen Güç Çarpanı: Graphify (Yapısal Kod Grafiği & MCP)

Bu yapılandırma paketini aktif üretimde **[Graphify](https://github.com/safishamsi/graphify)** ile birlikte kullanıyoruz ve orta/büyük kod tabanlarında **kesinlikle kurulmasını öneriyoruz**:

- **Nokta Atışı Keşif (`Graphify → Grep → Read`):** `tree-sitter` tabanlı yerel AST ayrıştırmasıyla kod için `0` LLM token harcayarak çağrı ve bağımlılık grafiği çıkarır (`graphify_find`, `graphify_callers`, `graphify_impact`, `graphify_tests_for`).
- **Hazır Ön-Onaylı İzinler & Sıfır Boşta Maliyet:** `settings.json` içinde `Graphify` MCP araçları hazır tanımlıdır ve `ENABLE_TOOL_SEARCH=true` sayesinde kullanılmadığı turlarda bağlam penceresinde yer kaplamaz.
- **Kurulum:** `pip install -U graphifyy` (ayrıntılar: **[github.com/safishamsi/graphify](https://github.com/safishamsi/graphify)**).

---

## 8. Bileşenlerin Teknik Detayları (`config/`)

| Dosya | Kurulduğu Konum | Görevi |
| :--- | :--- | :--- |
| [`config/settings.template.json`](config/settings.template.json) | `~/.claude/settings.json` | SchemaStore doğrulamalı ana ayarlar: `claude-opus-5-6` ve `claude-sonnet-5-6` için `effortLevel: medium`, `180k × %75 ≈ 120k` otomatik sıkıştırma, `FILE_READ_MAX_OUTPUT_TOKENS=12000`, `ENABLE_TOOL_SEARCH=true`, kullanılmayan MCP/plugin/skill kapatmaları, sıfır AI commit/PR imzası. |
| [`config/CLAUDE.md`](config/CLAUDE.md) / [`CLAUDE.en.md`](config/CLAUDE.en.md) | `~/.claude/CLAUDE.md` | Dil/framework bağımsız evrensel 5.6 kuralları: paralel araç gruplama, görsel/doküman muafiyetli 3 katmanlı delegasyon, ara adımlarda yalnız `related`/hedef test koşma disiplini. |
| [`config/output-styles/caveman.md`](config/output-styles/caveman.md) | `~/.claude/output-styles/caveman.md` | `keep-coding-instructions: true` ile sohbet dolgusunu %65–75 kesen yoğun teknik raporlama stili (kod, yorum, commit, PR ve dokümanlar tam düzyazı kalır). |
| [`config/agents/Explore.md`](config/agents/Explore.md) | `~/.claude/agents/Explore.md` | `model: haiku` (`Haiku 5.5`), salt-okunur (`Read, Grep, Glob`) hızlı paralel kod arama ajanı. |
| [`config/agents/coder.md`](config/agents/coder.md) | `~/.claude/agents/coder.md` | `model: sonnet` (`Sonnet 5.6`), paralel grup `Read`/`Edit` yürütücüsü, `<45` adım faz sınırı, yalnız hedef testler, `sleep >= 15s` engeli koruması ve `2` hatada `ESCALATE_TO_OPUS` freni. |
| [`config/hooks/token-guard-delegate.py`](config/hooks/token-guard-delegate.py) | `~/.claude/hooks/token-guard-delegate.py` | **3 Katmanlı 5.6 Fiziksel Kilidi:** Görsel/PDF dosyalarını ve `.md`/`.txt` doküman sentezini Opus 5.6 için serbest bırakır; 11. kod dosyası okumasında `Explore`'u, 2. kod dosyası düzenlemesinde veya 6. tek-dosya düzenlemesinde `coder`'ı (`Sonnet 5.6`) zorunlu kılar. |
| [`config/hooks/token-guard-read.py`](config/hooks/token-guard-read.py) | `~/.claude/hooks/token-guard-read.py` | **İzole Okuma Kalkanı:** `(session_id, agent_id)` anahtarıyla ana oturum ve alt ajan önbelleklerini birbirinden ayırır; `>500` satır / `>30 KB` tam okumaları ve aynı bağlamdaki 20 dk tekrar okumaları önler; `%TEMP%/claude/` canlı görev akışlarını muaf tutar. |
| [`config/hooks/token-guard-bash.py`](config/hooks/token-guard-bash.py) | `~/.claude/hooks/token-guard-bash.py` | **Auto-Mode Güvenli Bash Kalkanı:** `cat`/`sed -n`/`head` ile kaynak dosya okuma kaçaklarını sıfır Auto Mode çift-tur cezasıyla bloklar. |
| [`config/skills/3d-spatial-assets/`](config/skills/3d-spatial-assets/SKILL.md) | `~/.claude/skills/3d-spatial-assets/` | **Otomatik 3D / Shader / CAD Skill Paketi:** 3D olmayan projelerde yalnız `~32` token başlık yükü taşır; Three.js/R3F, GLTF/GLB, Blender `bpy`, STL/STEP CAD veya GLSL/WGSL shader işi algılandığında otomatik yüklenerek Opus 5.6 çok açılı render QA döngüsünü ve 4 teknik referansı devreye sokar. |
| [`config/vscode-settings.patch.json`](config/vscode-settings.patch.json) | `%APPDATA%\Code\User\settings.json` | VS Code arka plan öneri çağrılarını ve otomatik açık sekme ekleme kaçaklarını kapatır. |

---

## 9. Global vs. Proje-Özel Katman Ayrımı (`.claude/rules/`)

Global `~/.claude/CLAUDE.md` **%100 dil ve proje bağımsızdır**. Belirli bir projeye özgü kuralları global dosyaya karıştırmak yerine proje dizininde `.claude/rules/<proje>.md` altına koyun (takım repolarında `.git/info/exclude` içine `.claude/` ekleyerek Git'e girmesini önleyebilirsiniz).

---

## 10. Kaynaktan Derleme (`build.ps1`) ve Manuel Kurulum

```powershell
git clone https://github.com/tttalalka/claude-code-token-optimizer.git
cd claude-code-token-optimizer
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

macOS / Linux kullanıcıları `config/` altındaki dosyaları doğrudan `~/.claude/` dizinine kopyalayıp `settings.template.json` içindeki `{{CLAUDE_HOME_POSIX}}` yolunu kendi ev dizinleriyle değiştirerek aynı 3 katmanlı 5.6 mimarisini kullanabilir.

---

## 11. Sık Karşılaşılan Tuzaklar ve Çözümleri

| Belirti | Kök Neden | `v1.1.0` Çözümü |
| :--- | :--- | :--- |
| VS Code'da hâlâ `Opus 5.5` / `Sonnet 5.5` görünüyor | VS Code eklentisi `2.1.353` veya altında kalmıştır (`5.6` yönlendirmesi `2.1.354` ile geldi) | VS Code Extensions panelinden **Claude Code** eklentisini **`v2.1.354+`** sürümüne güncelleyin. |
| Opus 5.6 ekran görüntüsü (`.png`) veya `.pdf` okurken Haiku kilidine çarpıyor | Görsel dosyaların kod keşif sayacına dahil edilmesi | `v1.1.0` `token-guard-delegate.py` tüm görsel/PDF uzantılarını muaf tutar; Opus 5.6 doğrudan inceler. |
| `Sonnet 5.6` (`coder`) alt ajanı bir dosyayı ilk kez okurken *"zaten okundu"* hatası alıyor | Alt ajanların üst oturumla aynı `session_id`'yi paylaşması | `v1.1.0` `token-guard-read.py` önbelleği `(session_id, agent_id)` bazında izole eder. |
| 200–250 satırlık Türkçe/JSON/SQL okumalarında `exceeds maximum allowed tokens (8000)` hatası | Yoğun UTF-8 satırlarının 8k sınırını aşması | `CLAUDE_CODE_FILE_READ_MAX_OUTPUT_TOKENS` değeri `12000` yapıldı. |
| Auto Mode'da `"a hook changed this call's input after auto mode reviewed it"` uyarısı | `PreToolUse` kancasında `updatedInput` ile komut değiştirilmesi | `token-guard-bash.py` varsayılan olarak `updatedInput` mutasyonu yapmaz (%100 Auto Mode uyumlu). |

---

## Gereksinimler

- **Claude Code:** `v2.1.354` veya üzeri (`Opus 5.6` ve `Sonnet 5.6` varsayılan yönlendirmesi için)
- **İşletim Sistemi:** Windows 10 veya Windows 11 (`.exe` sihirbaz için; `config/` dosyaları macOS/Linux uyumludur)
- **Python 3.8+:** `PATH` üzerinde `python` komutuyla erişilebilir olmalıdır
- **Git for Windows:** `Git\bin\bash.exe`
- **Graphify *(Önerilen)*:** [`safishamsi/graphify`](https://github.com/safishamsi/graphify)

## Lisans

[MIT License](LICENSE)
