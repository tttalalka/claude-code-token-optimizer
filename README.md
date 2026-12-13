# Claude Code Token & Speed Optimizer (3-Tier Quota Shield + Setup Wizard)

![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D6?logo=windows)
![Installer](https://img.shields.io/badge/Setup%20Wizard-Standalone%20EXE%20(~90%20KB)-10B981)
![Claude Code](https://img.shields.io/badge/Claude%20Code-v2.1.339%2B-D97757)
![Schema](https://img.shields.io/badge/settings.json-SchemaStore%20Validated-38BDF8)
![License](https://img.shields.io/badge/License-MIT-F59E0B)

**Claude Code Token & Speed Optimizer**, Claude Code (`VS Code Eklentisi` ve `CLI`) kullanıcılarının **5 saatlik** ve **haftalık** abonelik kotalarını en az tüketecek, aynı zamanda mimari kaliteden ödün vermeden çalışma hızını katlayacak şekilde tasarlanmış **fiziksel kanca (PreToolUse hook) tabanlı 3 katmanlı optimizasyon paketi** ve **tek dosya Windows Kurulum Sihirbazıdır (`ClaudeCodeOptimizerSetup.exe`)**.

> **Tek Tıkla Kurulum:** Depodaki veya [Releases](../../releases) sayfasındaki **`ClaudeCodeOptimizerSetup.exe`** dosyasını indirip çalıştırmanız yeterlidir. Herhangi bir ek `.NET SDK` kurulumu gerektirmez; mevcut ayarlarınızı otomatik yedekler, eski şişkinliği güvenle sıfırlar (**oturum girişinizi ve sohbet geçmişinizi korur**), tüm yapılandırmayı kurar ve **5 aşamalı canlı kanca doğrulaması** yapar.

---

## İçindekiler

1. [Neden Bu Mimari? (Kotayı Asıl Yakan Şey Nedir?)](#1-neden-bu-mimari-kotayı-asıl-yakan-şey-nedir)
2. [Gerçek Üretim Telemetrisi (4 Gün, 3.105 API Çağrısı)](#2-gerçek-üretim-telemetrisi-4-gün-3105-api-çağrısı)
3. [3 Katmanlı Fiziksel Kilit Mimarisi](#3-3-katmanlı-fiziksel-kilit-mimarisi)
4. [Kurulum Sihirbazı (`ClaudeCodeOptimizerSetup.exe`) Kullanımı](#4-kurulum-sihirbazı-claudecodeoptimizersetupexe-kullanımı)
5. [Komut Satırı (Headless CLI) ve Tek Tık Geri Yükleme (Rollback)](#5-komut-satırı-headless-cli-ve-tek-tık-geri-yükleme-rollback)
6. [Önerilen Güç Çarpanı: Graphify (Yapısal Kod Grafiği & MCP)](#6-önerilen-güç-çarpanı-graphify-yapısal-kod-grafiği--mcp)
7. [Bileşenlerin Teknik Detayları (`config/`)](#7-bileşenlerin-teknik-detayları-config)
8. [Global vs. Proje-Özel Katman Ayrımı (`.claude/rules/`)](#8-global-vs-proje-özel-katman-ayrımı-clauderules)
9. [Kaynaktan Derleme (`build.ps1`) ve Manuel Kurulum](#9-kaynaktan-derleme-buildps1-ve-manuel-kurulum)
10. [Sık Karşılaşılan Tuzaklar ve Çözümleri](#10-sık-karşılaşılan-tuzaklar-ve-çözümleri)

---

## 1. Neden Bu Mimari? (Kotayı Asıl Yakan Şey Nedir?)

Standart Claude Code kurulumlarında 5 saatlik ve haftalık limitlerin hızla erimesinin **4 ana kök nedeni** vardır:

1. **Kartopu Bağlam Şişmesi (`367k+` Token):** Varsayılan sıkıştırma eşiği çok geç devreye girer. Bağlam `250k–367k` bandına çıktığında, attığınız her tek satırlık mesajda bile yüz binlerce token yeniden okunur.
2. **Sözlü `CLAUDE.md` Kurallarının Dinlenmemesi:** `CLAUDE.md` içine *"arama için Haiku, kodlama için Sonnet kullan"* yazmak yalnızca bir tavsiyedir. Ana model (`Opus`) yazma aracına erişebildiği sürece işi alt ajanlara bırakmaz, hatta `Bash` üzerinden `python - <<EOF` veya `sed -i` çalıştırarak dosyaları gizlice kendisi yamamaya çalışır.
3. **Tam Dosya ve Tekrar Okuma Kaçakları:** Binlerce satırlık kaynak dosyaların `offset`/`limit` olmadan tek seferde okunması, değişmemiş dosyaların aynı oturumda tekrar tekrar okunması ve gürültülü CLI çıktıları (`git diff`, `gh`, `tsc`) bağlamı hızla doldurur.
4. **Sabit Sistem İstem Şişkinliği (MCP & Skill Bloat):** Kullanılmayan senkronize eklentiler, ofis/tarayıcı skill'leri, otomatik açık dosya ekleme (`attachOpenFile`) ve arka plan öneri çağrıları (`promptSuggestions`) her turda binlerce sabit token tüketir.

Bu paket, sözlü tavsiyeler yerine **`PreToolUse` yaşam döngüsü kancalarıyla fiziksel sınırlar** koyar.

---

## 2. Gerçek Üretim Telemetrisi (4 Gün, 3.105 API Çağrısı)

Bu yapılandırma aktif çok-ajanlı bir TypeScript/React/Node üretim projesinde (`~97 MB` kesintisiz oturum günlüğü, **30 sürüm/özellik commit'i**) ve 3 ek yan projede uçtan uca ölçülmüştür:

| Metrik | Optimizasyon Öncesi | Optimizasyon Sonrası (4 Günlük Veri) | Kazanım / Etki |
| :--- | :---: | :---: | :--- |
| **Ana Bağlam Tepesi (Peak Context)** | `367.000` token | **`119.863` token** (`>135k` aşımı: **`0`**) | **`~3.1×` daha küçük tepe bağlam** (ort. `86.5k`) |
| **Çağrı Başına Birleşik Maliyet** | `$0.0722 / çağrı` | **`$0.0258 / çağrı`** | **-%64.3 birim maliyet düşüşü** |
| **1.000 Net Yeni Kod Satırı Maliyeti** | `$15.54` | **`$4.26`** | **-%72.6 kod üretim maliyeti düşüşü** |
| **Alt Ajanlara Devredilen API Çağrısı** | `%0` (Tamamı Opus) | **`%65.4`** (`%50.2` Sonnet + `%15.2` Haiku) | Ağır işçilik ucuz ve hızlı modellere aktı |
| **Keşif (`Explore` / Haiku 5.5) Maliyeti** | Inline Opus (`$13.39`) | **`$0.21`** (`186` çağrı, `8.55M` cache okuma) | **-%98.4 keşif tasarrufu** |
| **Ara Test & Bash Bekleme Süresi** | `59.9 dk` (`7` tam kapı) | **`19.4 dk`** (`2` tam kapı + hedef testler) | **`3.1×` daha hızlı geliştirme döngüsü (-%67.6)** |

> **Özet:** Bağlam tavanı kalkanı (`~120k`) ile 3 katmanlı fiziksel model yönlendirmesi birleştiğinde aynı 5 saatlik ve haftalık abonelik kotasıyla **yaklaşık 4–5 kat daha uzun süre** kesintisiz çalışılabilir.

---

## 3. 3 Katmanlı Fiziksel Kilit Mimarisi

```mermaid
flowchart TD
    U["Kullanıcı İstemi / Otonom Görev"] --> ARM["token-guard-delegate.py (--arm)<br/>Tur Sayaçlarını Sıfırla"]
    ARM --> OPUS["Ana Beyin: Claude Opus 5.5 (effortLevel: medium)<br/>Mimari Tasarım • İş Kuralları • Son Denetim • Merge/Release"]

    OPUS -->|"Önce Yapısal Sorgu (Varsa)"| GRAPH["Graphify MCP (AST Çağrı & Bağımlılık Grafiği)<br/>graphify_find • callers • impact • tests_for"]
    GRAPH -->|"Tam Hedef Dosya:Satır"| INLINE_R
    OPUS -->|"1..8 Dosya Okuma / Arama"| INLINE_R["Doğrudan Hızlı Dilim Okuma & PR İnceleme<br/>(token-guard-read.py: <=500 satır & 20dk Dedup)"]
    OPUS -->|"9. Farklı Dosya / 9. Arama"| LOCK_H["Fiziksel Haiku Kilidi (DENY)"]
    LOCK_H --> HAIKU["Agent: Explore (Haiku 5.5)<br/>Salt-Okunur (Read, Grep, Glob) • ~40x Ucuz Tarama"]
    HAIKU -->|"Net Dosya:Satır Özeti (<200 kelime)"| OPUS

    OPUS -->|"1 Dosya, <=3 Ufak Edit"| INLINE_E["Doğrudan Tek Dosya Düzeltmesi"]
    OPUS -->|"2. Kod Dosyası veya Bash python/sed Yaması"| LOCK_S["Fiziksel Sonnet Kilidi (DENY)"]
    LOCK_S --> SONNET["Agent: coder (Sonnet 5.5)<br/>Net Spesifikasyon • <45 Adım Faz • Yalnız Hedef Test"]
    SONNET -->|"Mimari Çelişki / 2x Aynı Hata"| ESC["ESCALATE_TO_OPUS:<br/>Uydurma Yama Yapmadan Dur & Şefe Dön"]
    ESC --> OPUS
    SONNET -->|"Faz Tamamlandı"| REVIEW["Opus: git diff Denetimi + 2 Dosya Rötuş Hakkı + Tek Son Test Kapısı"]
```

### Model Görev Dağılımı
1. **Şef Mimar — `Opus 5.5` (`effortLevel: medium`):**
   - Tüm mimariyi, iş kurallarını, veri tiplerini ve fonksiyon imzalarını **bizzat tasarlar**.
   - Alt ajanlara asla ucu açık tasarım kararı bırakmaz.
   - `coder` işini bitirdiğinde `git diff` ile denetler (2 dosyalık son rötuş hakkı otomatik açılır), `push` / `merge` / `release` adımlarını yönetir.
2. **Uygulayıcı — `coder` (`Sonnet 5.5`):**
   - Çoklu dosya (2+ dosya) kodlama ve birim testi yazma/düzeltme döngüsünü üstlenir.
   - Büyük işler `<45` araç çağrılık çevik fazlara bölünür.
   - **Boyundan Büyük İşe Girmeme Kuralı (`ESCALATE_TO_OPUS`):** Belirtilmemiş bir mimari tercihle karşılaşırsa veya aynı derleme/test hatasını **2 denemede** çözemezse tahmin yürütmez; anında durup `ESCALATE_TO_OPUS:` raporuyla topu Opus'a geri atar.
3. **Keşifçi — `Explore` (`Haiku 5.5`):**
   - Yalnızca `Read`, `Grep`, `Glob` yetkisine sahiptir (`disallowedTools: Write, Edit`). **Haiku asla üretim kodu yazmaz.**
   - Geniş kod tabanı taramalarını ana bağlamı hiç şişirmeden saniyeler içinde tamamlar.

---

## 4. Kurulum Sihirbazı (`ClaudeCodeOptimizerSetup.exe`) Kullanımı

`ClaudeCodeOptimizerSetup.exe` (~90 KB), Windows 10 ve Windows 11'de yerleşik bulunan `.NET Framework 4.x` ile çalışır ve **tüm yapılandırma dosyalarını kendi içinde gömülü (embedded resource) olarak taşır**.

### Adım Adım Sihirbaz Akışı
1. **Sistem Kontrolü:** Hedef `%USERPROFILE%\.claude` dizinini, `Python 3`, `Git Bash`, `RTK CLI`, mevcut Claude Code eklenti sürümünü ve önceki yedekleri otomatik tespit eder.
2. **Sıfırlama & Seçenekler:**
   - **Tam Yedekleme (Zorunlu):** Mevcut `settings.json`, `CLAUDE.md`, `hooks/`, `agents/`, `output-styles/`, `commands/`, kullanıcı `skills/` klasörleri ve VS Code `settings.json` dosyasını `~/.claude/backups/wizard-backup-YYYYMMDD-HHmmss/` altına `manifest.json` ile yedekler.
   - **Güvenli Sıfırlama (Varsayılan Açık):** Eski ayar ve kancaları temizler; sabit bağlam yükü yaratan gevşek skill klasörlerini silmeden `~/.claude/skills-archive/wizard-reset-*/` altına arşivler. **Abonelik girişiniz (`.credentials.json`) ve tüm proje sohbet geçmişiniz / hafızanız (`projects/`, `memory/`) %100 korunur.**
   - **RTK Kurulumu:** Sistemde `rtk.exe` yoksa resmi [`rtk-ai/rtk`](https://github.com/rtk-ai/rtk) Windows sürümünü indirip `~/.claude/bin/rtk.exe` konumuna kurar ve kullanıcı `PATH` değişkenine ekler.
   - **VS Code Optimizasyonu:** Mevcut tema/yazı tipi ayarlarınıza dokunmadan (JSONC yorumlarını koruyarak) yalnızca `claudeCode.promptSuggestions: false`, `claudeCode.attachOpenFile: false`, `claudeCode.contextUsageThreshold: 25` anahtarlarını işler.
   - **Dil Seçimi:** Global `CLAUDE.md` ve yanıt dilini **Türkçe** (varsayılan) veya **English** olarak kurabilir.
3. **Canlı Kurulum & 5 Aşamalı Otomatik Doğrulama:** Kurulum biter bitmez sihirbaz gerçek Python süreçleriyle kancaları canlı test eder (`5/5 PASS`):
   - `PASS 1/5`: `settings.json` JSON geçerliliği ve yer tutucu çözümlemesi
   - `PASS 2/5`: `CLAUDE.md`, `Explore.md`, `coder.md`, `caveman.md` bütünlük kontrolü
   - `PASS 3/5`: `token-guard-read.py` >500 satır tam dosya okuma engeli testi
   - `PASS 4/5`: `token-guard-delegate.py` 2. dosya düzenlemesinde fiziksel Sonnet devir kilidi testi
   - `PASS 5/5`: `token-guard-bash.py` Bash `sed` okuma bypass engeli testi

---

## 5. Komut Satırı (Headless CLI) ve Tek Tık Geri Yükleme (Rollback)

Sihirbaz hem arayüz (GUI) hem de sessiz terminal otomasyonu için kullanılabilir:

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
```

### Önceki Ayarlara Geri Dönme (Rollback)
- **Arayüzden:** Sol alttaki **`Yedekten Geri Yükle...`** düğmesine tıklayın.
- **Terminalden:**
  ```powershell
  .\ClaudeCodeOptimizerSetup.exe --restore "C:\Users\<KULLANICI>\.claude\backups\wizard-backup-YYYYMMDD-HHmmss"
  ```

---

## 6. Önerilen Güç Çarpanı: Graphify (Yapısal Kod Grafiği & MCP)

Bu yapılandırma paketini aktif üretimde **[Graphify](https://github.com/safishamsi/graphify)** ile birlikte kullanıyoruz ve özellikle orta/büyük kod tabanlarında **kesinlikle kurulmasını öneriyoruz**.

### Neden Graphify?
Standart iş akışında Claude bir fonksiyonun kimler tarafından çağrıldığını (`callers`), bir değişikliğin hangi modülleri etkileyeceğini (`impact`) veya hangi testlerin o dosyayı koruduğunu bulmak için onlarca dosyada körlemesine `Grep` ve `Read` çalıştırır. **Graphify**, kod tabanınızı `tree-sitter` tabanlı yerel AST ayrıştırmasıyla (**kod için `0` LLM token harcayarak**) sorgulanabilir bir bilgi ve çağrı grafiğine dönüştürür:

- **Nokta Atışı Keşif (`Graphify → Grep → Read`):** `CLAUDE.md` ve `token-guard-read.py` kancamız, büyük dosyalarda tam okuma yerine önce **Graphify** ile hedef fonksiyon/satırı bulup yalnızca o `<=250` satırlık dilimi okumayı emreder. Çoğu görevde 9+ dosyalık `Haiku` taramasına bile gerek kalmadan tek sorguda hedefe ulaşılır.
- **Kutudan Çıktığı Gibi Hazır İzinler (`settings.json`):** Bu paketin `settings.json` şablonu gereksiz MCP sunucularını (`Google Drive`, `Gmail`, `Calendar`, `Claude Docs`) kapatırken **`Graphify` MCP araçlarını (`graphify_find`, `graphify_callers`, `graphify_node`, `graphify_impact`, `graphify_tests_for`, `graphify_file_neighbors`, `query_graph`) ön-onaylı (pre-allowed)** olarak bırakır.
- **Sıfır Boşta Bağlam Maliyeti:** `ENABLE_TOOL_SEARCH=true` ayarı açık olduğu için Graphify araç şemaları ertelenmiş (deferred) yüklenir; kullanılmadığı turlarda bağlam penceresinde yer kaplamaz (Graphify kurulu değilse de hiçbir hata vermez).

### Hızlı Graphify Kurulumu
1. **Claude.ai / Claude Code Bağlayıcısı veya Yerel Paket:**
   ```powershell
   pip install -U graphifyy
   ```
2. Projenizin kök dizininde yapısal grafiği oluşturup MCP üzerinden veya `/graphify` komutuyla bağlayabilirsiniz (ayrıntılı kurulum ve otomatik `post-commit` güncelleme kancası için resmi depoya bakın: **[github.com/safishamsi/graphify](https://github.com/safishamsi/graphify)**).

---

## 7. Bileşenlerin Teknik Detayları (`config/`)

Depodaki `config/` klasörü, `.exe` içine gömülen dosyaların birebir okunabilir kaynak hâlidir:

| Dosya | Kurulduğu Konum | Görevi |
| :--- | :--- | :--- |
| [`config/settings.template.json`](config/settings.template.json) | `~/.claude/settings.json` | Resmi SchemaStore şemasına göre doğrulanmış ana ayarlar (`180k × %75 ≈ 120k–135k` otomatik sıkıştırma, `effortLevel: medium`, `ENABLE_TOOL_SEARCH=true`, `FILE_READ_MAX_OUTPUT_TOKENS=8000`, kullanılmayan MCP/plugin/skill kapatmaları, sıfır commit/PR AI imzası). |
| [`config/CLAUDE.md`](config/CLAUDE.md) / [`CLAUDE.en.md`](config/CLAUDE.en.md) | `~/.claude/CLAUDE.md` | **25 satırlık** dil/framework bağımsız evrensel kurallar: 3 katmanlı delegasyon, ara adımlarda tam test paketi yerine yalnız `related`/hedef test koşma disiplini, kanıta dayalı raporlama. |
| [`config/output-styles/caveman.md`](config/output-styles/caveman.md) | `~/.claude/output-styles/caveman.md` | `keep-coding-instructions: true` ile sohbet dolgusunu %65–75 kesen yoğun teknik raporlama stili (kod, yorum, commit mesajı, PR gövdesi ve dokümanlar normal tam düzyazı kalır). |
| [`config/agents/Explore.md`](config/agents/Explore.md) | `~/.claude/agents/Explore.md` | Yerleşik `Explore` ajanını `model: haiku` ve salt-okunur (`Read, Grep, Glob`) olarak ezer. |
| [`config/agents/coder.md`](config/agents/coder.md) | `~/.claude/agents/coder.md` | `model: sonnet` uygulayıcı ajan: `<45` adım faz sınırı, yalnız hızlı hedef doğrulama (`vitest related` / `pytest <hedef>` / `cargo test <hedef>`), `2` hatada `ESCALATE_TO_OPUS` freni. |
| [`config/hooks/token-guard-delegate.py`](config/hooks/token-guard-delegate.py) | `~/.claude/hooks/token-guard-delegate.py` | **3 Katmanlı Fiziksel Kilit:** `UserPromptSubmit` ve `Stop` olaylarında kurulur. Alt ajanlar (`agent_id` mevcut) %100 kısıtsız çalışır. Ana Opus oturumunda 9. dosya okuma/aramada `Explore`'u, 2. kod dosyası düzenlemesinde veya Bash `python/sed` yamasında `coder`'ı fiziksel olarak zorunlu kılar. |
| [`config/hooks/token-guard-read.py`](config/hooks/token-guard-read.py) | `~/.claude/hooks/token-guard-read.py` | **Okuma Kalkanı:** `>500` satır veya `>30 KB` metin dosyalarının `offset`/`limit` olmadan tam okunmasını ve 20 dk içinde değişmemiş (`mtime_ns` + `size`) aynı dilimin tekrar okunmasını engeller. Canlı görev akışlarını (`*.output`, `/tasks/`) ve ikili/görsel dosyaları muaf tutar; `PostCompact` sonrasında önbelleği sıfırlar. |
| [`config/hooks/token-guard-bash.py`](config/hooks/token-guard-bash.py) | `~/.claude/hooks/token-guard-bash.py` | **Bash Kalkanı (Auto-Mode Güvenli):** Bash üzerinden `cat`/`sed -n`/`head` ile kaynak dosya okuma kaçaklarını engeller. Auto Mode sınıflandırıcısının çift-tur (`auto_mode_reissue_asked`) ceza üretmemesi için varsayılan olarak `updatedInput` komut değiştirmesi yapmaz (`CLAUDE_ENABLE_RTK_REWRITE=1` ile opsiyonel). |
| [`config/vscode-settings.patch.json`](config/vscode-settings.patch.json) | `%APPDATA%\Code\User\settings.json` | VS Code arka plan öneri çağrılarını ve her mesaja otomatik açık sekme ekleme kaçaklarını kapatır. |

---

## 8. Global vs. Proje-Özel Katman Ayrımı (`.claude/rules/`)

Global `~/.claude/CLAUDE.md` bilerek **%100 dil ve proje bağımsız** tutulmuştur (TypeScript, Python, Go, Rust, C#, Next.js vb. açtığınız her projede yan etkisiz çalışır).

Belirli bir projeye özgü kuralları (örneğin özel test kapısı betikleri, monorepo demo senkron kuralları veya çok-ajanlı çalışma protokolleri) global dosyaya yazmak yerine **o projenin içine** koyun:

```text
<proje-kök-dizini>/
└── .claude/
    ├── rules/
    │   └── project-local.md      # Yalnız bu projede otomatik yüklenir
    └── skills/
        └── custom-gate/SKILL.md  # Yalnız bu projede görünen özel skill
```

> **İpucu (Ortak Repolarda Görünmezlik):** Takım veya diğer ajanlarla paylaştığınız bir repoda kişisel `.claude/` ayarlarınızın Git'e girmemesi için `.gitignore`'u değiştirmeden `.git/info/exclude` dosyasına `.claude/` satırını ekleyebilirsiniz.

---

## 9. Kaynaktan Derleme (`build.ps1`) ve Manuel Kurulum

### `ClaudeCodeOptimizerSetup.exe` Dosyasını Kaynaktan Derleme
Visual Studio veya harici SDK kurmanıza gerek yoktur; Windows ile gelen `csc.exe` kullanılarak 1 saniyede derlenir:

```powershell
git clone https://github.com/tttalalka/claude-code-token-optimizer.git
cd claude-code-token-optimizer
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

### macOS / Linux (veya Manuel) Kurulum
1. `config/hooks/*.py` → `~/.claude/hooks/`
2. `config/agents/*.md` → `~/.claude/agents/`
3. `config/output-styles/caveman.md` → `~/.claude/output-styles/caveman.md`
4. `config/CLAUDE.md` (veya `CLAUDE.en.md`) → `~/.claude/CLAUDE.md`
5. `config/settings.template.json` içindeki `{{CLAUDE_HOME_POSIX}}` yer tutucusunu `/Users/<ad>/.claude` (veya `/home/<ad>/.claude`) ile değiştirip (`CLAUDE_CODE_GIT_BASH_PATH` satırını macOS/Linux'ta kaldırarak) `~/.claude/settings.json` olarak kaydedin.

---

## 10. Sık Karşılaşılan Tuzaklar ve Çözümleri

| Belirti | Kök Neden | Bu Paketteki Çözüm |
| :--- | :--- | :--- |
| Bloglardaki `autoCompactWindow`, `promptCacheTtl`, `syncClaudeAiSkills` ayarları çalışmıyor | Resmi şemada olmayan uydurma JSON anahtarları | Resmi `env.CLAUDE_CODE_AUTO_COMPACT_WINDOW`, `CLAUDE_AUTOCOMPACT_PCT_OVERRIDE`, `skillOverrides`, `enabledPlugins` kullanıldı ve SchemaStore ile doğrulandı. |
| Windows'ta hook'lar WSL `C:\Windows\system32\bash.exe` yüzünden çöküyor | Yanlış `bash` çözümlemesi ve `jq` eksikliği | `CLAUDE_CODE_GIT_BASH_PATH` otomatik tespit edilir; tüm hook'lar `jq` gerektirmeyen saf Python 3 ile yazıldı. |
| Auto Mode'da `"a hook changed this call's input after auto mode reviewed it"` uyarısı ve çift tur | Auto Mode sunucu sınıflandırıcısı `PreToolUse` kancasından **önce** çalışır; kanca `updatedInput` ile komutu değiştirirse Claude komutu 2. turda yeniden göndermek zorunda kalır (~85k ek token israfı) | `token-guard-bash.py` varsayılan olarak `updatedInput` mutasyonu yapmaz (Auto Mode ile %100 sıfır çakışma); yalnız Auto Mode dışı CLI kullanımında `CLAUDE_ENABLE_RTK_REWRITE=1` ile opsiyonel açılır. |
| Arka plan görev çıktıları (`*.output`) "zaten okundu" diye engelleniyor | Açık NTFS pipe dosyalarında `mtime` gecikmesi | `*.output` ve `/tasks/` yolları okuma önbelleğinden muaf tutuldu. |
| Otonom görev/izleyici turlarında kilit sıfırlanmıyor | Otonom uyandırmalarda `UserPromptSubmit` tetiklenmez | `Stop` hook'u bir sonraki otonom görev için sayaçları temiz şekilde yeniden kurar. |

---

## Gereksinimler

- **İşletim Sistemi:** Windows 10 veya Windows 11 (Sihirbaz `.exe` için; `config/` dosyaları macOS/Linux ile de uyumludur)
- **Python 3.8+:** `PATH` üzerinde `python` komutuyla erişilebilir olmalıdır (fiziksel `PreToolUse` kancaları için)
- **Git for Windows:** `Git\bin\bash.exe` (Claude Code'un Windows kabuğu için)
- **Graphify *(Önerilen)*:** [`safishamsi/graphify`](https://github.com/safishamsi/graphify) (`pip install graphifyy` veya Claude Graphify MCP bağlayıcısı — `settings.json` içinde hazır tanımlıdır)

## Lisans

[MIT License](LICENSE)
