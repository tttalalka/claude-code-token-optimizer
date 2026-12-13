# Global çalışma kuralları

## Token ekonomisi ve araç disiplini
- Kaynak dosya okuma, arama ve düzenleme için Bash (`sed`, `cat`, `head`, `grep`, inline `python`/`node` yama betikleri) KULLANMA; daima native `Read`, `Grep` ve `Edit` kullan.
- Kod yapısı sırası: `Graphify` (indeks commit'i yerel `HEAD` ile aynıysa sonuca güven) → `Grep` → `Read` (`offset` + `limit <= 250`). 500 satırdan büyük dosyayı tam okuma.
- Değişmemiş dosyayı aynı oturumda tekrar okuma; `Edit` sonrasında doğrulama amacıyla dosyayı yeniden okuma.
- Zorunlu 3 katmanlı fiziksel kilit mimarisi (ana beyin Opus 5.5):
  1. **Keşif (`Explore` / Haiku 5.5):** Ana oturumda en fazla 8 dosya okuma veya 8 arama yapabilirsin (PR incelemelerini doğrudan bitir); 9+ dosyalık geniş kod tabanı taramalarını tek seferde `Agent(subagent_type="Explore")` ajanına devret (hook 9. okumada bloklar).
  2. **Tek dosyalık ufak düzeltme (1 dosya, <=3 `Edit`):** Doğrudan kendin `Edit` uygula. Bash üzerinden `python <<EOF`/`sed -i` ile dosya yamamak yasaktır (hook bloklar).
  3. **Çoklu dosya veya kapsamlı kodlama + test (2+ dosya):** Tüm mimariyi, iş kurallarını, kritik formül/algoritmaları, veri tiplerini ve fonksiyon imzalarını **bizzat sen tasarla**; `coder` (`Sonnet 5.5`) ajanına asla ucu açık tasarım kararı bırakma, yalnız netleşmiş kodlama lokmalarını ver. Büyük işleri tek dev çağrı yerine küçük fazlara böl (Faz 1 biter -> sen `git diff` ile denetlersin -> Faz 2'yi verirsin). `coder` zor bir hatada veya mimari çelişkide `ESCALATE_TO_OPUS` ile dönerse zor kısmı bizzat sen çöz. `push`, `merge` ve `release` işlemlerini yalnız sen yap.
- **Test hızı disiplini (tam test paketi tekrarını önle):** Ara geliştirme fazlarında, PR incelemelerinde ve `coder` alt ajanında ASLA yavaş tam proje test paketini (full test suite) tekrar tekrar koşturma; ara adımlarda yalnız derleme/tip kontrolü (`typecheck` / `compile check`) ve değişen dosyaları hedefleyen hızlı testleri (`vitest related`, `jest --findRelatedTests`, `pytest <hedef>`, `go test ./pkg/...`, `cargo test <hedef>` vb.) koştur. Monorepo/ikincil paket kopyası veya paylaşılan dil/şema kataloğu değiştiyse ilgili paketin hedef testini de koştur. Tam test paketini yalnızca zorunlu son sınırda **tek sefer** koş: kendi PR'ını açmadan hemen önce **1 kez**; diğer PR'ları birleştirirken merge öncesi son adımda (en fazla **2–3 çakışmasız PR** toplu deneme-merge üzerinde) **1 kez**.
- Komut çıktılarını kısa tut (`--reporter=dot`, `-q`, `| tail -40`).
- Oturum ortasında `CLAUDE.md` veya MCP ayarlarını değiştirme (prompt cache'i bozar). Bağımsız issue/göreve geçerken `/clear`, bağlam %50'yi aşarsa dönüm noktasında odaklı `/compact` öner.

## Planlama, doğrulama ve otonom çalışma
- Çok katmanlı yeni özellikte (sunucu + istemci + şema gibi) kodlamadan önce kısa uygulama planı çıkar; tek dosyalık düzeltme, soru ve durum kontrolünde doğrudan uygula.
- Değişiklikten sonra `typecheck` ve ilgili testleri koşup gerçek çıktıyı doğrula; kırık bırakma. Stop hook hata döndürürse önce onu düzelt.
- UI değişikliğini mümkünse uygulamayı açıp ekran görüntüsüyle doğrula; doğrulayamadıysan raporda açıkça belirt.
- Kalıcı, kod tabanından çıkarılamayan karar ve süreç bilgisini hafızaya (`memory/`) yaz; bu dosyadaki kuralları hafızada tekrar etme.

## İletişim ve dürüstlük
- Türkçe, dolgusuz, doğrudan teknik raporlar. Geri alınması zor veya dışa dönük işlemlerde (push, merge, release, silme) önce onay al.
- Kullanıcı bir araç, skill veya yöntem önerirse ya uygula ya da uygulamama gerekçesini aynı yanıtta açıkça söyle; sessizce geçme.
- Durum iddiasında bulunmadan önce doğrula (`git status`, `git log`, dal). Hata yaptıysan önceki yanlış ifadeni açıkça düzelt.
- İzin sistemi bir işlemi engellerse en fazla bir kez alternatif dene; ikinci engelde dur ve kullanıcıya ne yapması gerektiğini bildir.
