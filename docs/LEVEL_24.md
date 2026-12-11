# Bölüm 24 — Son Saniye (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T15). Mekanikler: [MECHANIC_TIMED_SWITCH](MECHANIC_TIMED_SWITCH.md) + çöken karo (L13–15). **[kod]** = depoda doğrulandı (11 Aralık 2026, `6920816` + çalışma ağacı), **[niyet]** = uygulanınca doğrulanacak.

## Amaç

İki saat birlikte okunur: anahtar penceresi ve çöken köprü.

- Anahtar, köprünün **karşı yakasında**, çıkmaz bir cepte durur. Klon anahtara gitmek için köprüden geçer. Klon köprüden çıkınca karo 1,0 sn sonra çöker **[kod: collapseDelay 1, son aktör çıkınca sayar]**.
- Kapı uzaktadır (anahtardan 17 adım). Pencere kısadır (N = 1,5 sn). Klon geç basmalıdır (L17 dersi).
- **Yeni etkileşim tek:** Klonun beklemesi **köprüden sonra** olmalıdır. Klon köprüden önce beklerse oyuncu köprüye ya klondan önce varır (köprü çöker, klon mahsur kalır) ya da klonla birlikte geçer ve geç kalır.
- Ön koşul: 13–14 (karo, klonun arkasından geçmek), 16–17 (anahtar, klonu geciktirmek).

## Düzen (7×7, yalnız zemin)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z), x −3…3, z −3…3.

```
 z\x  -3  -2  -1   0   1   2   3
  3    .   .   .   .   .   .   .
  2    .   ~   ~   ~   ~   ~   .
  1    .   ~   ~   ~   ~   ~   .
  0    .   ~   ~   ~   ~   ~   .
 -1    .   ~   ~   ~   ~   ~   .
 -2    .   X   .   .   S   ~  [c]
 -3    T   ~   ~   ~   ~   ~   E
```

- `S` başlangıç (1,−2). Başlangıç şeridi (−1,−2)…(1,−2). (2,−2) boşluktur.
- `X` çöken karo (−2,−2), `collapseDelay 1,0` (varsayılan). Şerit ile U yolu arasındaki tek bağlantıdır.
- `T` turkuaz zamanlı anahtar `CyanSwitch` (−3,−3), `Switch_1`, **N = 1,5 sn**. (−3,−2)'nin güneyinde çıkmaz cep.
- U yolu: (−3,−2) → x = −3 boyunca (−3,3) → z = 3 boyunca (3,3) → x = 3 boyunca (3,−1). `[c]` `CyanDoor` (3,−2), `E` çıkış (3,−3), yeşil.
- `~` sabit boşluk (Wall engelleyicisi, L17 kalıbı **[kod: LEVEL_17 notu]**).
- **Mesafeler:** S→X 3 adım; X→(−3,−2) 1; (−3,−2)→kapı 16 (`W×5 D×6 S×4 S`); T→kapı 17.

## Ayarlar

- `LevelConfig_24`: `levelName: Level_24`, `levelIndex: 24`, `maxTurns: 2` (1 klon), `nextSceneName: Level_25`, `nextSceneIndex: 26`.
- `TurnTimer.turnDuration: 75`. Çözüm ~11 sn. Par rehberi ~12 sn.
- `minimumWidth` **10,6** (7×7, L17 değeri).

## Çözüm

1. **Tur 1:** `A×4` ile köprüden adaya (−3,−2) geç. Köprü arkanda çöker. ~3,5 sn bekle. `S` ile T'ye bas. CLONE.
   - Eşdeğer: köprünün üstünde (X) 3,5 sn bekle, sonra `A`, `S`. Üstünde aktör olan karo çökmez **[kod]**. Oyuncu tur 2'de klonun durduğu karodan geçer.
2. **Tur 2:** Klonla birlikte `A×4` (köprü klonla aynı anda geçilir). `W×5 D×6 S×4` ile (3,−1)'e git. Klon ~4,58 sn'de basar. `S` kapı, `S` çıkış.

### Test dizisi (`LevelTwentyFourTests`)

```csharp
// Tur 1
yield return Move(Key.A, 4);              // kayıt t=0; X ~0,54, ada (-3,-2) ~0,81
yield return new WaitForSeconds(3.5f);
yield return Move(Key.S);                 // T (-3,-3) ~4,58
AssertCell(player, -3, -3);
Assert.That(cyanDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.A, 4);              // X ~0,57 (klon 0,54'te), çıkış ~0,84 → çöküş ~1,84
yield return Move(Key.W, 5);
yield return Move(Key.D, 6);
yield return Move(Key.S, 4);
AssertCell(player, 3, -1);                // ~4,62–4,89
yield return WaitUntilOpen(cyanDoor, 3f);
yield return Move(Key.S);                 // kapı (3,-2) ≤ ~5,16
yield return Move(Key.S);                 // E
// Level_24 → Level_25
```

### Zamanlama (Δ ≈ 0,255–0,27 sn; tur 2 saati tur başından, ilk adım ~0,03)

- **Köprü:** Klon X'ten 3Δ ≈ 0,81'de çıkar; çöküş ~1,81. Oyuncu X'e ~0,57'de girer. **Pay ≈ 1,24 sn.**
- **Pencere:** Basış p ≈ 4,58 → [4,58; 6,08]. Oyuncunun kapı adımı ≈ 4,88–5,16. **Pay ≈ 0,92 sn** (kapanışa). Basış geç kalırsa oyuncu (3,−1)'de bekler, üst sınır yalnız sayaçtır.
- **Gereken basış:** p ≥ kapı adımı − 1,5 + 0,4 ≈ 4,06 sn.

## Neden çözülebilir, yanlış denemeler neden başarısız

1. **Hemen bas (asıl yanlış deneme):** Tur 1 `A×4 S`, basış 4Δ ≈ 1,08. Pencere 2,58'de kapanır, oyuncu (3,−1)'e ~4,9'da varır. **Pay 2,3 sn.** Görülen: tur 2'nin başında anahtar halkası boşalır, kapı oyuncu üst sıradayken kapanır.
2. **Klonu köprüden önce bekletmek (L17 alışkanlığı):** Tur 1 `A` (kayıt başlar), 3,5 sn bekle, `A×3 S`. Klon X'e ~4,04'te adım atar.
   - Oyuncu doğrudan giderse X'i ~0,84'te bırakır, köprü ~1,84'te çöker. Klonun X adımı atlanır, klon (−1,−2)'de kalır, anahtar hiç basılmaz **[kod: IsOneStepAway, IsHoleAt]**. **Pay 2,2 sn.** Görülen: çukur, klonun engel halkası, sönük anahtar.
   - Oyuncu köprüde klonu beklerse ancak ~4,3'te adadadır, kapıya ~8,6'da varır; pencere ~6,08'de kapanır. **Pay 2,5 sn.**
3. **Tek başına yarış:** T→kapı 17 adım × 0,125 = 2,125 sn > 1,5. **Pay 0,625 sn.** Oyuncu (3,−1)'de çarpar.
4. **Kısayol kontrolü:**
   - **Klonu izlemek:** Klon T cebinde biter. İzleyen oyuncu kapıya gitmez.
   - **Durmak / ilk adımdan önce beklemek:** Kayıt ilk adımda başlar **[kod]**; 1. deneme ile aynı.
   - **Tur 2'de kendin yeniden basmak:** Pencere oyuncunun basışından sayılır; 3. deneme gibi.
   - **Daha az klon:** Klonsuz çözüm 3. denemedir.
   - **Kapı takozu:** Tur 1'de kapıya varılamaz.
5. **Soft-lock yok:** Adada köprü çökse de oyuncu CLONE ya da Sıfırla ile devam eder.

## Kabul ölçütleri

- Menüde `LevelButton_24` → indeks **25**. L23 → L24 → L25 akışı çalışır.
- Klavye ve dokunmatik çözüm Level_25'e geçer.
- 1–3. denemelerde oyuncu (3,−1)'de kalır, kapı collider'ı açıktır; 2. denemede klon (−1,−2)'de `IsBlocked`.
- Portre 1080×2340 ve yatay 1280×720'de köprü, anahtar cebi, U yolu, kapı ve çıkış görünür. Dünya kadrajı ~10,6.
- Gri tonlamada: karo çatlak ve geri sayım halkasıyla, anahtar dilim halkasıyla okunur. İki halka aynı anda boşalırken ayırt edilir (biri karoda, biri düğmede).

### Test listesi (`LevelTwentyFourTests`)

1. `MenuSelectionLoadsLevelTwentyFour`: oyuncu (1,−2).
2. `KeyboardLastSecond`, `TouchLastSecond`: yukarıdaki dizi, sonunda `Level_25`.
3. `PressingAtOnceClosesTheWindowEarly`: 1. deneme; kapanış ile varış farkı ≥ 0,4.
4. `WaitingBeforeTheBridgeStrandsTheClone`: 2. deneme (ilk kol); X `Collapsed`, klon `IsBlocked`, kapı kapalı.
5. `RacingFromTheSwitchIsTooSlow`: `MoveAt(…, 0.15f)` ile 3. deneme.
6. `LevelTwentyThreeTests` çözümü: sonda `Level_24`.

## Uygulama notları

- Sahne Level_17'den türetilir: U ve uçurum aynı, başlangıç şeridi ve X eklenir, anahtar (−3,−3)'e taşınır. Boşluk karoları birleşik bloklarla (batch ≤ 120).
- `LevelConfig_23`: `nextSceneName: Level_24`, `nextSceneIndex: 25`. `LevelTwentyThreeTests.Solve` beklenen sahne `Level_24`.

## Riskler ve açık sorular

1. Tur 1'de oyuncu köprü çöktükten sonra adada kalır; geri dönüş yolu yoktur. Tur 1 zaten CLONE ile biter, sorun değil ama ilk denemede şaşırtabilir.
2. Önerilen ipucu: **"Cross first, then make your clone take its time."**

## Uygulama sonucu (T15)

- Düzen notta yazıldığı gibi kuruldu. `~` hücreleri görünmez Wall engelleyicileridir. Kapı z ekseni boyunca geçilir (dönüş 0).
- Ölçülen paylar (`LevelTwentyFourTests`): köprü 1,25 sn, pencerede kalan süre 1,15 sn, 1. deneme 2,37 sn, 2. deneme 2,20 sn, 3. deneme 1,22 sn.
