# Klon kimliği ve durum göstergeleri (T5, seçenek "B + durum halkası")

Bu not, [tasarım incelemesindeki](GAME_DESIGN_REVIEW.md) P1 "Klon sırası ve ilerleyişi" işini karşılar. Her klonun ayağının altında şekli farklı ince bir halka olur. Halka aynı anda klonun kimliğini ve oynatma durumunu gösterir. HUD'da klon simgeleri aynı şekilleri kullanır ve küçük bir REC noktası eklenir. Numara kullanılmaz, turkuaz ve mor klon renkleri korunur. Plaka ve kapıların renkleri ve şekilleri değişmez.

> **Güncelleme (10 Aralık 2026):** Kullanıcı isteğiyle HUD klon sayacı T5 öncesi haline döndü: "CLONES" yazısı ve cyan elmas simgeler; şekilli simgeler, sıradaki-klon halesi ve REC noktası kaldırıldı (`CloneIconAtlas`, `HUD_CloneIcons.png` silindi). Aşağıdaki HUD/REC maddeleri artık geçerli değil; zemin halkaları aynen duruyor.

Etiketler: **[kod]** = `main` (f679aac) üzerinde kodda doğrulandı. **[tasarım]** = önerilen davranış, henüz kodda yok.

## Doğrulanmış çalışma zamanı gerçekleri

- **[kod]** `MovementFrame` yalnız kabul edilen hamleleri tutar: `timestamp`, `inputDirection`, `worldPosition`. Bekleme ayrı bir kare değildir, iki zaman damgası arasındaki boşluktur. `MovementRecorder.RecordFrame` damgayı `Time.time - recordingStartTime` olarak yazar.
- **[kod]** `LevelResetManager.StartTurn`: klon varsa kayıt ve bütün klon oynatmaları aynı karede başlar (`recorder.StartRecording()`, `StartActiveCloneReplays()`). İlk turda kayıt `OnPlayerFirstMove` içinde ilk kabul edilen hamlede başlar. `EndTurn` (CLONE) `StopRecording()` çağırır. `HandleLevelCompleted` kaydı durdurmaz, yalnız girdiyi ve sayacı durdurur.
- **[kod]** `CloneController.ReplayCoroutine`: `replayStartTime = Time.time`. Her kare için `replayStartTime + timestamp` anına kadar bekler. Adım üç durumda `continue` ile atlanır: klon kayıttaki önceki karede değil (`IsOneStepAway` yanlış), kutu itilemedi (`TryPush` yanlış) veya hedefte duvar/kapalı kapı var (`IsBlocked`). Başarılı adım satır içinde `1 / moveSpeed` saniyede tween edilir. Döngü bitince `isReplaying = false` olur. Engellenme şu anda hiçbir alanda saklanmıyor.
- **[kod]** Klonlar her turda yeniden doğar (`SpawnClone`, `Clone_1` turkuaz, `Clone_2` mor). Gövde malzemesi yuva başına bir kez kopyalanır ve tekrar kullanılır.
- **[kod]** `CloneCounterUI` simgeleri soldan sağa dizer. Kalan haklar sağdadır; CLONE en soldaki kullanılabilir simgeyi tüketir. Kullanılmış ve kullanılabilir simge yalnız renkle ayrılıyor (`colorAvailable` / `colorUsed`). İki simge de şu anda baklava pip'tir (`HudArtBuilder`).
- **[kod]** Oyuncunun engel çarpması: `bumpDistance = 0.08`, `bumpDuration = 0.1` s, engel yönünde git-gel.
- **[kod]** Zeminde benzer şekiller: L11 plaka sembolleri `LineRenderer`, yarıçap 0.255, çizgi 0.053, plaka üstünde y ≈ 0.14. L11 "baklava" sembolünün köşeleri ızgara eksenlerindedir, bu yüzden −45° kamerada ekranda **kare** görünür. Çıkış portalının yeşil `PortalRing` halkası yarıçap 0.30–0.38, y 0.065.
- **[kod]** `LevelConfig_2.maxTurns = 2`, yani Bölüm 2'de **tek** klon vardır. 3 ve 9'da `maxTurns = 3` (iki klon).

## Durum tanımları [tasarım]

`CloneController` içine sıfır ayırımlı birkaç alan eklenir: `replayStartTime` (alan olur), `replayDuration`, `isStepping`, `lastStepBlocked`, `blockedDirection`, `replayFinished`.

- `replayDuration = frames[^1].timestamp + 1 / moveSpeed` (son adımın bittiği an).
- `progress = Clamp01((Time.time - replayStartTime) / replayDuration)`. Oynatma başlamadıysa 0.
- `isStepping` adım tween'i boyunca doğrudur.
- `lastStepBlocked` sıfırdan farklı yönlü bir kare yukarıdaki üç `continue` dalından biriyle atlanınca doğru olur ve `blockedDirection = isoDirection` yazılır. Başarılı adımda yanlış olur.
- `replayFinished` döngü bitince doğru olur.

Öncelik sırası yukarıdan aşağıya:

| Durum | Koşul | Halka | Gövde |
|---|---|---|---|
| **Bitti** | `replayFinished` | 0.4 s içinde saydamlığı 0'a iner, sonra renderer kapanır. | Değişmez (karar: gövde sönmez). Klon yerinde kalır ve plakayı tutmaya devam eder. |
| **Engelli** | `isReplaying && !isStepping && lastStepBlocked` | Kesikli çizgi: 8 parça, %35 boşluk. Engele girişte bir kez 0.1 s, 0.08 birimlik git-gel sarsıntı (`blockedDirection` yönünde, oyuncu çarpmasıyla aynı). Halkanın o yöne bakan kenarında 0.25 s parlak bir çentik (`!` darbesi) görünür. | Değişmez. |
| **Bekliyor** | `isReplaying && !isStepping && !lastStepBlocked` (ilk damgadan önceki süre dahil) | Düz çizgi. 1.6 s periyotla yumuşak nefes: çizgi alfası 0.6↔1.0, genişlik ×1.0↔1.15. | Değişmez. |
| **Oynuyor** | `isStepping` | Düz ve sabit parlaklıkta, nefes yok. | Mevcut adım parlaması. |

İlerleme yayı bütün etkin durumlarda (`!replayFinished`) çizilir ve zamanla dolar. Bekleme sırasında da dolmaya devam eder; böylece oyuncu klonun ne zaman biteceğini kestirebilir (L2'deki ilk kapı penceresi). Tur değişiminde klonlar yok edilip yeniden doğduğu için halka durumu taşınmaz; doğuşta `progress = 0`, durum Bekliyor olur.

## Çizim [tasarım]

- **Tek mesh, tek malzeme:** Klon başına bir yassı quad (0.95 × 0.95 birim) ve tek bir prosedürel (SDF) unlit şeffaf shader. Şekil, yay, kesik, nefes ve çentik shader parametreleridir. Yuva başına bir malzeme `LevelResetManager` tarafından bir kez oluşturulur (gövde malzemesindeki gibi). Değerler önbelleğe alınmış `Shader.PropertyToID` ile her karede `SetFloat`/`SetVector` olarak yazılır.
- **Konum:** Aktörün çocuğudur ve onunla hareket eder. Aktörün ayak yüksekliği + 0.03'te durur, bu yüzden üst katta ve kutu üstünde de doğru katta görünür. Derinlik testi açık, yazma kapalı; z-fighting olmaz.
- **Şekiller (ekranda nasıl görüneceğine göre):**
  - Klon 1, turkuaz **daire:** merkez çizgi yarıçapı 0.42, çizgi 0.04.
  - Klon 2, mor **baklava:** ızgara eksenine hizalı bir kare, yarı kenar 0.30, köşe yuvarlatma 0.04, çizgi 0.04. −45° kamerada ekranda baklava görünür; HUD simgesi de aynı ekran şeklini kullanır.
- **İlerleme yayı:** Halkanın iz kısmı %40 alfayla bütün şekli çizer. Dolu kısım %100 alfayla ekranın en üst noktasından saat yönünde `progress` kadar ilerler. Baklavada ilerleme çevre uzunluğuna göre parametrelenir. Yayın ucunda 0.06 boyunda küçük, parlak bir uç işareti olur; ilerleme gri tonlamada renk yerine uzunlukla okunur.
- **Renk:** Klonun rim rengi (turkuaz/mor) ve bunun %40 koyu bir dış konturu. Kontur, halkanın açık ve koyu zeminde gri tonlamada seçilmesini sağlar.
- **Plaka ve portal şekillerinden ayrım:** L11 sembolü 0.255 yarıçaplı ve 0.053 kalınlığındadır, portal halkası 0.30–0.38 yarıçaplıdır. Klon halkası daha büyük (0.42) ve daha incedir (0.04). Her zaman bir aktörün altındadır, onunla hareket eder ve hiçbir zemin sembolünde olmayan kısmi ilerleme yayını taşır. L11'in "baklava" sembolü ekranda kare göründüğü için klon 2'nin ekran baklavasıyla karışmaz. Halka karo kenarına (0.5) değmez, bu yüzden kutu hedefi çerçevesi gibi okunmaz.
- **HUD simgeleri:** Sol simge daire (klon 1), sağ simge baklava (klon 2). Kullanılabilir simge dolu, kullanılmış simge yalnız ince konturdur; gri tonlamada da ayrılır. Sıradaki simge (CLONE'un tüketeceği en soldaki kullanılabilir simge) ×1.15 boyda ve beyaz bir dış konturla çizilir. Sprite yalnız tur değişiminde değişir.
- **REC noktası:** HUD'da CLONE sayacının yanında küçük bir nokta ve "REC" yazısı. Kayıt sürerken dolu kırmızımsı bir daire, kayıt yokken boş bir kontur olur. Animasyon yoktur, böylece canvas her karede yeniden kurulmaz. Ayrı mekanik rengi olmadığı için kırmızı kullanılabilir; okuma dolu/boş ayrımına dayanır.
  - Koşul: `recorder.IsRecording` (yeni salt okunur özellik). 1. turda ilk kabul edilen hamlede yanar. Sonraki turlarda `StartTurn` ile yanar. CLONE'a basınca (`EndTurn`) söner.

## Kabul kontrolleri

Her kontrol klavye ve dokunmatik girdiyle yapılır. Çekimler Game View'da Pixel 5 portre (1080×2400) ve 1920×1080 yatayda, ses kapalı ve gri tonlama (luminans) ile alınır.

1. **Bölüm 2 (1 klon), 2. tur:** İlk plakada yaklaşık 3 s bekleyen bir kayıtla (`LevelCompletionTests` rotası). t ≈ 1.5 s'de klon plakada durur; halka düz, yay kısmen dolu, uç işareti görünür. 0.8 s arayla alınan iki çekimde halka parlaklığı farklıdır (nefes). Klon yürürken alınan çekimde nefes yoktur.
2. **Bölüm 2, kayıt sonu:** Son damgadan 0.5 s sonra halka görünmez. Klon plakada kalır ve kapı açık durur; klon çekimde canlı oyuncudan daha sönüktür ama tahtadan ayırt edilir.
3. **Bölüm 3, 3. tur:** İki klon aynı karede görünür. Gri tonlamalı tek çekimde daire ve baklava halkaları adlandırılabilir. HUD'daki iki simge kontur halindedir ve şekilleri halkalarla eşleşir.
4. **Bölüm 3, 2. tur:** HUD'da sol daire kontur (kullanılmış), sağ baklava dolu ve büyütülmüş (sıradaki) görünür.
5. **REC:** Bölüm 3 1. turda hamleden önce REC boş, ilk hamleden sonra dolu. 2. turun ilk karesinde, hamle yapılmadan REC dolu. CLONE'a basınca boş.
6. **Bölüm 9, 3. tur, engelli:** `ReplayRulesTests` düzeneğindeki gibi bir test kapısı klon 1'in yolunda kapalı tutulur. Halka kesikli olur, 0.1 s içinde engel yönünde sarsılır ve o kenarda çentik yanar. Klon kaydındaki yola dönünce halka düz çizgiye geri döner. Klon iki kare atlamaz.
7. **Bölüm 9, iki klon birden bitmiş:** İki halka da kaybolur, gövdeler sönüktür, oyuncu çıkışa ulaşabilir.
8. **Okunurluk:** 1080×2400 portrede (orto ≈ 7.6) halka çizgisi en az 3 px kalınlıktadır ve hiçbir plaka veya kapı simgesini tamamen örtmez. L11'de klon bir daire plakasında dururken sembol halkanın içinde ayrı görünür.
9. **Kadraj:** Halka 0.95 birimlik quad içinde kalır ve aktörün karesini aşmaz. Mevcut `OrthographicBoardFraming` kapsamı (portrede en az 10.6 birim genişlik) değişmez.

## Performans sınırları

- Klon başına en fazla **+1 çizim** (T3 sonrası klon başına 2 çizimden 3'e). Bölüm 9'da iki klonla **≤ 120 batch** (sırt modülüyle 118; halkalarla 120, tekrar sırasında izler yüzünden 122'ye kadar). Bitmiş klonun halka renderer'ı kapanır.
- HUD: REC noktası ve simge sprite'ları mevcut HUD atlası/canvas'ıyla toplu çizilir; en fazla +1 batch. Canvas yalnız durum değişiminde kirlenir.
- **0 B GC/kare:** Durum ve shader parametreleri `LateUpdate` içinde hesaplanır (adım parlamasıyla aynı yaklaşım). Durum değişiminde coroutine, DOTween dizisi, lambda ya da string yoktur. Profiler GC Alloc sütunu, Bölüm 9 3. turda 300 kare boyunca 0 B olmalıdır.
- `MaterialPropertyBlock` kullanılmaz; yuva malzemesi SRP Batcher uyumluluğunu korur.

## Test ihtiyacı

`CloneStateTests` (PlayMode, henüz yazılmadı; durumlar şimdilik ekran görüntüleriyle doğrulandı): sentetik karelerle Bekliyor → Oynuyor → Bitti geçişleri; kapalı kapıyla Engelli ve yola dönüş; `progress` değerinin son damgada 1 olması; REC'in 1. turda ilk hamlede, 2. turda tur başında yanması ve `EndTurn` ile sönmesi; iki klonun doğru şekil parametresini alması. Mevcut 1–12 çözümlerinin değişmeden geçmesi.

## Riskler ve açık sorular

- **Bitmiş ama plaka tutan klon:** Kayıtların çoğu plakada biter (L1, L3). Sönük gövde "devre dışı" gibi okunabilir. **Karar:** gövde sönmez, yalnız halka kaybolur.
- **Engelliyken biten kayıt:** Bitti önceliklidir, kesikli halka kaybolur. Klonun kaydından saptığı bilgisi o anda kaybolur. **Karar:** Bitti öncelikli kalır.
- **Sürekli engel:** Ardışık atlanan her kare sarsıntıyı yeniden tetikler; sık damgalı kayıtlarda titreme gibi görünebilir. **Karar:** sarsıntı yalnız engele girişte bir kez oynar.
- **Son tur REC:** Son turda CLONE yok ama kayıt kodda yine sürüyor. **Karar:** REC son turda gizlenir.
- **Baklava ve karo:** Izgaraya hizalı kare, ekranda karo kenarına paralel durur. Yarı kenar 0.30 ve yuvarlatılmış köşeler karo vurgusu izlenimini azaltır; Bölüm 4–6 üst katında ayrıca bakılmalı.
- **Doğuş anı:** İki klon aynı başlangıç karesinde doğar ve halkalar üst üste biner. Daire ve baklava farklı yarıçaplarda kesişir; ilk adıma kadar okunurluk düşük kalabilir.
- **Kırmızı REC:** Kırmızı bugün mekanik rengi değil; ileride yeni bir mekanik kırmızı alırsa REC rengi gözden geçirilmeli.
- Bölüm 2'de iki klon yoktur; kontrol 1–2 tek klonla yapılır.

## Uygulanan son değerler (T5)

Ana oturum kararları uygulandı: bitmiş klonun gövdesi sönmez, yalnız halkası 0.4 s'de kaybolur. Sarsıntı ve çentik klon engelli duruma girdiği anda bir kez oynar; engelliyken kayıt biterse Bitti gösterilir. REC son turda (CLONE hakkı kalmayınca) gizlenir. Aynı karedeki iki klon için kaydırma yoktur.

- **Kod:** `CloneController` alanları `replayStartTime`, `replayDuration`, `isStepping`, `lastStepBlocked`, `blockedDirection`, `replayFinished`; özellikler `Progress`, `IsReplaying`, `IsStepping`, `IsBlocked`, `IsFinished`, `BlockedDirection`. Özel `IsBlocked(Vector3)` metodu `IsTargetBlocked` oldu. `MovementRecorder.IsRecording` eklendi. Oynatma kuralları değişmedi.
- **Halka:** `Assets/Scripts/VFX/CloneStatusRing.cs`, `Assets/Shaders/CloneStatusRing.shader` (`TimeClone/CloneStatusRing`, Transparent+20), `Assets/Materials/Clones/CloneStatusRing.mat`, `Assets/Models/Player/CloneStatusRingQuad.asset` (0.95 × 0.95). `Temporal Echo/Art/Build Clone Status Ring` (`CloneRingBuilder`) klon prefabına `StatusRing` çocuğunu ekler. Yuva malzemesi `CloneStatusRing` içindeki statik önbellekte tutulur, `LevelResetManager` değişmedi.
- **Ölçüler:** yükseklik aktör pivotundan −0.35 (dünya y 0.15, plaka vurgusunun 0.13 üstü). Daire r 0.42, baklava yarı kenar 0.30, köşe 0.04, çizgi 0.04, dış kontur 0.018 (renk × 0.4 × 0.5), yoğunluk 1.6. **İz alfası 0.4** (nottaki 0.25 yerine: mor baklava gri tonlamada fazla sönüktü). Uç işareti 0.06, kesik 8 parça %36 boşluk, çentik ±25°. Renkler: klon 1 (0.25, 0.95, 1), klon 2 (1, 0.32, 0.9).
- **HUD:** `HUD_CloneIcons.png` (4 × 2 hücre, 64 px; `CloneIconAtlas`). Simgeler ve REC noktası aynı dokuyu `RawImage.uvRect` ile örnekler. Kullanılmış simge kontur ve alfa × 0.8, sıradaki simge × 1.15 ve beyaz hale. REC noktası 24 px, CLONE etiketinin altında.
- **Ölçüm (Bölüm 9, Mobile_RPAsset, 1280×720, iki boşta klon):** halkasız 118 batch / 40 SetPass, halkalı 120 / 40. Oynatma sırasında 120–122 / 41–43 (iz şeritleri dahil). PlayerLoop GC 295 karede 0 B.
