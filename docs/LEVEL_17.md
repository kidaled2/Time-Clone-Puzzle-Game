# Bölüm 17 — Geç Kalma (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T12). Mekanik: [MECHANIC_TIMED_SWITCH](MECHANIC_TIMED_SWITCH.md). **[kod]** = depoda doğrulandı (`ff97bea`), **[niyet]** = uygulanınca doğrulanacak.

## Amaç

L16'nın tersidir. Bu kez anahtar başlangıcın **yanında**, kapı uçurumun karşı yakasındadır. Pencere kısadır (N = 1,5 sn).

Klon anahtara hemen basarsa pencere, oyuncu kapıya varmadan kapanır. Oyuncu 1. turda klonun basışını **bilerek geciktirmelidir**: bekleyerek, yolu bir kez yürüyüp dönerek ya da inip yeniden basarak.

Bölüm iki küçük kuralı da öğretir:
- **İlk adımdan önce beklemek klonu geciktirmez.** 1. turda kayıt ilk adımda başlar **[kod]**.
- **Anahtarın üstünde durmak süreyi uzatmaz.** Sayım basışta başlar.

Ön koşul: 16. Yeni etkileşim tek: klonun zamanını ayarlamak.

## Düzen (7×7, yalnız zemin, y = 0,5)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z). Tahta merkezi (0,0).

```
 z\x  -3  -2  -1   0   1   2   3
  3    .   .   .   .   .   .   .
  2    .   ~   ~   ~   ~   ~   .
  1    .   ~   ~   ~   ~   ~   .
  0    .   ~   ~   ~   ~   ~   .
 -1    .   ~   ~   ~   ~   ~   .
 -2    .   ~   ~   ~   ~   ~  [c]
 -3    S   T   ~   ~   ~   ~   E
```

- `S` başlangıç (−3,−3). `T` turkuaz zamanlı anahtar `CyanSwitch` (−2,−3), `Switch_1`, **N = 1,5 sn**. Başlangıcın doğusundaki cep hücresidir, oyuncunun yolu üstünde değildir.
- `[c]` `CyanDoor` (3,−2). `E` çıkış (3,−3), yeşil. Komşuları: kapı ve boşluk (2,−3). Çıkışa yalnız kapıdan girilir.
- Yol bir U çizer: batı kolu x = −3, kuzey kenarı z = 3, doğu kolu x = 3 (z 3 … −1). İç kısım 5×6'lık bir uçurumdur (`~` sabit boşluk, Wall engelleyicisi). Anahtar ile kapı uçurumun iki yakasında yüz yüze bakar.
- **Mesafeler:** S→kapı girişi 17 adım (`W×6 D×6 S×5`). T→kapı 18 adım. S→T 1 adım.

## Ayarlar

- `LevelConfig_17`: `levelName: Level_17`, `levelIndex: 17`, `maxTurns: 2`, `nextSceneName: Level_18`, `nextSceneIndex: 19`.
- `TurnTimer.turnDuration: 75`. Çözüm ~9 sn sürer. "Yolu yürüyüp dön" çözümü ~13 sn sürer. Erken basış denemeleri için pay kalır.
- Par rehberi ~10 sn.
- `minimumWidth` **10,6** (7×7, L13/L14 değeri **[kod]**).

## Çözüm

1. **Tur 1:** `W` ile (−3,−2)'ye geç. Kayıt bu adımda başlar. ~3,5 sn bekle. `S` ile başlangıca dön, `D` ile T'ye bas (kayıt saatiyle ~4,05 sn). CLONE.
   - Eşdeğer insan çözümleri: U'yu kapıya kadar yürüyüp geri dönüp basmak (~8 sn), ya da T'ye basıp inip ≥ 3,5 sn sonra yeniden basmak.
2. **Tur 2:** `W×6 D×6 S×4` ile (3,−1)'e yürü. Klon ~4,05 sn'de basar, kapı açılır. `S` ile kapıya, `S` ile çıkışa geç.

### Test dizisi (`LevelSeventeenTests`)

```csharp
// Tur 1
yield return Move(Key.W);                 // kayıt t = 0
yield return new WaitForSeconds(3.5f);
yield return Move(Key.S);
yield return Move(Key.D);                 // T, kayıt saatiyle ~4,05 sn
AssertCell(player, -2, -3);
Assert.That(cyanDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.W, 6);
yield return Move(Key.D, 6);
yield return Move(Key.S, 4);
AssertCell(player, 3, -1);
yield return WaitUntilOpen(cyanDoor, 3f);
yield return Move(Key.S);
AssertCell(player, 3, -2);
yield return Move(Key.S);
// Level_17 → Level_18
```

### Zamanlama (Δ ≈ 0,255–0,27 sn; tur 2 saati tur başından)

- **Klonun basışı:** `W` 0'da. `Move` ~0,27'de döner, 3,5 sn beklenir, `S` ~3,78'de, `D` ~4,05'te. Pencere [4,05; 5,55].
- **Oyuncu:** İlk adım ~0,03'te. (3,−1)'e 16. adımla 0,03 + 15Δ ≈ 3,86–4,08'de varır. Kapı açılmamışsa açılışı bekler. Kapı girişi ≈ 4,07–4,10'dur. **Pay ≈ 1,45 sn** (kapanışa kalan).
- **Gereken alt sınır:** Basış ≥ oyuncunun kapı girişi − 1,5 + 0,4 ≈ 3,25 sn olmalı. Gecikmesiz basış 0'dadır. 3,5 sn bekleme bu sınırı ~0,8 sn aşar.

## Neden çözülebilir, yanlış denemeler neden başarısız

1. **Doğrudan bas (asıl yanlış deneme):** Tur 1 `D` ile başlar, T'ye basış 0'da olur. 2. tur başlar başlamaz kapı açılır ve ~1,5'te kapanır. Oyuncu bunu tur başında açıkça görür ("klon çok erken"). (3,−1)'e ~4 sn'de varır ve çarpar. **Pay 2,4 sn.**
2. **İlk adımdan önce beklemek:** Tur 1'de 4 sn kıpırdamadan durup sonra `D` ile basmak 1. deneme ile aynıdır, çünkü kayıt ilk adımda başlar **[kod]**. Planlama fazında üst sayaç akmaz **[kod: IsPlanning]**. Bu, "henüz kayıt yok" ipucudur.
3. **Anahtarın üstünde beklemek:** `D` ile bas ve T'de 4 sn dur. Basış yine 0'dadır, halka klonun altında boşalır, kapı 1,5'te kapanır. Sonuç 1. deneme gibidir. Bu deneme "basışta sayar" kuralını öğretir.
4. **Tek başına yarış:** T'den kapıya 18 adım vardır. En hızlı girdiyle 18 × 0,125 = 2,25 sn sürer (60 fps'te ≥ 2,4). Pencere 1,5 sn, **pay ≥ 0,75 sn.** Oyuncu (3,−1)'de çarpar.
5. **Kısayol kontrolü:**
   - **Klonu izlemek:** Klon başlangıçta kalır. İzleyen oyuncu kapıya gitmez.
   - **Geç basış:** Üst sınır yoktur. Klon ne kadar geç basarsa oyuncu kapıda o kadar bekler, sınır yalnız sayaçtır.
   - **Tur 2'de oyuncunun kendisi basması:** Klonun penceresini yalnız uzatır. Oyuncu basıp koşarsa 4. deneme gibi başarısız olur.
   - **Kapı takozu:** Tur 1'de kapıya ulaşılamaz.
   - **Uçurumdan kısayol:** Yoktur. Boşluklar Wall engelleyicisidir.
6. **Soft-lock yok:** Sıfırla düğmesi ya da sayaç.

## Kabul ölçütleri

- Menüde `LevelButton_17` → indeks **18**. 16 → 17 → 18 akışı çalışır.
- Klavye ve dokunmatik ile tam çözüm Level_18'e geçer.
- 1–4. yanlış denemelerde oyuncu (3,−1)'de kalır ve kapı collider'ı açıktır.
- Portre 1080×2340 ve yatay 1280×720'de U'nun üç kolu, anahtar, kapı ve çıkış güvenli alanda görünür. Dünya kadrajı ~10,6 birimdir.
- Gri tonlamada anahtar ve kapı şekilleriyle okunur. Uçurum, iki yakanın yakın ama ulaşılmaz olduğunu gösterir.

### Test listesi (`LevelSeventeenTests`)

1. `MenuSelectionLoadsLevelSeventeen`: oyuncu (−3,−3).
2. `KeyboardDelayTheClone` ve `TouchDelayTheClone`: yukarıdaki dizi, sonunda `Level_18`.
3. `PressingAtOnceClosesTheDoorTooEarly`: Tur 1 `D`, CLONE. Tur 2 aynı yürüyüş. Beklenen: `S` sonrası oyuncu (3,−1)'de, collider açık. Kapanış ile varış farkını ölç (≥ 0,4 sn).
4. `WaitingBeforeTheFirstMoveDoesNotDelayTheClone`: Tur 1'de `WaitForSeconds(4)`, sonra `D`. Sonuç 3 ile aynı.
5. `StandingOnTheSwitchDoesNotDelayTheClone`: Tur 1 `D`, `WaitForSeconds(4)`, `A`. Sonuç 3 ile aynı.
6. `RacingFromTheSwitchIsTooSlow`: Tur 1 `D`, sonra 0,15 sn aralıkla `MoveAt`: `A`, `W×6`, `D×6`, `S×4`, `S`. Beklenen: (3,−1)'de çarpar.
7. `LevelSixteenTests` çözümü: sonda `Level_17` beklenir.

## Uygulama notları

- `Assets/Scenes/Level_17.unity`, Level_16'dan türetilir. Anahtar `CyanSwitch` (−2,−3), `openDuration 1.5`. Kapı `CyanDoor` (3,−2), geçiş z ekseni boyunca olacak şekilde döndürülür (kapıdan güneye geçilir).
- Uçurumu 29 ayrı boşluk karosu yerine L13 boşluk görünümünde birkaç büyük blokla kurmak batch bütçesine yardım eder (≤ 120, QA ölçer).

## Riskler ve açık sorular

1. U düzeni iç kısmı boş bırakır. Uçurum görsel olarak "yakın ama uzak" fikrini taşır, yine de diorama boş görünebilir. visual-artist uçuruma derinlik ya da motes ekleyebilir.
2. 2. yanlış deneme bir "gizli kural" gibi algılanabilir. Planlama fazının görünürlüğü (ff97bea) bunu karşılar. Cihazda okunurluk doğrulanmadı.
3. Önerilen ipucu: **"Too early? Make your clone take its time."**
