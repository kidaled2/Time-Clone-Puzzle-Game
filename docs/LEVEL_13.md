# Bölüm 13 — Çöken Yol (tasarım taslağı)

Durum: **kullanıcı onayı bekliyor**. Henüz sahne, kod ya da test yok. İşaretler: **[kod]** = depodaki kodda doğrulandı (9–10 Aralık 2026), **[niyet]** = tasarım kararı, uygulanınca doğrulanacak.

## Amaç

Yeni mekanik **çöken karo**: Üzerinde aktör kalmayan karo kısa bir süre sonra düşer ve boşluğa dönüşür. Bölüm üç adımda öğretir:

1. Birinci turda oyuncu dar yoldan geçer ve karoların arkasında çöktüğünü görür.
2. İkinci turda klon aynı yolu yürür ve aynı karoları yıkar. "Geçmişteki ben yolu yıkıyor."
3. Çözüm klona göre sıralama ister. Oyuncu klonun hemen ardından (ya da hemen önünden) geçer. Klonun plakaya varmasını bekleyen oyuncu yolu kaybeder.

Ön koşullar: 1–3 (plaka, kapı, klon kaydı ve tekrarı), 8 (bir klonun uzun bir rotayı yürüdükten sonra plakayı tutması). Kutu, rampa ve rezonans kilidi kullanılmaz. Tek yenilik çöken karodur.

## Kural (çöken karo)

- **Tetik [niyet]:** Yalnız aktörler tetikler (oyuncu ve klonlar aynı kurala uyar). Karo, üzerine aktör adım attığında **çatlar**. Üzerindeki son aktör ayrıldığında **G = 1,0 sn** geri sayım başlar. Süre dolunca karo **çöker**.
- **Doluluk anı [niyet]:** Bir aktörün karoyu tutması, karoya giden adımının **kabul edildiği** anda başlar. Ayrılması da karodan çıkan adımının kabul edildiği anda olur. Fizik tetikleyicisine değil, mantıksal hücreye bakılır; böylece klon ile oyuncu aynı kayıt zamanlarıyla aynı sonucu üretir. Geri sayım, klon tekrarının da kullandığı `Time.time` ile ölçülür; duraklatma sırasında durur.
- **Neden 1,0 sn:** Hemen çökme kuralında iki aktör aynı karoyu asla paylaşamaz. "Klonun önünden geç" ve "arkasından geç" seçenekleri o durumda ortadan kalkar. Süre, adım sayısı yerine zamanla tanımlandı: Klon durursa arkasındaki karolar yine düşer, kural tek bir sayıyla anlatılır. 1,0 sn yaklaşık 4 normal oyuncu adımına (test aralığı 0,24 sn) ve 8 klon adımına (0,125 sn, `moveSpeed: 8f` **[kod]** `LevelResetManager.SpawnClone`) karşılık gelir. Takip etmek için yeterince geniştir. Plakayı beklemek ise her durumda geç kalır (aşağıya bakın).
- **Aynı karoda iki aktör:** Karo, üzerinde aktör olduğu sürece düşmez. Geri sayım sırasında biri karoya adım atarsa sayım iptal olur; çatlak kalır. Son aktör ayrılınca sayım baştan başlar. Aktörler birbirini engellemez: oyuncu ve klon yalnız Wall katmanına çarpar **[kod]** (`IsBlocked` / `IsTargetBlocked`).
- **Boşluğa adım:** Çöken karo, Wall katmanında bir engelleyici açar (kapalı `SlidingDoor` ile aynı yöntem **[kod]**). Ölüm ya da düşme yoktur.
  - Oyuncu: Adım reddedilir, çarpma animasyonu ve `OnMoveBlocked` çalışır. `OnMoveConfirmed` tetiklenmediği için adım kayda da girmez **[kod]** (`MovementRecorder` yalnız `OnMoveConfirmed` dinler).
  - Klon: Adım atlanır, `MarkStepBlocked` ile engelli durum gösterilir. Sonraki kayıtlı adımlar yalnız klonun bulunduğu hücreden bir adım uzaktaysa atılır (`IsOneStepAway`) **[kod]**. Bu yüzden boşluğa takılan klon pratikte turun geri kalanında yerinde bekler. İki kare atlamaz ve boşluktan geçmez.
- **Kutu [kod]:** Kutu karoyu çatlatmaz ve çatlamış karoyu tutmaz; sayımı yalnızca aktörler (oyuncu/klon) durdurur. Karo çöktüğünde mantıksal hücresi o karo olan kutu (itilişi kabul edilmiş ve hâlâ kayan kutu dahil) ≤0,3 sn içinde boşluğa düşer ve tur sonuna kadar oyundan çıkar (çarpıştırıcısı kapanır, itilemez, engellemez); boşluk boşluk olarak kalır. Çökme anında veya sonrasında kutu çökmüş karoya itilemez (`CollapsingTile.IsHoleAt` + `PushableBox.IsBlocked`), iten aktör çarpma görür. Tur başında kutu başlangıç yerine, görünür ve etkin olarak döner. "Kutuyla köprü" (kutunun boşluğa inip yürünebilir zemin olması) bu bölümde yok; Bölüm 14 için açık soru.
- **Reset [niyet]:** Her tur başında `ResetAndStartNextTurn` içinde plakalar, kapılar ve kutularla birlikte bütün karolar sağlam hâle döner. Geri sayımlar ve doluluk listesi silinir, engelleyici kapanır. Zamanlayıcı dolunca sahne zaten yeniden yüklenir.
- **Kat:** Yalnız zemin katında (y = 0,5). Üst katta ya da rampada çöken karo yok.

### Görsel durumlar (yeni renk yok, numara yok, sarı hedef çerçevesi yok)

| Durum | Görünüm (renksiz okunur) |
|---|---|
| Sağlam | Normal zemin gri tonunda, dört parçaya bölünmüş levha. Derzleri belirgin, kenarları pahlı. Düz zeminden şekliyle ayrılır. |
| Çatlak / uyarı | Aktör adım atınca derzlerden kırık çizgiler çıkar; parçalar hafifçe ayrılır ve ~0,04 birim çöker. Geri sayımın son 0,4 sn'sinde parçalar artan sıklıkla titrer. Animasyon kalan süreden hesaplanır, deterministiktir. |
| Çökmüş | Parçalar 0,25 sn içinde aşağı düşüp kaybolur, toz efekti çıkar. Geriye bölümdeki sabit boşluklarla aynı görünen, kenarı kırık bir çukur kalır. Engelleyici animasyon başında, mantıksal çökme anında açılır. |

Ses isteğe bağlıdır (çatlama, düşme); anlam sese ya da renge dayanmaz. Kısa ipucu: **"Karo, üstü boşalınca düşer. Klonunla birlikte geç."**

## Düzen (7×7, yalnız zemin)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z).

```
 z\x  -3   -2   -1    0    1    2    3
  3    E   [c]   .    .    .    .    .
  2    ~    ~    ~    .    ~    ~    .
  1    ~    ~    ~    C    ~    ~    .
  0    ~    ~    ~    C    ~    ~    .
 -1    ~    ~    ~    C    ~    ~    p
 -2    .    .    .    .    .    .    ~
 -3    .    .    .    S    .    .    ~
```

- `S` başlangıç (0,-3). `E` çıkış (-3,3), yeşil.
- `C` çöken karolar (0,-1), (0,0), (0,1): güney alanını kuzey koridora bağlayan tek yol.
- `p` turkuaz plaka (3,-1). `[c]` turkuaz kapı (-2,3); çıkışa giden tek hücre.
- `.` zemin: güney alan z=-3…-2 / x=-3…2, iniş (0,2), kuzey koridor z=3 / x=-3…3, doğu kolu x=3 / z=-1…2.
- `~` sabit boşluk: Çökmüş karoyla aynı görünür ve Wall engelleyicisi vardır. Mekaniğin "sonu" baştan görünür. Tahta kenarında görünmez duvarlar vardır.
- Plaka başlangıca yakın görünür ama (3,-2) ve (2,-1) boşluk olduğu için ona yalnız şeritten, kuzeyden ve doğu kolundan dolanarak ulaşılır. Şeridin ilk karosundan plakaya 11 adım vardır. Kapı ile plaka koridorun iki ucundadır; turkuaz renk eşleşmesi bağlantıyı gösterir.

## Ayarlar

- `LevelConfig_13`: `maxTurns: 2` (1 klon), `nextSceneName: MainMenu`. `LevelConfig_12.nextSceneName` → `Level_13`.
- Zamanlayıcı `turnDuration: 60` (bölüm geneli **[kod]**: `TurnTimer` yalnız 1. turda sıfırlanır). Beklenen çözüm ~10 sn oynanış ve iki reset demektir; 60 sn keşif ve birkaç sıfırlama için pay bırakır.
- Par süresi: Kodda par yok **[kod]**, yalnız en iyi süre var. Hedef rehber değeri ~12 sn **[niyet]**.
- İkinci klon verilmez. Boşa harcanmış bir kayıt sonraki turda da şeridi yıkar; ikinci hak yalnız kafa karıştırır.
- Kamera: 45° eğim, −45° yaw, 0 roll. Yatay ortografik boyut ~5,4. `OrthographicBoardFraming` `minimumWidth` ≈ 10,6 dünya birimi (7×7 köşegeni 9,9 + 0,7 pay) **[niyet]**; L10–12 ile aynı yöntem.

## Çözüm

1. **Tur 1:** `W×6 D×3 S×4`. Şeridi geç (karolar arkandan çöker), kuzey koridorundan doğu koluna dön, plakada dur. CLONE.
2. **Tur 2:** Hemen klonun peşinden `W×6` ile şeridi geç; klonla aranda bir kareden fazla mesafe açma. `A`, (-1,3)'te kapının açılmasını bekle (~1,5 sn). Sonra `A×2` ile çık.

Test (`LevelCompletionTests` biçimi, `StepInterval 0.22`):

```csharp
yield return Move(Key.W, 6);
yield return Move(Key.D, 3);
yield return Move(Key.S, 4);
yield return CloneTurn();
yield return new WaitForSeconds(0.3f);
yield return Move(Key.W, 6);
yield return Move(Key.A);
yield return new WaitForSeconds(1.5f);
yield return Move(Key.A, 2);
yield return ExpectNextScene(/* Level_13 → MainMenu */);
```

### Elle adım adım zamanlama

Adım aralığı Δ ≈ 0,24 sn (1 kare + 0,22). t = 0, 1. turda ilk kabul edilen adım ve 2. turda tur başlangıcıdır **[kod]**.

- **Tur 1:** k. adım t = kΔ'da. (0,-1) karosu 2Δ = 0,48'de boşalır → 1,48'de çöker. (0,0) 0,72 → 1,72; (0,1) 0,96 → 1,96. Oyuncu 1,20'de (0,3)'tedir ve çöküşleri arkasında görür. Plaka adımı 12Δ = 2,88'de.
- **Tur 2 klonu:** Aynı zamanları tekrarlar (0,125 sn'lik adım < Δ, gecikme yok). (0,-1) 0,48'de boşalır. Plakaya 2,88'de adım atar, ~3,0'te varır; kayıt orada bittiği için turun sonuna kadar plakada kalır → kapı açık.
- **Tur 2 oyuncusu:** CloneTurn, R'den sonra ~0,64 sn bekler. Tur ~0,42 sn'de başlar (0,3 + 1 kare + 0,1) **[kod]**. Ek 0,3 sn ile gecikme L ≈ 0,52 olur. Oyuncu k. karoya L + (k−1)Δ'da girer, klon aynı karodan kΔ'da çıkar. Oyuncu klondan 0,28 sn sonra girer (sınır 1,0) → sorun yok. Oyuncunun kendi bıraktığı karolar arkasında çöker, bir zararı olmaz.
- Oyuncu (0,3)'e ~1,72'de, (-1,3)'e ~1,96'da ulaşır. 1,5 sn bekleme ~3,7'ye götürür; kapı ~3,0'ten beri açıktır. `A×2`: (-2,3) kapı hücresi, (-3,3) çıkış.

## Neden çözülebilir, yanlış denemeler neden başarısız

- **Tek başına:** Kapı plakaya bağlı, plaka 13 adım uzakta. Tek aktör ikisini birden yapamaz.
- **"Kapı açılsın, sonra giderim":** Bu, önceki bölümlerdeki alışkanlıktır. Klon (0,-1)'den çıktıktan sonra plakaya en az 11 klon adımı × 0,125 = 1,375 sn'de ulaşır. Bu G = 1,0'dan büyüktür, yani turun 1. kaydı ne kadar hızlı olursa olsun kapı açıldığında (0,-1) çoktan boşluktur **[kod sabitinden türetildi]**. Oyuncu (0,-2)'de boşluğa çarpar, geri dönüş yolu yoktur → Sıfırla.
- **"Önden koş":** Oyuncu klondan 1,0 sn'den fazla öne geçerse karolar klon gelmeden düşer. Klon boşluğun kenarında engelli durum halkasıyla bekler, plakaya hiç varmaz, kapı kapalı kalır. Oyuncu kuzeyde kapının önünde kalır → Sıfırla. Bu ancak 1. tur yavaş kaydedildiyse olur. Klonun hemen önünden geçmek (< 1,0 sn) ise geçerli bir alternatif çözümdür.
- **Tur 1'de şeride girip geri çıkmak:** (0,-1) 1 sn sonra düşer, o tur kuzeye geçilemez. CLONE işe yaramaz bir kayıt üretir, bu yüzden Sıfırla gerekir. Bu, mekaniği ilk saniyede gösteren bir öğrenme anı olarak kabul edildi.
- **Kısayol yok:** (3,-1) plakasına güneyden ((3,-2)) ve batıdan ((2,-1)) boşluk nedeniyle girilemez. Çıkışın tek komşusu kapıdır. Aktörler birbirini taşımaz, itmez.
- **Soft-lock:** Kuzeye geçmiş başarısız bir 2. tur oyuncusu geri dönemez; ekrandaki Sıfırla düğmesi ya da zamanlayıcı ile yeniden başlanır. Bölüm 10'daki geri dönüşsüz inişle aynı sınıftadır.

## Kabul ölçütleri

- Gerçek menüde 13. bölüm düğmesi Level_13'ü açar. 12 → 13 → menü akışı çalışır.
- Klavye ve dokunmatik (kaydırma + ekrandaki CLONE) ile tam çözüm sahneyi tamamlar.
- Kamera 45°/−45°/0'dır. 9:19,5 portrede ve 16:9 yatayda yedi sütun, çıkış, plaka ve şeridin tamamı güvenli alan içinde görünür.
- Üç durum renk filtresi ya da gri tonlamada şekilden ayırt edilir.

### Test listesi (`CollapsingTileTests` + `LevelThirteenTests`)

1. `PlayerLeavingTileCollapsesAfterGrace`: Karoya gir ve çık. 0,9 sn'de karo sağlam, 1,1 sn'de boşluktur. Geri adım reddedilir (konum değişmez, `OnMoveBlocked`).
2. `OccupiedTileDoesNotFall`: 3 sn üstünde durunca karo çatlak kalır, düşmez.
3. `CloneReplayCollapsesTile`: Klon geçtikten 1 sn sonra karo düşer; oyuncunun sonraki adımı engellenir.
4. `CloneBlockedByHoleWaits`: Oyuncu önden koşar, klon (0,-2)'de kalır (`IsBlocked`), plaka bırakılmış ve kapı kapalı kalır. 6 sn boyunca klon (0,-1) ya da ötesinde görülmez.
5. `TileFallsOnlyAfterLastActorLeaves`: Oyuncu ve klon aynı karoda; klon ayrılır, karo düşmez; oyuncu ayrılınca 1 sn sonra düşer.
6. `TurnResetRestoresTiles`: Çökmüş karolar CLONE sonrası sağlam; engelleyici kapalı, sayım yok. Reset sırasındaki ışınlanma/yok etme yeni bir sayım başlatmaz.
7. `BoxCannotBePushedIntoHole` (+ çatlak karo üstündeki kutu karoyla birlikte düşer; bkz. `CollapsingTileTests`).
8. `PauseFreezesCountdown`.
9. `LevelThirteen` tam çözüm (klavye + dokunmatik), menü girişi, 12 → 13 geçişi, "kapıyı bekle" denemesinde oyuncunun (0,-2)'de kalması.

## Uygulama notları

**gameplay-engineer**

- `Assets/Scripts/Mechanics/CollapsingTile.cs`: Durum (Intact/Cracked/Collapsed), `ResetTile()`, Wall katmanında başta kapalı bir `BoxCollider` engelleyici (`SlidingDoor` gibi) ve hücre kaydı (`IsHoleAt(cell)`).
- Doluluk mantıksal tutulmalı: `PlayerMovementController.OnMoveConfirmed` (var **[kod]**) ve klon için yeni bir "adım kabul edildi" olayı (`CloneController` döngüsünde `lastStepBlocked = false` satırının yanı). Fizik tetikleyicisi kullanılırsa adım kabulü ile tetikleyiciye giriş arasında karo düşebilir; ayrıca reset sırasında yok edilen klonlar `OnTriggerExit` göndermez. İkisini de önlemek için ActorId kümesi reset'te temizlenmeli, bilinmeyen çıkışlar yok sayılmalı.
- Çökme anında engelleyiciyi aç. Aynı karede sorgu güvenliği için `Physics.SyncTransforms()` çağır ya da hareket kodunda `IsHoleAt` kontrolü ekle.
- `LevelResetManager`: `allTiles` listesi; `ResetTile()` kutu reset'iyle aynı yerde, oyuncu ışınlandıktan sonra çağrılmalı ya da gecikmiş çıkış olaylarına karşı korunmalı.
- **Build indeksi:** `Level_Tutorial` şu an index 13 (TASKS.md). Level_13 için index (14 mü, yeniden sıralama mı) ve menü düğmesi kararı gerekir.

**visual-artist**

- Dört parçalı levha prefab'ı, çatlak decal'i, düşen parça animasyonu, toz VFX'i ve sabit boşluklarla ortak çukur görünümü.
- Yalnız mevcut nötr zemin tonları. Çatlak parlaması varsa beyaz/nötr emisyon kullanılmalı; turkuaz, mor ve amber plaka/kapı eşleşmesine ayrılmıştır.
- Telefon ölçeğinde çatlak ile sağlam arasındaki fark derz/kırık çizgisi ve çökme ile görünmeli; ince çizgiler 1080p portrede kaybolmamalı.

## Riskler ve açık sorular

1. **G = 1,0 sn** uygun mu? Daha kısası refleks, daha uzunu "kapıyı bekle" yanlışını zayıflatır. 11 adımlık doğu kolu 1,375 sn'lik garantiyi sağlar. G büyürse kolu uzatmak gerekir.
2. **Kutuyla köprü** şimdi mi (kural + kod), yoksa Bölüm 14 ile mi? Öneri: 14. Bu bölümde kutu yok.
3. Sabit boşluklar çökmüş karoyla aynı mı görünsün? Öneri: Evet. Kutu-köprü gelince sabit boşlukların doldurulabilir olup olmadığına ayrıca karar verilmeli.
4. Kısa ipucu nerede gösterilecek (bölüm başı metni, `TutorialGuide` benzeri)? Bölüme özel ipucu altyapısı kodda doğrulanmadı.
5. Build indeksi / Tutorial sırası (yukarıda).
6. Bölüm keşif açısından kolay olabilir: oyuncuların çoğu 2. turda zaten hemen yürür. Bu bir tanıtım bölümü olduğu için kabul edildi; zorluk 14'te kutu köprüsü ve iki klonla artabilir.
