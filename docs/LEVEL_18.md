# Bölüm 18 — Röle (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T12). Mekanik: [MECHANIC_TIMED_SWITCH](MECHANIC_TIMED_SWITCH.md). **[kod]** = depoda doğrulandı (`ff97bea`), **[niyet]** = uygulanınca doğrulanacak.

## Amaç

L16 ("kapıda bekle") ve L17 ("klonu geciktir") burada bir **röle** olarak birleşir. Pencere en kısa hâlindedir (N = 1,0 sn).

- Turkuaz anahtar turkuaz kapıyı açar. Mor anahtar bu kapının **arkasındadır**. Ona basacak klon önce turkuaz pencereden geçmelidir.
- Mor kapı ise mor anahtardan uzaktadır. Mor pencere, 3. turda oyuncunun mor kapıya **vardığı ana** denk gelmelidir.
- 2. turda oyuncu iki iş yapar: turkuaz pencereyi yakalar, sonra mor basışı bilerek geciktirir. İki pencere oyuncunun tek koşusu üstünde sıraya girer.

Ön koşul: 8 (iki klon), 16, 17. Yeni etkileşim tek: bir klonun penceresinden geçen klonun yeni bir pencere açması.

## Düzen (7×7, yalnız zemin, y = 0,5)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z). Tahta merkezi (0,0).

```
 z\x  -3   -2   -1    0    1    2    3
  3    .    .    .    .    .    .    .
  2   [m]   ~    ~    ~    ~    ~    .
  1    E    ~    M    .    .    .    .
  0    ~    ~    ~   [c]   ~    ~    ~
 -1    .    .    .    .    .    .    S
 -2    .    ~    ~    ~    ~    ~    ~
 -3    .    .    .    .    .    .    C
```

- `S` başlangıç (3,−1).
- `C` turkuaz anahtar `CyanSwitch` (3,−3), `Switch_1`, N = 1,0. Güney yılan yolunun ucundadır.
- `[c]` `CyanDoor` (0,0). Alt ve üst bölgeyi bağlayan tek hücredir. z = 0 sırasının geri kalanı boşluktur.
- `M` mor anahtar `MagentaSwitch` (−1,1), `Switch_2`, N = 1,0. Turkuaz kapının hemen kuzeybatısında bir çıkmazdır. Komşusu yalnız (0,1)'dir.
- `[m]` `MagentaDoor` (−3,2), geçiş z ekseninde. `E` çıkış (−3,1), yeşil. Komşuları: mor kapı ve boşluklar (−3,0), (−2,1). Çıkışa yalnız mor kapıdan girilir.
- Üst yol: (0,1) → (3,1) → (3,3) → (−3,3) → mor kapı (güneye). Oyuncu bu yolda M'ye basmaz.
- **Mesafeler (adım):**
  - S→C: 14 (`A×6 S×2 D×6`)
  - C→turkuaz kapı girişi: 12
  - S→turkuaz kapı önü (0,−1): 3
  - Turkuaz kapı→M: 2 (`W A`)
  - Turkuaz kapı→mor kapı girişi: 13 (`W D×3 W×2 A×6 S`)
  - M→mor kapı girişi: 13
- Gri tonlamada eşleşme bölgeyle okunur: turkuaz çift güneyde, mor çift kuzeyde. Ayrıca her anahtarın halkası kendi kapısının şeridiyle aynı anda boşalır.

## Ayarlar

- `LevelConfig_18`: `levelName: Level_18`, `levelIndex: 18`, `maxTurns: 3` (2 klon; `Range(1,3)` sınırı içinde **[kod]**), `nextSceneName: MainMenu`, `nextSceneIndex: 0`. Zincirin şimdilik sonudur. L19 eklenince güncellenir.
- `TurnTimer.turnDuration: 90`. Çözüm ~20 sn sürer (3,6 + 7,5 + 8 sn). Birkaç başarısız deneme için pay kalır.
- Par rehberi ~22 sn. `minimumWidth` **10,6**.
- **N = 1,0 neden:** Tek başına yarış (12 adım) ve iki turlu kısayol (13 adım) bu tahtada ancak 1,0 sn'lik pencereyle güvenle kapanır. Kapı önünde bekleyen oyuncuya 1 adım için 1,0 sn yeter.

## Çözüm

1. **Tur 1:** `A×6 S×2 D×6`. C'ye bas (P1 ≈ 13Δ ≈ 3,3–3,5 sn). CLONE.
2. **Tur 2:**
   - `A×3` ile turkuaz kapının önüne (0,−1) git ve bekle.
   - Kapı açılınca `W` ile geç, `W` ile (0,1)'e çık.
   - **~3 sn bekle**, sonra `A` ile M'ye bas. CLONE.
3. **Tur 3:**
   - Yine `A×3` ile (0,−1)'de bekle. Kapı açılınca klon 2 ile birlikte geç (`W`), `W` ile (0,1)'e çık.
   - Bu kez doğuya dön: `D×3 W×2 A×6` ile (−3,3)'e git.
   - Mor kapı klon 2'nin gecikmeli basışıyla açılır. `S` ile kapıya, `S` ile çıkışa geç.

### Test dizisi (`LevelEighteenTests`)

```csharp
// Tur 1
yield return Move(Key.A, 6);
yield return Move(Key.S, 2);
yield return Move(Key.D, 6);
AssertCell(player, 3, -3);
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.A, 3);
AssertCell(player, 0, -1);
yield return WaitUntilOpen(cyanDoor, 5f);
yield return new WaitForSeconds(0.15f);          // klon 1'in basışıyla aynı kareye düşmesin
yield return Move(Key.W, 2);
AssertCell(player, 0, 1);
yield return new WaitForSeconds(3f);             // mor basışı geciktir
yield return Move(Key.A);
AssertCell(player, -1, 1);
yield return StartCloneTurn();
// Tur 3
yield return Move(Key.A, 3);
yield return WaitUntilOpen(cyanDoor, 5f);
yield return new WaitForSeconds(0.15f);
yield return Move(Key.W, 2);
yield return Move(Key.D, 3);
yield return Move(Key.W, 2);
yield return Move(Key.A, 6);
AssertCell(player, -3, 3);
yield return WaitUntilOpen(magentaDoor, 3f);
yield return Move(Key.S);
AssertCell(player, -3, 2);
yield return Move(Key.S);
// Level_18 → MainMenu
```

### Zamanlama (Δ ≈ 0,255–0,27 sn; saat tur başından)

- **P1** (klon 1 C'de, tur 2 ve 3): 13Δ ≈ 3,32–3,51. Turkuaz pencere [P1; P1 + 1,0].
- **Tur 2:**
  - Oyuncu (0,−1)'e ~0,57'de varır.
  - Turkuaz kapıya girişi Aₑ ≈ P1 + 0,17'dir. Kapanışa **pay 0,83 sn.**
  - (0,1)'e Aₑ + Δ'da varır. `Move` Aₑ + 2Δ'da döner, ardından 3,0 sn beklenir.
  - **P2** ≈ Aₑ + 3,55 ≈ 7,0–7,25.
- **Tur 3:**
  - Klon 2, turkuaz kapıya kayıttaki Aₑ'de girer. Kapı P1'de açıktır, pay 0,83'tür. Oyuncu da aynı anda girer, aktörler birbirini engellemez **[kod]**.
  - Oyuncu (−3,3)'e Aₑ + 12Δ ≈ Aₑ + 3,06–3,24'te varır ve ~0,3–0,5 sn bekler.
  - Mor kapı P2'de açılır. Oyuncu ≈ P2 + 0,03'te girer. Pencere P2 + 1,0'da biter, **pay ≈ 0,97 sn.**
- **Gereken gecikme:** P2 + 1,0 ≥ oyuncunun mor kapı girişi + 0,4 olmalı, yani P2 ≥ Aₑ + 13Δ − 0,6 ≈ Aₑ + 2,9. Test Aₑ + 3,55 kullanır (0,65 fazla). Üst sınır yoktur, oyuncu kapıda bekler.

## Neden çözülebilir, yanlış denemeler neden başarısız

1. **Tur 2'de mor anahtara hemen basmak (asıl yanlış deneme, L16 alışkanlığı):**
   - P2 = Aₑ + 2Δ ≈ Aₑ + 0,54. Mor pencere Aₑ + 1,54'te kapanır.
   - Tur 3'te oyuncu mor kapıya Aₑ + 13Δ ≈ Aₑ + 3,3–3,5'te varır ve (−3,3)'te çarpar. **Pay ≈ 1,8 sn** (test hızı).
   - Tur 3 en hızlı girdiyle oynansa bile 13 × 0,125 = 1,625 > 1,54 olur, deneme yine başarısızdır. 0,15 sn aralıkla pay 0,41 sn'dir.
   - Oyuncu tur 3'te mor kapının açılıp kapandığını uzaktan görür. Ders: "pencereyi benim varışıma göre aç".
2. **Önce mor anahtarı kaydetmek:** Turkuaz kapı kapalıdır. Oyuncu (0,−1)'de çarpar. Ders: rölenin sırası.
3. **İki turla çözmek:** Tur 2'de turkuaz pencereden geç, M'ye bas, mor kapıya koş. 13 adım en hızlı girdiyle ≥ 1,625 sn sürer (60 fps'te ≥ 1,84). Pencere 1,0 sn, **pay ≥ 0,6 sn.** Oyuncu (−3,3)'te çarpar.
4. **Tek başına yarış (tur 1):** C'ye bas ve turkuaz kapıya koş. 12 adım ≥ 1,5 sn, **pay ≥ 0,5 sn.**
5. **Tur 3'te geç kalmak:** Turkuaz kapı yalnız P1 + 1,0'a kadar açıktır. Klon 1 bir kez basar. Örneğin önce mor kapıyı izlemek için oyalanan oyuncu güneyde kalır. Ders: iki pencere tek bir koşuda sıraya girer.
6. **Kısayol kontrolü:**
   - **Kapı takozu:** Tur 2'de turkuaz kapı hücresinde durmak, klon 2'yi kapıyı süresiz açık tutan bir takoza çevirir. Ama o zaman M'ye kimse basmaz. Tur 3'te oyuncu kendisi basıp koşarsa 3. deneme gibi başarısız olur.
   - **Tur 3'te M'ye de basmak:** Zararsızdır. Oyuncunun basışı klon 2'nin geç basışından önce gelir, son basış klonunkidir. Geçerli bir varyanttır.
   - **Klon 2'yi izlemek:** Klon (0,1)'de bekleyip M'ye basar. İzleyen oyuncu mor kapıya hiç gitmez.
   - **Hiç kıpırdamamak:** Pencere açılmaz.
   - **Erken davranmak:** Kapalı kapıya atılan adım reddedilir, kayda girmez **[kod]**.
7. **Soft-lock yok:** Sıfırla düğmesi ya da sayaç.

## Kabul ölçütleri

- Menüde `LevelButton_18` → indeks **19**. 17 → 18 → MainMenu akışı çalışır.
- Klavye ve dokunmatik ile tam çözüm MainMenu'ye döner.
- Yanlış denemelerde beklenen konumlar:
  - 1. deneme: oyuncu (−3,3)'te, mor collider açık.
  - 2. deneme: (0,−1)'de, turkuaz collider açık.
  - 3. deneme: (−3,3)'te.
  - 5. deneme: (0,−1)'de.
- Portre ve yatayda iki anahtar, iki kapı, çıkış ve üç bölge güvenli alanda görünür. Dünya kadrajı ~10,6 birimdir. Dilimli halkalar portrede okunur.

### Test listesi (`LevelEighteenTests`)

1. `MenuSelectionLoadsLevelEighteen`: oyuncu (3,−1).
2. `KeyboardRelayTheWindows` ve `TouchRelayTheWindows`: yukarıdaki dizi, sonunda `MainMenu`.
3. `PressingMagentaAtOnceMissesThePlayer`: Tur 2'de `Move(W,2)` sonrası bekleme yok. Tur 3 aynı. Beklenen: oyuncu (−3,3)'te çarpar. Kapanış–varış farkını ölç (≥ 0,4).
4. `MagentaFirstHitsTheCyanDoor`: Tur 1 `A×3 W` → oyuncu (0,−1).
5. `TwoTurnsAreNotEnough`: Tur 2'de M'ye bas, `MoveAt(...,0.15)` ile mor kapıya koş → (−3,3).
6. `LateInTurnThreeMissesTheCyanWindow`: Tur 3'te 5 sn bekle, sonra `A×3 W` → (0,−1).
7. `LevelSeventeenTests` çözümü: sonda `Level_18` beklenir.
8. `TimedSwitchTests.CloneStepIntoClosedTimedDoorIsSkipped` bu sahneyi kullanır (bkz. mekanik notu).

## Uygulama notları

- `Assets/Scenes/Level_18.unity`, Level_17'den türetilir. İkinci anahtar ve kapı çifti mor (`Switch_2` → magenta **[kod: InferFromId]**).
  - Turkuaz kapının geçişi z eksenindedir.
  - Mor kapının geçişi de z eksenindedir: (−3,3)'ten güneye girilir, düz devam edilerek çıkışa inilir.
- Build indeksi 19. `LevelButton_18` 2. sayfada yer alır (T11).

## Riskler ve açık sorular

1. **1. yanlış denemenin hız payı:** Kuramsal en yüksek hızda (her adım tam 0,125 sn) bile mor pencere 0,085 sn ile kaçar. 60 fps'te 0,3 sn, 0,15 sn aralıkla 0,41 sn ile kaçar. Test, 0,4 kuralını test hızında ölçer (~1,8 sn).
2. **Kare sırası:** Turkuaz pencereye girişte 0,15 sn bekleme şart (mekanik notu §10). Yoksa tur 3'te klon 2 ile klon 1'in basışı aynı kareye düşebilir.
3. Zorluk "orta" hedefinde. 3 tur ve iki zamanlama var, ama her biri tek başına L16 ve L17'de öğretildi.
4. Önerilen ipucu: **"One clone opens the way for the next. Time the second switch for yourself."**
