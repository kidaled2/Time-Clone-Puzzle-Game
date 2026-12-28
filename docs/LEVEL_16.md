# Bölüm 16 — Pencere Açık (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T12). Mekanik: [MECHANIC_TIMED_SWITCH](MECHANIC_TIMED_SWITCH.md). **[kod]** = depoda doğrulandı (`ff97bea`), **[niyet]** = uygulanınca doğrulanacak.

## Amaç

Zamanlı anahtarı tek başına tanıtır. Yeni fikir tek: **anahtar kapıyı birkaç saniye açar.**

- Anahtar kapıdan çok uzaktadır. Oyuncu basıp geri koşarsa kapı yüzüne kapanır. Bu ilk deneme, kuralı halkanın boşalmasıyla gösterir.
- Bu başarısız tur yine de doğru bir klon kaydıdır, çünkü klon anahtara aynı anda basar. 2. turda oyuncu kapının önünde bekler ve pencere açılınca geçer. L1'in "klon tutar, sen geç" fikrinin zamanlı hâlidir.
- Ön koşul: 1 (plaka ve kapı, klon), 13 (sabit boşluk görünümü). Kutu, rampa ve çöken karo yoktur.

## Düzen (7×5, yalnız zemin, y = 0,5)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z). Tahta merkezi (0,0).

```
 z\x  -3  -2  -1   0   1   2   3
  2    T   .   .   .   .   .   .
  1    ~   ~   ~   ~   ~   ~   .
  0    .   .   .   .   .   .   .
 -1    .   ~   ~   ~   ~   ~   ~
 -2    .   .   .   S   .  [c]  E
```

- `S` başlangıç (0,−2). `E` çıkış (3,−2), yeşil. Komşuları: kapı (2,−2) ve boşluk (3,−1). Çıkışa yalnız kapıdan girilir.
- `T` turkuaz zamanlı anahtar `CyanSwitch` (−3,2), `switchId = Switch_1`, **N = 2,0 sn**. Kuzey şeridinin çıkmaz ucundadır.
- `[c]` turkuaz zamanlı kapı `CyanDoor` (2,−2), `SlidingDoor`, anahtarın `pairedDoor`'u. Kapının üst kenarında sayaç şeridi vardır.
- `.` zemin. `~` sabit boşluk (L13 görünümü, Wall engelleyicisi **[kod: LEVEL_14 notu]**). Tahta kenarında görünmez duvar.
- **Mesafeler:** S→T 19 adım (`A×3 W×2 D×6 W×2 A×6`). T→kapı 21 adım (kapı girişi 21. adım). S→kapı 2 adım.

## Ayarlar

- `LevelConfig_16`: `levelName: Level_16`, `levelIndex: 16`, `maxTurns: 2` (1 klon), `nextSceneName: Level_17`, `nextSceneIndex: 18`.
- `LevelConfig_15`: `nextSceneName: Level_16`, `nextSceneIndex: 17` (bugün `MainMenu`/0 **[kod]**).
- `TurnTimer.turnDuration: 60`. Sayaç bölüm geneli tutulur ve yalnız 1. turda sıfırlanır **[kod]**. Beklenen çözüm ~11 sn sürer (tur 1 ~5 sn, tur 2 ~6 sn). Kalan süre birkaç yarış denemesine yeter.
- Par rehberi ~12 sn. Kodda par yoktur, yalnız en iyi süre tutulur **[kod]**.
- Neden 1 klon: Roller iki tanedir (anahtara basan, geçen). N = 2,0 sn bu bloğun en geniş penceresidir.

## Çözüm

1. **Tur 1:** `A×3 W×2 D×6 W×2 A×6`. Yılan yolu boyunca T'ye git ve bas. CLONE. Geri koşup başarısız olduktan sonra CLONE'a basmak da geçerlidir, çünkü klonun basış zamanı değişmez.
2. **Tur 2:** `D` ile (1,−2)'ye geç ve kapının önünde bekle. Klon ~4,7 sn'de T'ye basar ve kapı açılır. `D` ile kapıya, `D` ile çıkışa geç.

### Test dizisi (`LevelSixteenTests`, `LevelFifteenTests` biçimi)

```csharp
// Tur 1
yield return Move(Key.A, 3);
yield return Move(Key.W, 2);
yield return Move(Key.D, 6);
yield return Move(Key.W, 2);
yield return Move(Key.A, 6);
AssertCell(player, -3, 2);
Assert.That(cyanDoor.enabled, Is.False, "The switch opens the door.");
yield return StartCloneTurn();
AssertCell(player, 0, -2);
Assert.That(cyanDoor.enabled, Is.True, "Turn reset closes the door.");
// Tur 2
yield return Move(Key.D);
AssertCell(player, 1, -2);
yield return WaitUntilOpen(cyanDoor, 7f);       // klon ~4,6–4,9 sn'de basar
yield return Move(Key.D);
AssertCell(player, 2, -2);
yield return Move(Key.D);
// Level_16 → Level_17 (≤ 4 sn içinde aktif sahne "Level_17")
```

### Zamanlama (Δ = test adım aralığı ≈ 0,255–0,27 sn **[kod: Move = 2 kare + 0,24 sn; L14 ölçümü 0,255]**)

- Tur 2, CLONE'dan ~0,42 sn sonra başlar. `StartCloneTurn` tur başından ~0,03 sn sonra döner **[kod]**.
- Klonun basışı P = 18Δ ≈ 4,59–4,86 sn (tur başından). 1. turda kayıt ilk kabul edilen adımda `t = 0` ile başlar **[kod]**.
- Oyuncu (1,−2)'ye ~0,03'te varır ve ~4,6 sn bekler. Açılıştan 1–2 kare sonra kapıya girer (~P + 0,03). Pencere P + 2,0'da biter. **Pay ≈ 1,9 sn.**
- Oyuncu kapı hücresine girdikten sonra kapı onu bekler (Holding), ezilme olmaz.

## Neden çözülebilir, yanlış denemeler neden başarısız

1. **Tek başına yarış (asıl yanlış deneme):** T'ye bas ve geri koş. Kapı girişi basıştan 21 adım sonradır. Mutlak en hızlı girdiyle bile süre 21 × 0,125 = 2,63 sn'dir (adım animasyonu **[kod: movementSpeed 8]**, hareket sırasında girdi düşer **[kod]**). 60 fps'te ≥ 2,8 sn sürer. Pencere 2,0 sn'dir, **pay ≥ 0,63 sn.** Oyuncu yolun yarısındayken halkanın söndüğünü ve kapının kapandığını görür, (1,−2)'de kapıya çarpar. Bu deneme kayıt olarak işe yarar: CLONE'a basınca çözüm turuna geçilir.
2. **Tur 2'de anahtara kendin gitmek (1. tur alışkanlığı):** Oyuncu T'ye klondan sonra varır ve yeniden basar. Pencere onun basışından başlar, sonra 1. deneme gibi yarışı kaybeder. Klonun penceresi oyuncu yoldayken açılıp kapanmıştır.
3. **Kısayol kontrolü:**
   - **Klonu izlemek:** 2. deneme ile aynıdır, başarısız olur.
   - **Hiç kıpırdamamak:** Tur 1 boşsa kapıyı açan kimse olmaz.
   - **Erken davranmak:** Kapı açılmadan atılan adım reddedilir, kayda girmez **[kod]**. Oyuncu tekrar dener.
   - **Geç kalmak:** Klon basışından 2,0 sn sonra kapı kapanır. Başlangıçtan bile 2 adım yeter.
   - **Kapı takozu:** Tur 1'de kapıya girilemez, bu yüzden klon kapı hücresinde duramaz.
   - **Kapalı kapıya giden klon adımı:** Kayıtta kapı hiç geçilmediği için böyle bir adım yoktur.
4. **Soft-lock yok:** Her durumda yürünebilir. Yanlış tur ekrandaki Sıfırla düğmesiyle ya da sayaçla geri alınır.

## Kabul ölçütleri

- Menüde `LevelButton_16`, build indeksi **17**'yi açar. Sayfalama (T11) ile 2. sayfada yer alır. 15 → 16 → 17 akışı çalışır.
- Klavye ve dokunmatik (kaydırma ve ekrandaki CLONE) ile tam çözüm Level_17'ye geçer.
- Yarış denemesinde oyuncu (1,−2)'de kalır ve kapı collider'ı açıktır (kapı kapalı).
- Kamera 45°/−45°/0 **[kod: kural]**. `OrthographicBoardFraming.minimumWidth` **9,4** (L15 değeri **[kod]**; 7×5'in köşegen izdüşümü (7+5)/√2 ≈ 8,5 + pay). 9:19,5 portrede ve 16:9 yatayda anahtar, kapı, çıkış ve üç şerit güvenli alanda görünür.
- Gri tonlamada anahtar yuvarlak düğme ve dilimli halkasıyla, kapı üst kenar şeridiyle okunur. Halka ile şeridin aynı anda boşalması ikisini renksiz eşler.

### Test listesi (`LevelSixteenTests`)

1. `MenuSelectionLoadsLevelSixteen`: `SelectFromMenu(16)`, oyuncu (0,−2).
2. `KeyboardWaitAtTheDoor` ve `TouchWaitAtTheDoor`: yukarıdaki dizi, sonunda `Level_17`.
3. `RacingBackFromTheSwitchIsTooSlow`: Tur 1'de T'ye bas, `MoveAt(D,6,0.15) S×2 A×6 S×2 D×4` ile (1,−2)'ye koş, sonra `D`. Beklenen: oyuncu (1,−2)'de, collider açık. Payı ölç: kapı kapanışı ile oyuncunun (1,−2)'ye varışı arasındaki fark ≥ 0,4 sn olmalı.
4. `PressingTheSwitchYourselfInTurnTwoFails`: Tur 1 doğru. Tur 2'de oyuncu da T'ye yürür ve aynı yarışı yapar. Beklenen: (1,−2)'de çarpar.
5. `LevelFifteenTests.Solve`: sonda beklenen sahne `Level_16` olur (mevcut test değişir).
6. Mekanik testleri `TimedSwitchTests` bu sahnede koşar (bkz. mekanik notu).

## Uygulama notları

**gameplay-engineer**
- `Assets/Scenes/Level_16.unity`, `_LevelTemplate`'ten ya da L15'ten türetilir. Rampa, kutu ve çöken karo kaldırılır. Boşluklar L13'teki sabit boşluk prefab'ıyla kurulur.
- Build sırası: `Level_16` indeks **17** **[kod: CLAUDE.md §2]**. Zincir L15 → L16 → L17 → L18 → MainMenu.
- Diorama tabanı, motes ve HUD yalnız yeni sahnelere eklenir. Numara işareti ve sarı çerçeve yok.

**visual-artist:** `TimedSwitchBuilder` ile anahtar prefab'ı ve zamanlı kapı varyantı (üst kenar şeridi) kurulur. V1: bu sahnede bir yatay ve bir portre görüntü alınır.

## Riskler ve açık sorular

1. Tahta 7×5'tir, roadmap 6×6 diyordu. 21 adımlık yarış mesafesi 6×6'ya sığmıyor. Portre uyumu korunur.
2. Yılan düzeni biraz uzun: tur 1'de 19 adım, ~5 sn. Giriş bölümü için kabul edilebilir.
3. Yarışın başarısızlığı adım hızına bağlı. Cihazda dokunmatik kaydırma hızı ölçülmedi (T7). Kaydırma klavyeden yavaştır, bu da payı büyütür.
4. Önerilen ipucu: **"Let your clone hit the switch. Wait at the door."**
