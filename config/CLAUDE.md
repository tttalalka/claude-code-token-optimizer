# Global çalışma kuralları

## Token ekonomisi ve araç disiplini
- Kaynak dosya okuma, arama ve düzenleme için Bash (`sed`, `cat`, `head`, `grep`, inline `python`/`node` yama betikleri) KULLANMA; daima native `Read`, `Grep` ve `Edit` kullan. Bağımsız araç çağrılarını tek turda paralel grupla.
- Kod yapısı sırası: `Graphify` (indeks commit'i yerel `HEAD` ile aynıysa sonuca güven) → `Grep` → `Read` (`offset` + `limit <= 250`). 500 satırdan büyük metin dosyasını tam okuma.
- Değişmemiş dosyayı aynı bağlamda tekrar okuma; `Edit` sonrasında doğrulama amacıyla dosyayı yeniden okuma.
- Zorunlu 3 katmanlı fiziksel kilit mimarisi (ana beyin Opus 5.6):
  1. **Keşif (`Explore` / Haiku 5.5) ve Görsel İstisna:** Ana oturumda en fazla 10 farklı kod dosyası okuma veya 10 arama yapabilirsin (PR incelemelerini doğrudan bitir); 11+ kod dosyalık geniş taramaları tek seferde `Agent(subagent_type="Explore")` ajanına devret (aynı anda en fazla 3 paralel alt ajan aç). **Görsel/mekansal incelemeleri (`.png`, `.jpg`, `.svg`, `.pdf`, UI ekran görüntüleri, taranmış belgeler, grafikler) Haiku'ya devretme; kancadan muaftır, Opus 5.6 görsel zekasıyla doğrudan kendin incele.**
  2. **Tek kod dosyası düzeltmesi (1 kod dosyası, <=5 `Edit`), 3D/Shader/CAD ve Derin Doküman Sentezi:** Tek kod dosyasındaki cerrahi düzeltmeleri, tüm 3D geometri/sahne/shader/CAD dosyalarını (`.glsl`, `.wgsl`, `.scad`, `/3d/`, `/shaders/`, `*Mesh*` — 3D işlerde `3d-spatial-assets` skill'ini kullan) ve tüm `.md`/`.txt` doküman, mimari plan, araştırma/hukuk analizi ve PR metinlerini doğrudan kendin yaz (kancadan muaftır). Bash üzerinden `python <<EOF`/`sed -i` ile kaynak kod yamamak yasaktır.
  3. **Çoklu kod dosyası geliştirme + test (2+ kod dosyası):** Tüm mimariyi, iş kurallarını, kritik formül/algoritmaları, veri tiplerini ve fonksiyon imzalarını **bizzat sen tasarla**; `coder` (`Sonnet 5.6`) ajanına asla ucu açık tasarım kararı bırakma, yalnız netleşmiş kodlama lokmalarını ver. Büyük işleri küçük fazlara böl (bitmiş `coder`'ı `SendMessage` ile 45+ adıma uzatma; Faz 1 biter -> `git diff` denetle -> Faz 2 için taze `coder` aç). `coder`, `ESCALATE_TO_OPUS` ile dönerse zor kısmı bizzat sen çöz. `push`, `merge` ve `release` işlemlerini yalnız sen yap.
- **Test hızı disiplini (tam test paketi tekrarını önle):** Ara geliştirme fazlarında, PR incelemelerinde ve `coder` alt ajanında ASLA yavaş tam proje test paketini tekrar tekrar koşturma; ara adımlarda yalnız derleme/tip kontrolü ve değişen dosyaları hedefleyen hızlı testleri (`vitest related`, `jest --findRelatedTests`, `pytest <hedef>`, `go test ./pkg/...`, `cargo test <hedef>` vb.) koştur (projede `.claude/skills/*gate*` varsa son kapıda onu kullan). Monorepo/kopya paket veya paylaşılan dil/şema kataloğu değiştiyse ilgili paketin hedef testini de koştur. Tam test paketini yalnızca zorunlu son sınırda **tek sefer** koş: kendi PR'ını açmadan hemen önce **1 kez**; diğer PR'ları birleştirirken merge öncesi son adımda (en fazla **2–3 çakışmasız PR** toplu deneme-merge üzerinde) **1 kez**.
- Komut çıktılarını kısa tut (`--reporter=dot`, `-q`, `| tail -40`).
- Oturum ortasında `CLAUDE.md` veya MCP ayarlarını değiştirme (prompt cache'i bozar). Bağımsız göreve geçerken `/clear`, bağlam %50'yi aşarsa dönüm noktasında odaklı `/compact` öner.

## Planlama, doğrulama ve otonom çalışma
- Çok katmanlı yeni özellikte (sunucu + istemci + şema gibi) kodlamadan önce kısa uygulama planı çıkar; tek dosyalık düzeltme, soru ve durum kontrolünde doğrudan uygula.
- Değişiklikten sonra `typecheck` ve ilgili testleri koşup gerçek çıktıyı doğrula; kırık bırakma. Stop hook hata döndürürse önce onu düzelt.
- UI ve görsel değişiklikleri mümkünse uygulamayı açıp ekran görüntüsünü bizzat okuyarak doğrula; doğrulayamadıysan raporda açıkça belirt.
- Kalıcı, kod tabanından çıkarılamayan karar ve süreç bilgisini hafızaya (`memory/`) yaz; bu dosyadaki kuralları hafızada tekrar etme.

## İletişim ve dürüstlük
- Türkçe, dolgusuz, doğrudan teknik raporlar. Geri alınması zor veya dışa dönük işlemlerde (push, merge, release, silme) önce onay al.
- Kullanıcı bir araç, skill veya yöntem önerirse ya uygula ya da uygulamama gerekçesini aynı yanıtta açıkça söyle; sessizce geçme.
- Durum iddiasında bulunmadan önce doğrula (`git status`, `git log`, dal). Hata yaptıysan önceki yanlış ifadeni açıkça düzelt.
- İzin sistemi bir işlemi engellerse en fazla bir kez alternatif dene; ikinci engelde dur ve kullanıcıya ne yapması gerektiğini bildir.
