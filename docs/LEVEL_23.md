# Bölüm 23 — Kimin İşi (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T14). Mekanik: [MECHANIC_LASER_GATE](MECHANIC_LASER_GATE.md). **[kod]** = depoda doğrulandı (`6920816` + çalışma ağacı), **[niyet]** = uygulanınca doğrulanacak.

## Amaç

İki ışın, bir kutu, iki klon. Yeni etkileşim tek: **kutu katıdır, klon değildir.**

- Cyan ışın, tek şeritlik zorunlu bir koridorun boyunca uzanır. Klon orada durursa yol açık kalır, çünkü aktörler birbirinin içinden geçer. Kutu orada durursa koridoru tıkar.
- Amber ışın açık bir köşededir. Kutu orada kimseyi rahatsız etmez.
- Üçüncü iş mor plakadır ve yalnız aktör tutar. Doğru dağılım tektir: kutu amber ışına, klon 1 cyan ışına, klon 2 plakaya.
- Yanlış eşleşme (kutu cyan ışına) kapıyı açar ama koridoru kalıcı olarak tıkar. Görünür bir kilitlenmedir, Sıfırla ile çözülür.
- Ön koşul: 22 (ışın, kutu tutucu), 8 ve 18 (iki klon).

## Düzen (7×7 + bir kenar direği, yalnız zemin)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z), x −3…3, z −3…3.

```
 z\x  -3   -2   -1    0    1    2    3
  3    E   [a]  [m]   .    M    .    .
  2    #    #    #    #    #   [c]   #
  1    #    #    #    #    #    .    #
  0    Yc   =    =    =    =    =    Rc     = cyan ışın koridoru
 -1    #    #    .    #    #    #    Ra     (−1,−1) koridor girişi
 -2    .    .    .    K    .    .    |      | = amber ışın hücresi
 -3    S    .    .    .    .    .    |
                                     Ya (3,−4), kenar sırasında
```

- `S` başlangıç (−3,−3). `K` kutu (0,−2).
- **Alt bölge** (z −3…−2, 14 hücre) ile koridor arasındaki tek bağlantı giriş hücresidir (−1,−1).
- **Cyan ışın** `Gate_1`: yayıcı Yc (−3,0), alıcı Rc (3,0). Işın hücreleri (−2…2, 0). Koridorun kuzeyi ve güneyi duvardır. Koridordan çıkış (2,1)'dir.
- `[c]` `CyanDoor` (2,2). Işına 2 adım uzaktadır, komşu değildir.
- **Amber ışın** `Gate_3`: yayıcı Ya (3,−4) kenar sırasındadır. Alıcı Ra (3,−1) duvar sırasındadır. Işın hücreleri (3,−3) ve (3,−2). Kutu buraya girince çıkamaz: doğuda kenar, kuzeyde Ra, güneyde Ya vardır.
- `[a]` `AmberDoor` (−2,3), `Gate_3`'e bağlıdır. `[m]` `MagentaDoor` (−1,3), `M` mor plaka `Plate_2` (1,3). Plaka kapıya 2 adım uzaktadır, komşu değildir.
- `E` çıkış (−3,3). Üst sıra: Dc → (2,3) → M → (0,3) → `[m]` → `[a]` → E. Kapılar arka arkaya durur.
- `#` duvar ya da boşluk bloğu.

## Ayarlar

- `LevelConfig_23`: `levelName: Level_23`, `levelIndex: 23`, `maxTurns: 3` (2 klon; `Range(1,3)` **[kod: LEVEL_20 notu]**), `nextSceneName: MainMenu`, `nextSceneIndex: 0`. Bu, zincirin şimdilik sonudur. L24 gelince güncellenir.
- Build indeksi **24**. Menüde `LevelButton_23` → 24.
- `TurnTimer.turnDuration: 90`. Çözüm ~14 sn sürer (1,4 + 3,0 + 6,0 sn ve tur geçişleri). Par rehberi ~16 sn.
- `minimumWidth` **10,9**: 7×7 için 10,6 (L17 **[kod: LEVEL_17 notu]**), üstüne kenar direği Ya için 0,3. QA, portrede Ya'nın ve çıkışın kesilmediğini doğrular.

## Çözüm

1. **Tur 1 (klon 1 = cyan ışın):** `D×2`, `W×3` ile koridora (−1,0) gir, `A` ile (−2,0)'da dur. CLONE.
2. **Tur 2 (klon 2 = plaka):** Klon 1 ~1,08 sn'de ışını keser. Oyuncu aynı yoldan koridora girer, `D×3` ile (2,0)'a, `W×3` ile kapıdan (2,3)'e geçer, `A` ile plakada (1,3) durur. CLONE.
3. **Tur 3:** Oyuncu `W`, `D×2` ile kutunun batısına gelir, `D×3` ile kutuyu amber ışına (3,−2) iter. `A×3`, `W×2` ile koridora, `D×3`, `W×3` ile cyan kapıdan geçer, `A×5` ile plakayı, mor kapıyı, amber kapıyı geçerek çıkar.

- Eşdeğer: kutu tur 1'de itilir, sonra koridora gidilir. Bu durumda klon 1 her turda kutuyu da iter ve tur 3'te kutuya dokunulmaz. Klonun itişiyle aynı anda itmeye çalışmak, mekanik notundaki yarış riskine yol açar.

### Test dizisi (`LevelTwentyThreeTests`)

```csharp
// Tur 1
yield return Move(Key.D, 2);              // (-1,-3)
yield return Move(Key.W, 3);              // (-1,-2), giriş (-1,-1), ışın (-1,0) ~1,08 sn
yield return Move(Key.A);                 // (-2,0) ~1,35 sn
Assert.That(cyanDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.D, 2);
yield return Move(Key.W, 3);              // (-1,0)
yield return Move(Key.D, 3);              // (2,0)
yield return Move(Key.W);                 // (2,1): ışından iniş, klon 1 hâlâ ışında
yield return Move(Key.W, 2);              // kapı (2,2), (2,3)
yield return Move(Key.A);                 // plaka (1,3) ~3,0 sn
Assert.That(magentaDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 3
yield return Move(Key.W);                 // (-3,-2)
yield return Move(Key.D, 2);              // (-1,-2)
yield return Move(Key.D, 3);              // kutu (3,-2), oyuncu (2,-2) ~1,38 sn
Assert.That(amberDoor.enabled, Is.False);
yield return Move(Key.A, 3);              // (-1,-2)
yield return Move(Key.W, 2);              // (-1,0)
yield return Move(Key.D, 3);              // (2,0)
yield return Move(Key.W, 3);              // (2,1), kapı (2,2) ~4,08 sn, (2,3)
yield return Move(Key.A, 5);              // plaka, (0,3), mor kapı, amber kapı, çıkış
// Level_23 → MainMenu
```

### Zamanlama (Δ ≈ 0,255–0,27 sn; tur 2–3 saati tur başından)

- **Klon 1:** Işına (−1,0) 4Δ ≈ 1,08 sn'de girer, (−2,0)'da kalır. Kesme tur boyunca sürer.
- **Klon 2:** Tur 2 kaydında plakaya 11Δ + 0,03 ≈ 3,0 sn'de çıkar.
- **Tur 2 oyuncusu:** (2,0)'dan (2,1)'e ~2,19 sn'de iner. Klon 1, 1,08'den beri ışındadır. **Pay ≈ 1,1 sn.** Cyan kapıya ~2,46 sn'de girer.
- **Tur 3 oyuncusu:** Cyan kapı ~4,08 sn (klon 1'den 3,0 sn sonra), mor kapı ~5,16 sn (klon 2'den 2,2 sn sonra), amber kapı ~5,43 sn (kutu 1,38'den beri). Üç tutucu da kalıcıdır, kapanma penceresi yoktur.

## Neden çözülebilir, yanlış denemeler neden başarısız

**Zorunlu dağılım:**
- Plaka aktör ister. Kutu basmaz **[kod]**.
- Kutu cyan ışına yalnız koridor girişinden girer, oraya girince koridoru tıkar.
- Bu yüzden kutu amber ışına gider. Klonlar cyan ışın ve plakayı tutar.
- Klon 1 tek başına kaydedilir. Plaka cyan kapının arkasındadır, bu yüzden klon 1 ancak cyan ışını tutabilir. Klon 2 plakayı tutar.
- Tek klon iki işi sırayla yapamaz: ışından inen klonun arkasında cyan kapı hemen kapanır.

1. **Kutu cyan ışına (asıl yanlış deneme, tıkaç):** Tur 1: `D×4` → (1,−3), `W` → (1,−2), `A` ile kutuyu (−1,−2)'ye it. `S`, `A` ile (−1,−3)'e geç, `W×2` ile kutuyu girişten koridora (−1,0) it.
   - Cyan kapı açılır, ama kutu koridorun tek girişini doldurur. Kuzeye itme reddedilir: (−1,1) duvardır. Doğuya itmek için kutunun batısında (−2,0) durmak gerekir, oraya ulaşılamaz.
   - **Görülen:** Cyan kapı açıktır, ışın girişte kıvılcımla biter, oyuncu kutuya çarpar. Kutu, giriş hücresinde (−1,−1) kalırsa da sonuç aynıdır: geri çekilemez, çünkü güneyden yalnız kuzeye itilebilir.
   - **Kurtarma:** Sonraki turlar kutuyu başa alır, ama klon 1 aynı itişi tekrarlar. Doğru yol **Sıfırla**'dır **[kod: RestartLevel]**. İpucu: "Clones don't block the way. Boxes do."
2. **İki klon iki ışında:** Tur 1 klon 1 cyan ışında, tur 2 klon 2 amber ışında (3,−3). Tur 3'te plakayı kimse tutmaz. Oyuncu plakadan indiği an mor kapı kapanır. **Görülen:** Mor kapı (−1,3) kapalı, oyuncu (0,3)'te. Kutu kullanılmadan kalır.
3. **Kutuyu unutmak:** 1. ve 2. tur doğru, tur 3'te kutu itilmez. Oyuncu mor kapıdan geçer, amber kapıda (−2,3) çarpar. **Görülen:** Amber alıcının merceği yanar (ışın sağlam), kapı kapalı. Kutunun bir işi olduğu anlaşılır.
4. **Kısayol kontrolü:**
   - **"Kutuyu ışına it, tek başına geç":** Kutu amber ışına itilirse yalnız amber kapı açılır. Cyan kapı için koridorda biri kalmalıdır. Kutu cyan ışına itilirse 1. denemedir. **Tek başına çözüm yoktur.**
   - **Tek klonla (tur 2'de bitirmek):** Klon 1 cyan ışında, kutu amber ışında, oyuncu plakaya çıkar. Plakadan indiği an mor kapı kapanır. Klon 1 plakaya gidemez, cyan kapı arkasından kapanır.
   - **Kutuyu plakaya götürmek:** Kutu koridora girerse tıkar, üst sıraya hiç çıkamaz. Çıksa da basmaz.
   - **Koridorda sıra:** Klon 1 (−2,0)'da, girişin batısında durur. Oyuncu ve klon 2 doğuya yürür. Aktörler birbirini engellemez (Wall dışı **[kod: engel sorgusu]**).
   - **Komşuluk:** Cyan kapı ile ışın arasında (2,1) hücresi vardır. Amber kapı ile amber ışın arası uzaktır. Plaka ile mor kapı arasında (0,3) hücresi vardır. Tek başına geçiş yoktur.
5. **Soft-lock:** Yalnız 1. denemede ve kutunun köşeye itilmesinde oluşur. İkisinde de durum görünürdür. Sıfırla ya da sayaç çözer.

## Kabul ölçütleri

- Menüde `LevelButton_23` → indeks 24. L22 → L23 → MainMenu akışı çalışır.
- Klavye ve dokunmatik ile tam çözüm MainMenu'ya döner.
- Tıkaç denemesinde kutunun `LogicalPosition`'ı (−1,0), cyan kapı açık, oyuncu (−1,−1)'de ve son `W` kayda girmemiş.
- 2. ve 3. yanlış denemelerde oyuncu ilgili kapının önünde kalır, o kapının collider'ı açıktır.
- Tur 3'te üç kapı, oyuncu çıkana kadar hiç kapanmaz.
- Portre 1080×2340 ve yatay 1280×720'de koridor, dört direk, kutu, üç kapı, plaka ve çıkış görünür. Dünya kadrajı ~10,9 birimdir.
- Gri tonlamada iki ışın, uzunluk ve kıvılcımdan okunur. Cyan ve amber kapılar üst kenar çubuğuyla plaka kapısından ayrılır.

### Test listesi (`LevelTwentyThreeTests`)

1. `MenuSelectionLoadsLevelTwentyThree`: oyuncu (−3,−3).
2. `KeyboardWhoseJob` ve `TouchWhoseJob`: yukarıdaki dizi, sonunda `MainMenu`.
3. `BoxInTheCorridorBlocksTheWay`: yanlış deneme 1, tek turda.
4. `TwoClonesOnBeamsLeaveThePlateEmpty`: yanlış deneme 2. Tur 1 çözümdeki gibi. Tur 2: `D×6` ile (3,−3)'te, amber ışında dur. Tur 3: kutuya dokunmadan koridor, cyan kapı ve plaka üstünden `A×2` ile (0,3)'e, sonra `A`. Beklenen: (0,3)'te mor kapı kapalı.
5. `ForgettingTheBoxStopsAtTheAmberDoor`: yanlış deneme 3.
6. `LevelTwentyTwoTests` çözümü: sonda `Level_23`.

## Uygulama notları

- `Assets/Scenes/Level_23.unity`, Level_22'den türetilir. Koridor duvarları (z −1 ve z 1 sıraları) ve üst sıradaki boşluk blokları birleştirilmiş birkaç blokla kurulur (batch bütçesi ≤ 120).
- Ya (3,−4) kenar sırasındadır. Diorama tabanı o hücreyi taşıyacak kadar uzatılır, ya da direk kenarın dış yüzüne gömülür.
- Kapı yönleri: `CyanDoor` (2,2) z ekseni boyunca, `MagentaDoor` ve `AmberDoor` x ekseni boyunca geçilir.

## Riskler ve açık sorular

1. **Tıkaç yanlış denemesi üç itme ister** (batı, sonra iki kez kuzey). Kasıtlı bir hamledir, kazara olmaz. Yine de bu deneme "tek başıma geçeyim" planının doğal sonucudur. İstenirse kutu (−1,−2)'ye konarak deneme tek itmeye indirilebilir. O zaman girişe yürüyen oyuncu kutuyu kazara iter (kaçınılan risk).
2. **Plaka yine eski bir mekaniktir:** Üçüncü iş için gereklidir. İki klonlu iki ışınlı bir tahtada, plaka olmazsa kutu gereksiz kalır (iki klon iki ışını tutar).
3. Kenar direği Ya tahtayı 7×8'e çıkarır (≤ 8×8). QA portre kadrajını ölçer.
