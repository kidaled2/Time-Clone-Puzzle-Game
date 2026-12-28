# Bölüm 26 — Düşen Tutucu (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T15). Mekanikler: [MECHANIC_LASER_GATE](MECHANIC_LASER_GATE.md) + çöken karo (L13–15) + kutu. Işın kapısı henüz kodda yok **[niyet]**. **[kod]** = depoda doğrulandı (11 Aralık 2026).

## Amaç

- Turkuaz ışın bir sıra boyunca uzanır. Sıranın ortasındaki karo `X` **çöken karodur** ve kuzeydeki cebe giden tek geçittir. Klon 1 plakasına giderken X'ten geçer ve onu çatlatır.
- Kutu, başlangıçta tam X'in güneyindedir. Düz itmek kutuyu X'e koyar. Klon geçtikten sonra X'e konan kutu karo çökünce **düşer**, ışın geri gelir, kapı kapanır **[kod: CollapsingTile.Collapse → PushableBox.DropBoxesAt; düşen kutu IsBoxAt'te sayılmaz]**. Klondan önce konan kutuyu klon önüne katıp ışından çıkarır.
- **Yeni etkileşim tek:** Işını tutan kutunun **zemini** önemlidir. Klonun geçtiği karo kutuyu taşımaz; doğru yer sağlam bir ışın hücresidir.
- Ön koşul: 15 (kutu çöken karoyla düşer), 22–23 (kutu ışın tutar, iki klon, kapı sırası).

## Düzen (7×8, yalnız zemin)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z), x −3…3, z −4…3.

```
 z\x  -3   -2   -1    0    1    2    3
  3    .    .    .    .    #    #    #
  2    .    #    #    .    #    #    #
  1   Pm    #    #    .    #    #    #
  0   Yc    =    =    X    =    =   Rc      = sağlam ışın hücresi
 -1    .    .    .    .    .    .   [a]
 -2    .    .    .    K    .    #   [m]
 -3    .    .    .    .    .    #    .
 -4   Pa    .    S    .    #    E   [c]
```

- `S` başlangıç (−1,−4). `K` kutu (0,−2).
- **Turkuaz ışın** `Gate_1`: yayıcı Yc (−3,0), alıcı Rc (3,0), hücreler (−2…2, 0). `X` (0,0) çöken karo, **`collapseDelay 0,6`** (aşağıya bkz.). Diğer dört ışın hücresi sağlam zemindir. M3 kural 2 çöken karoya izin verir **[niyet]**.
- **Kuzey cebi:** (0,1) → (0,2) → (0,3) → (−1,3) → (−2,3) → (−3,3) → (−3,2) → `Pm` mor plaka `Plate_2` (−3,1). Cebe tek giriş X'tir; z = 1 sırasının geri kalanı duvardır.
- **Güney:** `Pa` amber plaka `Plate_3` (−3,−4).
- **Çıkış koridoru** x = 3: `[a]` `AmberDoor` (3,−1) → `[m]` `MagentaDoor` (3,−2) → (3,−3) → `[c]` `CyanDoor` (3,−4) → `E` (2,−4), yeşil. Girişi (2,−1). (2,−2), (2,−3), (1,−4) duvardır.
- Turkuaz kapı ışından uzaktır; amber kapı (2,0)'a yalnız çaprazdır (M3 kural 8 ✓).
- **Mesafeler:** S→X 5 adım. X çıkışından Pm'ye 7 adım. (0,−1)'den Pa'ya 6 adım.

## Ayarlar

- `LevelConfig_26`: `levelName: Level_26`, `levelIndex: 26`, `maxTurns: 3` (2 klon), `nextSceneName: MainMenu`, `nextSceneIndex: 0` (zincirin şimdilik sonu; L27 gelince güncellenir).
- `TurnTimer.turnDuration: 90`. Çözüm ~9 sn. Par rehberi ~12 sn.
- `minimumWidth` **11,3**: (7+8)/√2 ≈ 10,6 + 0,7 pay (L15 formülü).
- **Neden 2 klon:** Üç kalıcı tutucu gerekir (ışın, Pm, Pa). Kutu plakaya basmaz **[kod]**.
- **Neden X'in gecikmesi 0,6 sn:** "X'teki kutu düşmeden turkuaz kapıdan sız" hilesini kapatmak için. Kapı sırası amber → mor → turkuaz olduğu için oyuncu turkuaz kapıya, X'ten son çıkan klonun plakasına basmasından en az 2 adım sonra girer. En kötü durumda (kayıt ve oyuncu 0,125 sn/adım): Pm yolu 7 + 2 = 9 adım, Pa yolu 6 + 3 = 9 adım = 1,125 sn. Kutu L + 0,6'da düşer. **Pay 0,525 sn.** 1,0 sn'lik gecikme için bu yollar ≥ 12 adım olmalıydı; 7×8'e sığmıyor.

## Çözüm

1. **Tur 1 (klon 1 = Pm):** `W×3`, `D`, `W` ile X'e, `W×3` ile cebe, `A×3`, `S×2` ile Pm. X arkanda çöker. CLONE.
2. **Tur 2 (klon 2 = Pa):** `A×2` ile Pa. CLONE.
3. **Tur 3:** `W×2`, `D` ile kutuyu doğuya (1,−2) it. `S`, `D` ile (1,−3)'e, `W×2` ile kutuyu sağlam ışın hücresine (1,0) it. `D×2` ile amber kapıya, mor kapı açılınca `S` ile mor kapıya, `S×2` turkuaz kapı, `A` çıkış.

### Test dizisi (`LevelTwentySixTests`)

```csharp
// Tur 1
yield return Move(Key.W, 3);              // kayıt t=0; (-1,-1) ~0,54
yield return Move(Key.D);                 // (0,-1) ~0,81
yield return Move(Key.W);                 // X ~1,08
yield return Move(Key.W, 3);              // (0,1) ~1,35 = X'ten çıkış, (0,2), (0,3)
yield return Move(Key.A, 3);              // (-3,3)
yield return Move(Key.S, 2);              // Pm (-3,1) ~3,24
Assert.That(magentaDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.A, 2);              // Pa (-3,-4) ~0,30
Assert.That(amberDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 3
yield return Move(Key.W, 2);              // (-1,-2) ~0,30
yield return Move(Key.D);                 // kutu (1,-2), oyuncu (0,-2) ~0,57
yield return Move(Key.S);                 // (0,-3)
yield return Move(Key.D);                 // (1,-3)
yield return Move(Key.W);                 // kutu (1,-1) ~1,38
yield return Move(Key.W);                 // kutu (1,0) ışında ~1,65, cyan açılır
Assert.That(cyanDoor.enabled, Is.False);
yield return Move(Key.D, 2);              // (2,-1), amber kapı (3,-1) ~2,19
yield return WaitUntilOpen(magentaDoor, 3f); // klon 1 Pm'ye ~3,24'te
yield return Move(Key.S);                 // mor (3,-2)
yield return Move(Key.S, 2);              // (3,-3), turkuaz (3,-4)
yield return Move(Key.A);                 // E (2,-4)
// Level_26 → MainMenu
```

### Zamanlama (Δ ≈ 0,255–0,27; tur 2–3 saati tur başından)

- **Klon 1:** (0,−1) 0,81–1,08, X 1,08–1,35, X çöküşü ~1,95; Pm 3,24'ten itibaren.
- **Klon 2:** Pa 0,30'dan itibaren.
- **Kutu yolu:** (1,−2) 0,57, (1,−1) 1,38, (1,0) 1,65. Klon 1'in hücreleriyle hiç kesişmez (x = 1 sütunu).
- **Kapılar:** amber 2,19 (pay 1,9), mor ~3,4 (açılışı bekler), turkuaz ~3,9 (kutu 1,65'ten beri kalıcı).

## Neden çözülebilir, yanlış denemeler neden başarısız

**Zorunlu dağılım:** Pm yalnız X'ten geçen bir klonla, Pa bir klonla tutulur; kutu ışına gider. X her turda klon 1 tarafından çatlatılır, bu yüzden son turda X kutu için asla güvenli değildir.

1. **Kutuyu çatlak X'e koymak (asıl yanlış deneme, "düşen tutucu"):** Tur 1–2 doğru. Tur 3: `D` (0,−4), `W` (0,−3), 0,63 sn bekle, `W` ile kutu (0,−1)'e (~1,23; klon 1 orayı 1,08'de bıraktı), `W` ile kutu X'e (~1,50; klon 1 X'i 1,35'te bıraktı).
   - X sayıyor, ~1,95'te çöker. Kutu düşer, ışın tamamlanır, turkuaz kapı hemen kapanır **[niyet: M3 kural 4, 7]**.
   - Oyuncu mor kapıyı ~3,4'te geçer, turkuaz kapıda (3,−4) çarpar. **Pay ≈ 1,7 sn.**
   - Payler: itiş X'in kesik penceresi [1,08; 1,95] içinde, iki yana 0,42 / 0,45 sn. Daha geç itiş çukura reddedilir (`IsHoleAt` **[kod]**): sonuç yine kapalı kapıdır.
   - Görülen: kutunun altında çatlak halka, kutunun çukura düşüşü, ışının alıcıya kadar uzaması, kapının kapanışı.
2. **Kutuyu klondan önce X'e koymak (tur 1'de düz itiş):** `D`, `W`, `W`, `W`: kutu X'te, turkuaz kapı açılır. Cebe gitmek için X'e basan oyuncu kutuyu kuzeye iter: (0,1), (0,2), (0,3); dördüncü itiş tahta kenarına çarpar. Kutu cebin yolunu tıkar, Pm'ye ulaşılamaz. Klon her turda aynı itişleri yapar. **Görülen:** ışın sağlam, kutu cepte, oyuncunun çarpması. **Sıfırla** gerekir.
3. **Klon 2 ışında, kutu yok:** Tur 2'de (−1,0)'da durmak. Pa boş, oyuncu amber kapıda çarpar.
4. **Kısayol kontrolü:**
   - **X'teki kutu düşmeden sızmak:** "Ayarlar"daki hesap; en kötü durumda 0,525 sn pay.
   - **Bir klonun ışını geçici tutması:** Turkuaz kapı son kapıdır. Işından ayrılan klonun plakası en erken 6–7 adım sonra basılır; oyuncu ondan sonra 2–3 adımda turkuaz kapıya varır. Kesme çıkışta biter, kapı hemen kapanır.
   - **Kutu klonun durduğu X'e (paylaşılan hücre):** Kutu aktör hücresine itilebilir (`IsBlocked` yalnız Wall). Klon çıkınca karo 0,6 sn sonra çöker, sonuç 1. deneme.
   - **Daha az klon:** Üç tutucu gerekir.
   - **Klonu izlemek:** Cep X'in arkasında kapanır, çıkış yolu yoktur.
   - **Kutu başka sağlam ışın hücresinde:** (−2,0), (−1,0), (1,0), (2,0) hepsi geçerlidir. (−1,0) ve (−2,0) yolu klon 1'in (−1,−1) geçişiyle zamanlanmalıdır; (1,0) önerilir.
5. **Soft-lock:** 2. denemede (kutu cepte). Görünür; Sıfırla **[kod: RestartLevel]**.

## Kabul ölçütleri

- Menüde `LevelButton_26` → indeks **27**. L25 → L26 → MainMenu akışı çalışır.
- Klavye ve dokunmatik çözüm MainMenu'ya döner.
- 1. denemede: X `Collapsed`, kutu `HasFallen`, `IsCut == false`, oyuncu (3,−3)'te, turkuaz collider açık.
- 2. denemede kutunun `LogicalPosition`'ı (0,3), oyuncu (0,2)'de.
- Tur 3'te turkuaz kapı 1,65'ten itibaren hiç kapanmaz.
- Portre 1080×2340 ve yatay 1280×720'de cep, ışın sırası, iki direk, kutu, iki plaka, koridor ve çıkış görünür. Kadraj ~11,3 birim.
- Gri tonlamada: X çatlak dokusu ve geri sayım halkasıyla sağlam ışın hücrelerinden ayrılır; ışın uzunluk ve kıvılcımla okunur.

### Test listesi (`LevelTwentySixTests`)

1. `MenuSelectionLoadsLevelTwentySix`: oyuncu (−1,−4).
2. `KeyboardFallenHolder`, `TouchFallenHolder`: yukarıdaki dizi, sonunda `MainMenu`.
3. `BoxOnTheCrackedTileFalls`: 1. deneme.
4. `BoxBeforeTheCloneIsPushedIntoThePocket`: 2. deneme (tek tur).
5. `CloneOnTheBeamLeavesTheAmberPlateEmpty`: 3. deneme.
6. `LevelTwentyFiveTests` çözümü: sonda `Level_26`.

## Uygulama notları

- Sahne Level_23'ten türetilir; X için Level_15'teki çöken karo kopyalanır, `collapseDelay 0.6`. Tahta 8 sıraya uzatılır.
- Kapı yönleri (kullanıcı kararı): amber ve mor koridora dik ve birbirine paralel (ry 0), turkuaz çıkışın önünde (ry 90). Kapalı kapı yalnız kendi hücresini kapatır.
- `LevelTwentyFiveTests.Solve` beklenen sahne `Level_26`. Build indeksi 27, `LevelButton_26` → 27.

## Riskler ve açık sorular

1. **Gecikme 0,6 sn** (L13–15'te 1,0). Geri sayım halkası hızı gösterir, ama oyuncunun öğrendiği süreden farklıdır. Kullanıcı 1,0 isterse çıkış koridoru ≥ 12 adıma uzamalı (8×8 bile zor).
2. Turkuaz kapının açık kalma testi `IsBoxAt`'in düşen kutuyu saymamasına dayanır **[kod: hasFallen kontrolü]**.
3. Önerilen ipucu: **"A box can hold a beam — but not on a tile that's about to fall."**

## Uygulama sonucu (T15)

- Düzen notta yazıldığı gibi kuruldu. `#` hücreleri görünmez Wall engelleyicileridir.
- **Kapı yönü sapması:** Amber kapı (3,−1) batıdan (x ekseni boyunca) girilir, bu yüzden dönüşü 90°'dir. Dönüş 0 olsaydı kapının 2 hücrelik collider'ı kapalıyken (2,−1) girişini de kapatırdı. Mor ve turkuaz kapı z ekseni boyunca geçilir (dönüş 0); turkuaz kapı (3,−3)'ü açık bırakır ve 1. denemede oyuncu orada durur.
- 1. denemede test, "0,63 sn bekle" yerine klon 1'in X'e basmasını (karo `Cracked`) bekleyip iter. Sebep: test fikstürü CLONE'dan sonra 0,45 sn bekler, bu da mutlak zamanları kaydırır. Kutu X'e çöküşten 0,59 sn önce girer.
- Ölçülen: tur 3'te oyuncu amber kapıda mor kapıyı ~0,78 sn bekler. Turkuaz kapı kutu (1,0)'a konduktan sonra hiç kapanmaz.
