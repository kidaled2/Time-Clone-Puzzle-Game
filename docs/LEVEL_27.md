# Bölüm 27 — Zaman Kapısı (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T16). Mekanikler: [MECHANIC_TIMED_SWITCH](MECHANIC_TIMED_SWITCH.md) + [MECHANIC_TELEPORTER](MECHANIC_TELEPORTER.md). **[kod]** = depoda doğrulandı (11 Aralık 2026, `66453f3` + çalışma ağacı), **[niyet]** = uygulanınca doğrulanacak.

> **Güncelleme (1 Ocak 2027):** Bölüm artık **tek klonla** oynanır (`maxTurns: 2`). Aşağıdaki iki klonlu tasarım geçmiş kaydıdır; geçerli çözüm şudur:
>
> 1. **Tur 1:** `D×4` ile plakaya geç ve bekle (~3 sn, oyuncu mor kapıdan geçsin). Sonra `A` (pedden ana karaya dönülür), `A`, `D` (yeniden adaya), `A` ile anahtara bas. CLONE.
> 2. **Tur 2:** Klon pedden çıkınca `D×3` ile geç, `W×2 A W×2 D×4 S×2`, anahtar açılınca `S×2`.
>
> Ders: tek kayıt iki işi sırayla yapar. Yalnız plakayı tutmak son kapıyı, klonun arkasından geçmek ilk kapıyı kapalı bırakır. Testler: `LevelTwentySevenTests`.

## Amaç

- Anahtar, ışınlayıcının öbür yakasında, B'nin hemen yanındadır. Kapı da o yakadadır ama B'den 12 adım uzaktadır. Pencere kısadır (N = 1,0 sn).
- **Yeni etkileşim tek: ped tek kişiliktir, bu yüzden sıra pencereyi belirler.** Eşte duran aktör, A'ya adım atan herkesi durdurur (M2 kural 3–4). Anahtar B'ye bitişik olduğu için basan klon ya B'de bekler ve arkadakileri tıkar, ya da pedden **son** geçer. Doğru çözümde oyuncu, basacak klondan **önce** geçer.
- L17/L24'ten farkı: Beklemenin yeri değil, **pedden geçiş sırası** sorulur. "Klonun arkasından git" alışkanlığı (L14, L24) burada başarısız olur.
- Ön koşul: 17 (basışı geciktirmek), 19–20 (dolu eş adımı engeller). Kutu, ışın ve çöken karo yoktur.

## Düzen (7×7, yalnız zemin)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z), x −3…3, z −3…3.

```
 z\x  -3   -2   -1    0    1    2    3
  3    ~    ~    .    .    .    .    .
  2    ~    ~    .    #    #    #    .
  1    ~    ~    .    .    #    #    .
  0    ~    ~    #   [m]   #    #   [c]
 -1    ~    ~    T   (B)  Pm    #    E
 -2    ~    ~    ~    ~    ~    ~    ~
 -3    S    .    .   (A)   ~    ~    ~
```

- `S` başlangıç (−3,−3). Ana kara yalnız z = −3 sırasıdır: S, (−2,−3), (−1,−3), `(A)` daire ped (0,−3).
- **Ada:** `(B)` daire ped (0,−1). B bir göbektir; üç komşusu vardır:
  - `T` turkuaz zamanlı anahtar `CyanSwitch` (−1,−1), `Switch_1`, **N = 1,0 sn**. Çıkmaz cep.
  - `Pm` mor plaka `Plate_2` (1,−1). Çıkmaz cep.
  - `[m]` `MagentaDoor` (0,0), Pm'ye bağlı.
- **Halka yolu** (mor kapıdan sonra): (0,1) → (−1,1) → (−1,2) → (−1,3) → (0,3) … (3,3) → (3,2) → (3,1) → `[c]` `CyanDoor` (3,0) → `E` çıkış (3,−1), yeşil.
- `#` duvar, `~` boşluk. (−1,0), (0,2), (1,0), (2,−1) duvarı, cepleri ve halkayı birbirinden ayırır.
- **Mesafeler:** S→A 3 adım (`D×3`). B→cyan kapı 12 adım (`W W A W W D×4 S×3`). T→cyan kapı, ped üzerinden 15 adım (B'ye basınca A'ya dönülür).

## Ayarlar

- `LevelConfig_27`: `levelName: Level_27`, `levelIndex: 27`, `maxTurns: 3` (2 klon), `nextSceneName: Level_28`, `nextSceneIndex: 29`.
- `TurnTimer.turnDuration: 75`. Çözüm ~5 sn sürer, ama doğru sırayı bulmak deneme ister. Par rehberi ~6 sn.
- `minimumWidth` **10,6** (7×7, L17 değeri).
- **Neden 2 klon:** Pm (mor kapı) kalıcı tutulmalı, anahtara bir klon basmalı. Oyuncu iki kapıdan da geçer.

## Çözüm

1. **Tur 1 (klon 1 = plaka):** `D×3` ile A'ya bas, B'ye çık. `D` ile Pm'ye geç. CLONE.
2. **Tur 2 (klon 2 = anahtar):** `D×2` ile A'nın önüne (−1,−3) gel. **Ana karada ~3,8 sn bekle.** `D` ile ışınlan, `A` ile T'ye bas. CLONE.
3. **Tur 3:** `D×2`. Klon 1 B'den çıkınca (~0,8 sn) `D` ile ışınlan: oyuncu klon 2'den **önce** geçer. `W×2 A W×2 D×4 S×2` ile (3,1)'e git. Klon 2 ~4,6 sn'de basınca `S` kapı, `S` çıkış.

### Test dizisi (`LevelTwentySevenTests`)

```csharp
// Tur 1
yield return Move(Key.D, 3);              // kayıt t=0; A → B ~0,54
yield return Move(Key.D);                 // Pm (1,-1) ~0,81
Assert.That(magentaDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.D, 2);              // (-1,-3) ~0,30
yield return new WaitForSeconds(3.76f);   // ~4,33
yield return Move(Key.D);                 // A → B ~4,33
yield return Move(Key.A);                 // T (-1,-1) ~4,60 = basış p
yield return StartCloneTurn();
// Tur 3
yield return Move(Key.D, 2);              // ~0,30; dönüş ~0,57
yield return new WaitForSeconds(0.65f);   // klon 1 B'yi 0,81'de bırakır
yield return Move(Key.D);                 // A → B ~1,22
yield return Move(Key.W, 2);              // mor kapı ~1,49 (B boşalır), (0,1)
yield return Move(Key.A);
yield return Move(Key.W, 2);
yield return Move(Key.D, 4);
yield return Move(Key.S, 2);              // (3,1) ~4,19
AssertCell(player, 3, 1);
yield return WaitUntilOpen(cyanDoor, 3f); // açılış ~4,60
yield return Move(Key.S);                 // kapı (3,0) ~4,75
yield return Move(Key.S);                 // E (3,-1)
// Level_27 → Level_28
```

### Zamanlama (Δ ≈ 0,255–0,27; tur 2–3 saati tur başından)

- **Klon 1:** B'de 0,54–0,81, Pm'de 0,81'den itibaren (tetik ~0,94).
- **Tur 3 ped sırası:** oyuncunun A adımı 1,22, klon 1 B'yi 0,81'de bırakır: **pay 0,41**. Oyuncu B'yi 1,49'da bırakır, klon 2 A'ya 4,33'te basar: **pay 2,84**.
- **Mor kapı:** oyuncu 1,49'da girer, Pm ~0,94'ten beri dolu: **pay 0,55**.
- **Pencere:** basış 4,60 → [4,60; 5,60]. Kapı adımı 4,75. Açılışa 0,15 (test deseni), **kapanışa pay 0,85**. Alt sınır: kapıya 4,46'da varan oyuncu için p ≥ 3,86. Geç basışta oyuncu (3,1)'de bekler, üst sınır yalnız sayaçtır.

## Neden çözülebilir, yanlış denemeler neden başarısız

**Zorunlu yapı:** T, B'ye bitişiktir ve ondan başka komşusu yoktur. Basan aktör B'yi ancak T'ye adım atarak bırakır, yani basış anı = B'den çıkış anı. B'den sonra kapıya en az 12 adım vardır. 12 × 0,125 = 1,5 sn > N = 1,0. Bu yüzden basan klondan **sonra** pedden geçen hiçbir aktör pencereye yetişemez (en hızlı girdide bile **pay 0,5 sn**).

1. **Klonu izlemek (asıl yanlış deneme):** Tur 2 doğru. Tur 3'te oyuncu ana karada klon 2'yi bekler, onun ardından geçer.
   - Klon 2 B'de 4,33–4,60. Oyuncu A'ya en erken ~4,75'te basar, kapıya 4,75 + 12Δ ≈ 7,99'da varır (en hızlı girdiyle 6,25). Pencere 5,60'ta kapanır. **Pay ≥ 0,65 sn.**
   - Görülen: A'nın irisi "X" ile kapalı (eş dolu), sonra halka oyuncu yoldayken boşalır, kapı (3,1)'de kapalı.
2. **Pedin üstünde beklemek (L17 alışkanlığı):** Tur 2'de `D×2`, 0,65 sn bekle, `D` (B ~1,22), B'de 3,4 sn dur, `A` ile T'ye bas (p ≈ 4,60, aynı basış).
   - Tur 3'te klon 2, B'yi 1,22–4,60 arasında tutar. Oyuncunun A adımı engellenir **[kod: çalışma ağacı, PlayerMovementController `TeleportResult.Blocked`]** ve kayda girmez. Sonuç 1. deneme ile aynıdır. **Pay ≥ 0,65 sn.**
   - Görülen: oyuncu A'nın önünde çarpar, klon 2 pedin üstünde dikilir.
3. **Hemen basmak:** Tur 2 `D×2`, 0,65 sn, `D`, `A` (p ≈ 1,49). Pencere 2,49'da kapanır; oyuncu klon 1 ile klon 2 arasındaki boşluktan (0,81–1,22) geçse bile kapıya ~4,2'de varır. **Pay 1,7 sn** (Δ = 0,27). Görülen: halka oyuncu halka yolunun başındayken boşalır.
4. **Kısayol kontrolü:**
   - **Tek başına:** T'den kapıya ped üzerinden 15 adım = 1,875 sn > 1,0. **Pay 0,875.**
   - **Durmak / ilk adımdan önce beklemek:** Kayıt ilk adımda başlar **[kod]**, 3. deneme gibi.
   - **Daha az klon:** Pm'yi tutan olmazsa mor kapı kapalı; anahtara basan olmazsa turkuaz kapı kapalı.
   - **Kapı takozu:** Pencerede kapı hücresine ancak oyuncu yetişir; ona zaten gerek yoktur.
   - **Sıra tersi (tur 1 anahtar, tur 2 plaka):** Çalışır. Tur 1'de ~4 sn ana karada beklenir, klon 2 pede erken (~0,85) geçer. Aynı sıra dersi, ek çözüm olarak kabul edilir.
5. **Soft-lock yok:** Ada ile ana kara arasında ped her iki yönde çalışır (T ve Pm cebinden B'ye basmak A'ya döndürür). Sıfırla gerekmez.

## Kabul ölçütleri

- Menüde `LevelButton_27` → indeks **28**. L26 → L27 → L28 akışı çalışır.
- Klavye ve dokunmatik çözüm Level_28'e geçer.
- 1. ve 2. denemede oyuncu (3,1)'de kalır, cyan collider açıktır; 2. denemede tur 3 kaydında engellenen A adımı yoktur.
- Portre 1080×2340 ve yatay 1280×720'de iki ped, iki cep, halka yolu, iki kapı ve çıkış görünür. Kadraj ~10,6.
- Gri tonlamada: pedler daire şeklinden ve kapalı irisin "X"inden, anahtar dilim halkasından okunur.

### Test listesi (`LevelTwentySevenTests`)

1. `MenuSelectionLoadsLevelTwentySeven`: oyuncu (−3,−3).
2. `KeyboardTimeGate`, `TouchTimeGate`: yukarıdaki dizi, sonunda `Level_28`.
3. `FollowingThePresserIsTooLate`: 1. deneme; kapanış ile (3,1)'e varış farkı ≥ 0,4.
4. `PresserWaitingOnThePadBlocksYou`: 2. deneme; oyuncunun A adımı engellenir, `TeleporterPad.State == Closed`.
5. `SoloRunThroughThePadIsTooSlow`: `MoveAt(…, 0.15f)` ile T'ye bas, ped üzerinden koş, (3,1)'de çarp.
6. `LevelTwentySixTests` çözümü: sonda `Level_27`.

## Uygulama notları

- Sahne Level_19'dan (ped çifti) ve Level_17'den (zamanlı anahtar/kapı) türetilir. Boşluklar birleşik bloklarla (batch ≤ 120).
- `LevelConfig_26`: `nextSceneName: Level_27`, `nextSceneIndex: 28`. `LevelTwentySixTests.Solve` beklenen sahne `Level_27`.
- Kapı yönleri: mor ve turkuaz kapı z ekseni boyunca geçilir.

## Riskler ve açık sorular

1. Klonun ped çözümü (`CloneController` içinde `Resolve`) bu notun yazıldığı anda çalışma ağacında yoktu; yalnız oyuncu tarafı vardı **[kod]**. Testler klonun B'ye çıktığını doğrulamalıdır.
2. Tur 3'te oyuncunun klon 1 ile klon 2 arasındaki geçişi 0,41 sn pay taşır; dokunmatikte insan zamanlaması rahattır ama cihazda doğrulanmadı (T7).
3. Önerilen ipucu: **"One at a time through the pad — let the switch go last."**

## Uygulama sonucu (T16)

- Düzen notta yazıldığı gibi kuruldu. `#` ve `~` hücreleri görünmez Wall engelleyicileridir. İki kapı z ekseni boyunca geçilir (dönüş 0).
- Test tur 3'te ped önünde 0,65 yerine **0,8 sn** bekler: klon 1 B'yi tahminden ~0,15 sn geç bırakır, 0,65 ile pay 0,33 kalıyordu.
- `SoloRunThroughThePadIsTooSlow` tek turda koşulamaz: mor kapıyı tutan yoksa halka yoluna girilmez. Test önce plaka turunu kaydeder, sonra 2. turda tek başına basıp koşar.
- Ölçülen: ped payı 0,47–0,48 sn, klon 2 B'ye oyuncudan 2,80 sn sonra varır, kapıda kalan pencere 1,00 sn; klonu izlemek 2,04 sn, tek başına koşu 1,31 sn geç kalır.
