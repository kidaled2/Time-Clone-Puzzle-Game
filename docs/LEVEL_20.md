# Bölüm 20 — Kapıyı Tut (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T13). Mekanik: [MECHANIC_TELEPORTER](MECHANIC_TELEPORTER.md). **[kod]** = depoda doğrulandı (`6920816`), **[niyet]** = uygulanınca doğrulanacak.

## Yol haritasından sapma: 1/2 yerine 2 klon / 3 tur

Yol haritası 1 klon / 2 tur diyordu. Bu kurgu, "B'de durarak klonu durdur" fikrini **zorunlu kılamaz**:

- 2 turlu bir bölümde 1. tur yalnız kayıttır. Klon, 1. turda yürünebilen herhangi bir yolu tekrar eder.
- B'de durarak klonu bir C hücresinde durdurmak, kaydı C'de bitirmekle **aynı sonucu** verir. Klon C'ye aynı anda varır ve orada kalır. C de 1. turda yürünebilir.
- Bu yüzden oyuncu her zaman "kaydı plakada bitir" çözümünü seçebilir ve yeni fikir atlanır.

Durdurmayı zorunlu kılmanın tek yolu, **aynı kaydın iki turda farklı davranması**dır:

- Klon 1, 2. turda yolunun tamamını yürümelidir (ışınlanıp bir iş yapar).
- 3. turda ise oyuncu onu pedin önündeki plakada durdurur.

Bu yüzden bölüm **2 klon / 3 tur** olur. Zorluk "orta-zor"a çıkar. Klon 1'in dönüp plakaya yeniden basması (durdurmasız alternatif) tek kullanımlık bir köprüyle (çöken karo, L13) kapatılır.

Kullanıcıya bildirilecek: Mevcut bölümleri etkilemez. İstenirse L20 ile L21'in sırası değiştirilebilir (bkz. Riskler).

## Amaç

Yeni etkileşim tek: **eş pedi tutan aktör, oraya ışınlanacak klonu durdurur. Klon olduğu hücrede kalır.**

- Klon 1, 2. turda turkuaz plakadan geçip ışınlanır ve adadaki mor plakayı tutar. Bu, oyuncu 2'nin kehribar plakaya ulaşmasını sağlar.
- 3. turda oyuncu B'yi **doğru anda** tutar ve klon 1'i turkuaz plakanın üstünde durdurur. Sonra mor plakayı klon 2 geçene kadar kendisi tutar.
- Ön koşul: 8 (iki klon), 13 (çöken karo), 19 (ped). Kutu ve rampa yoktur.

## Düzen (7×6, yalnız zemin, y = 0,5)

W = +Z, S = −Z, A = −X, D = +X. Tahta x −3…3, z −3…2, merkez (0, −0,5).

```
 z\x  -3    -2    -1     0     1     2     3
  2    ~     ~     ~     ~     ~     ~     E
  1   (B)    K    Pm     .    [c]    .    [a]
  0    ~     ~     ~     ~     ~     ~     ~
 -1   (A)   Pc     ~    Pr    [m]    .     .
 -2    .     .     ~     ~     ~     ~     .
 -3    S     .     .     .     .     .     .
```

- `S` başlangıç (−3,−3).
- `(A)` daire ped (−3,−1), `(B)` daire ped (−3,1).
  - A'nın komşuları: Pc ve (−3,−2).
  - B'nin tek komşusu K'dir.
- `Pc` turkuaz plaka (−2,−1). A'ya **doğudan** girilen hücredir. Komşuları A ve (−2,−2).
- `K` çöken karo `CollapsingTile` (−2,1), `collapseDelay = 0,05` (alanın alt sınırı **[kod: Min(0.05f)]**). Tek kullanımlık köprüdür: üstünden geçen ayrılınca hemen düşer. Bir sonraki adım en erken 0,125 sn sonra kabul edildiği için **[kod: isMoving]** kimse geri basamaz. Adadaki batı cebi {B} ile doğu kısmı yalnız K ile bağlıdır.
- `Pm` mor plaka (−1,1).
- `[c]` turkuaz kapı (1,1), Pc'ye bağlı. `[a]` kehribar kapı (3,1), Pr'ye bağlı.
- `E` çıkış (3,2), yeşil. Komşuları (2,2) boşluk ve kehribar kapıdır.
- `Pr` kehribar plaka (0,−1). Tek girişi `[m]` mor kapı (1,−1), Pm'ye bağlı.
- Ana kara yolu:
  - z = −3 sırası tamamen zemindir.
  - z = −2 sırasında yalnız (−3,−2), (−2,−2) ve (3,−2) zemindir.
  - z = −1'de (2,−1) ve (3,−1) zemindir.
- Gri tonlamada eşleşme bölgeyle okunur. Turkuaz plaka pedin yanındadır. Mor plaka adadadır, mor kapı ana karadadır. Kehribar plaka cepte, kehribar kapı çıkışın önündedir. Ayrıca her kapı kendi plakası basılınca açılır.
- **Mesafeler (adım):**
  - S→A doğrudan: 2 (`W W`)
  - S→Pc→A: 4 (`D W W A`)
  - S→mor kapı girişi: 10 (`D×6 W×2 A A`). Mor kapıya girmek en erken 10. adımdır (indeks 9).
  - B→Pm: 2 (`D D`)
  - Pm→E: 5 (`D×4 W`)

## Ayarlar

- `LevelConfig_20`: `levelName: Level_20`, `levelIndex: 20`, `maxTurns: 3` (2 klon; `Range(1,3)` **[kod: LevelConfig.cs:11]**), `nextSceneName: Level_21`, `nextSceneIndex: 22`.
- `TurnTimer.turnDuration: 90`. Çözüm ~10 sn sürer. Par rehberi ~12 sn.
- `minimumWidth` **9,9**: (7+6)/√2 ≈ 9,2, üstüne 0,7 pay.

## Çözüm

1. **Tur 1:** `D W W` ile turkuaz plakaya (Pc) çık, `A` ile A'ya bas ve B'ye çık. `D D` ile K'yi geç (K arkanda çöker) ve Pm'ye bas. CLONE.
2. **Tur 2:** `D×6 W×2 A` ile (2,−1)'e git. Mor kapı, klon 1 Pm'ye bastığı için açıktır. `A` ile kapıdan geç, `A` ile Pr'ye bas. CLONE.
3. **Tur 3:**
   - `W W` ile hemen A'ya bas ve B'ye çık. **B'de bekle.** Klon 1, Pc'den A'ya adım atmaya çalışır ve engellenir. Pc'de kalır ve turkuaz kapıyı kalıcı açık tutar.
   - Klon 1'in engel halkası pede dönünce `D D` ile K'yi geç ve Pm'ye bas.
   - Klon 2 mor kapıdan geçip Pr'ye basana kadar **Pm'de bekle**.
   - `D` (0,1), `D` turkuaz kapı, `D` (2,1), `D` kehribar kapı, `W` çıkış.

### Test dizisi (`LevelTwentyTests`)

```csharp
// Tur 1
yield return Move(Key.D);
yield return Move(Key.W, 2);
AssertCell(player, -2, -1);                       // Pc
yield return Move(Key.A);                         // A → B
AssertCell(player, -3, 1);
yield return Move(Key.D, 2);
AssertCell(player, -1, 1);                        // Pm
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.D, 6);
yield return Move(Key.W, 2);
yield return Move(Key.A);
AssertCell(player, 2, -1);
Assert.That(magentaDoorCollider.enabled, Is.False);
yield return Move(Key.A, 2);
AssertCell(player, 0, -1);                        // Pr
yield return StartCloneTurn();
// Tur 3
yield return Move(Key.W, 2);                      // ~0,30'da A → B
AssertCell(player, -3, 1);
yield return new WaitForSeconds(0.7f);            // klon 1 ~0,8'de engellenir
AssertCell(clone1, -2, -1);
Assert.That(cyanDoorCollider.enabled, Is.False);
yield return Move(Key.D, 2);                      // K, Pm (~1,55)
AssertCell(player, -1, 1);
yield return new WaitForSeconds(1.2f);            // klon 2 mor kapıya ~2,3–2,45'te girer
AssertCell(clone2, 0, -1);
yield return Move(Key.D, 4);
yield return Move(Key.W);
// Level_20 → Level_21
```

### Zamanlama (Δ ≈ 0,255–0,27 sn; saat tur başından)

- **Klon 1 (kayıt):** Pc'ye 2Δ, A'ya 3Δ ≈ 0,77–0,81, K'ye 4Δ, Pm'ye 5Δ ≈ 1,28–1,35. K, 5Δ + 0,05'te çöker.
- **Tur 2:**
  - Oyuncu (2,−1)'e ~8Δ + 0,03 ≈ 2,07'de varır. Mor kapı 5Δ'dan beri açıktır.
  - Mor kapıya giriş t_m = 9Δ + 0,03 ≈ 2,33–2,46. Pr'ye 10Δ.
- **Tur 3:**
  - Oyuncu B'ye ~0,03 + Δ ≈ 0,29–0,30'da varır. Klon 1'in A adımı 3Δ ≈ 0,77–0,81'dedir. **Pay ≈ 0,47–0,51 sn.**
  - Oyuncu B'den ~1,27'de ayrılır. Engellenen adımdan sonraki pay ≈ 0,46–0,50 sn.
  - Pm'ye ~1,53'te basar, mor kapı ~1,6'da açılır. Klon 2'nin girişi t_m ≈ 2,33'te, **pay ≈ 0,7 sn.**
  - Oyuncu Pm'den ~3,05'te ayrılır. Klon 2'nin girişinden sonraki pay ≥ 0,59 sn. Klon 2 o sırada Pr'dedir (10Δ ≤ 2,7).
  - Turkuaz kapıya ~3,6'da varır (klon 1 Pc'de). Kehribar kapıya ~4,1'de varır (klon 2 Pr'de). Plakalar kalıcı tutulduğu için üst sınır yoktur.
- **Engellenen klon yeniden eşleşmez:** Klon 1'in sonraki kayıtlı hedefleri K (−2,1) ve Pm (−1,1)'dir. Pc (−2,−1)'den tek adımla ikisine de ulaşılamaz, bu yüzden klon Pc'de kalır **[kod: IsOneStepAway]**.

## Neden çözülebilir, yanlış denemeler neden başarısız

**Sayım kanıtı.** Sonunda iki plaka kalıcı tutulmalıdır: Pc (turkuaz kapı) ve Pr (kehribar kapı). Pr'ye giden klon mor kapıdan geçer. O anda Pm'yi başka biri tutmalıdır:

- 2. turda bunu ancak klon 1 yapabilir.
- Pm'deki klon K yüzünden geri dönemez.
- Klon 1'in 3. turda Pc'de olmasının tek yolu, yolunun Pc→A adımında durdurulmasıdır.
- 3. turda Pm'yi oyuncu tutar.

1. **Doğrudan pede gitmek (tur 1 `W W D D`, asıl yanlış deneme):**
   - Klon 1 Pc'ye hiç basmaz.
   - 3. turda oyuncu B'yi tutsa bile klon (−3,−2)'de durur, orada plaka yoktur. Klonun A adımı Δ ≈ 0,26'dadır, oyuncu ondan önce B'ye zaten varamaz.
   - Turkuaz kapı kapalı kalır, oyuncu (0,1)'de çarpar.
   - Ders: klonun yolunu plakanın üstünden geçir.
2. **3. turda B'de beklememek (doğruca adaya koşmak):**
   - Oyuncu B'den ~0,56'da ayrılır. Klon 1, 3Δ'da A'ya basar, B boş olduğu için ışınlanır ve Pc'den ayrılır.
   - Turkuaz kapı kapanır. K, oyuncunun arkasında ~0,87'de çökmüştür, klon 1 B'de takılır.
   - Oyuncu turkuaz kapıya çarpar.
   - Ekranda klon B'de, engel halkası çöken boşluğa dönük, turkuaz kapı kapalıdır.
   - Oyuncu K'yi daha geç geçerse klon 1 de geçer. Sonuç yine kapalı kapıdır.
3. **Pm'den erken ayrılmak:** Mor kapı, klon 2 girmeden kapanır. Klon 2 (2,−1)'de engellenir, Pr boş kalır ve kehribar kapı kapalıdır. Oyuncu (2,1)'de çarpar.
4. **B'de fazla beklemek:** Oyuncu ≥ ~2,0'dan sonra ayrılırsa Pm'ye klon 2'nin girişinden sonra varır. Sonuç 3. deneme ile aynıdır.
5. **Kaydı turkuaz plakada bitirmek (tur 1 `D W W`):**
   - 2. turda mor kapıyı kimse açmaz, oyuncu (2,−1)'de çarpar.
   - Oyuncu bunun yerine Pm'ye kendisi giderse klon 2 Pm'yi tutar. 3. turda klon 2'nin A→B→K yolu K'yi çökertir (ya da oyuncu Pr'yi tutup ayrılınca kehribar kapı kapanır).
6. **Kısayol kontrolü:**
   - **Klon 1'i geri getirmek** (tur 1: Pm → K → B → Pc): K, ayrılıştan ≥ 0,05 sn sonraki ilk karede çöker. Geri adım en erken 0,125 sn sonra kabul edilir (hareket sürerken girdi düşer **[kod]**). 16 fps'in üstünde çökme her zaman önce gelir, bu alternatif kare hızından bağımsız olarak kapalıdır.
   - **2. turda klon 1'i durdurmak:** Mor kapı açılmaz.
   - **Hiç kıpırdamamak / klonu izlemek:** Kapılar kapalı kalır.
   - **Klon 2 de B'den geçer mi:** Hayır. Klon 2'nin yolu ana karadadır, pede değmez.
7. **Soft-lock:** Adada K çöktükten sonra oyuncu doğu kısımda kalır. Bu bilerek böyledir, çünkü çıkış oradadır. Yanlış turda Sıfırla düğmesi ya da sayaç kullanılır.

## Kabul ölçütleri

- Menüde `LevelButton_20`, indeks **21**'i açar. 19 → 20 → 21 akışı çalışır.
- Klavye ve dokunmatik ile tam çözüm Level_21'e geçer.
- 3. turda klon 1 Pc'de (−2,−1) kalır ve `IsBlocked` olur. A'nın irisi oyuncu B'deyken kapalıdır.
- `minimumWidth` 9,9. Portrede (9:19,5) ve yatayda (16:9) iki ped, üç plaka, üç kapı, K ve çıkış görünür.
- Renksiz okuma:
  - Daire pedler çift olarak eşleşir.
  - K'nin çatlak görünümü L13 ile aynıdır.
  - Plaka ile kapının eşleşmesi basma anındaki açılmadan okunur (mevcut kural).

### Test listesi (`LevelTwentyTests`)

1. `MenuSelectionLoadsLevelTwenty`.
2. `KeyboardHoldThePadAtTheRightTime` ve `TouchHoldThePadAtTheRightTime`: yukarıdaki dizi.
3. `DirectRouteNeverStepsOnThePlate`: Tur 1 `W W D D`, tur 2 ve tur 3 çözümdeki hareketler. Beklenen: klon 1 (−3,−2)'de ya da adada, turkuaz kapı kapalı, oyuncu (0,1)'de.
4. `RushingAcrossLetsTheCloneTeleport`: Tur 1–2 doğru. Tur 3 `W W D D` hemen (beklemeden). Beklenen: 1,5 sn'de klon 1 B'de, turkuaz kapı kapalı.
5. `LeavingTheMagentaPlateEarlyStrandsCloneTwo`: Tur 3'te Pm'ye bastıktan hemen sonra `D×2`. Beklenen: klon 2 (2,−1)'de `IsBlocked`, kehribar kapı kapalı.
6. `CollapsedBridgeStopsTheReturn`: Tur 1 `D W W A D D`, 0,2 sn bekle, `A`. Beklenen: oyuncu Pm'de (−1,1) kalır, K `Collapsed`.
7. `LevelNineteenTests` çözümü: sonda `Level_20`.

## Uygulama notları

- **gameplay-engineer:**
  - `Level_20.unity`, Level_19'dan türetilir. L13'ün `CollapsingTile` prefab'ı eklenir ve `collapseDelay` 0,05 yapılır. Plakalar ve kapılar L3 renkleriyle kurulur: `Plate_1/Door_1` cyan, `_2` magenta, `_3` amber (`InferFromId` **[kod]**).
  - Build indeksi **21**. Diorama, motes ve HUD yalnız yeni sahneye eklenir.
- **visual-artist:** Yeni sanat yoktur. 0,05 sn'lik K'nin düşüşü L13 animasyonuyla oynar. V1 görüntüsünde düşmenin okunduğu kontrol edilir.

## Riskler ve açık sorular

1. **Klon sayısı sapması (2/3).** Yukarıda gerekçelendirildi. Alternatif olarak L20 ile L21'in sırası değiştirilebilir: önce Kargo (ped boş olmalı), sonra Kapıyı Tut. Böylece zorluk eğrisi daha düzgün olur. Karar kullanıcıya bırakıldı. Not dosyaları bölüm numarasıyla bağlı değildir, takas kolaydır.
2. **Çöken karo 0,05 sn:** L13–15'teki gecikmeden çok kısadır. Oyuncu bunu "tek geçişlik köprü" olarak okumalıdır. Halka geri sayımı görünmez. QA görüntüsünde çatlak ve düşüş fark edilmeli.
3. **Tur 3 başlangıç payı ≈ 0,5 sn:** Oyuncu klon 1'den iki adım öndedir. İnsan hızında Δ arttıkça pay büyür (2Δ). Cihazda dokunmatikle ölçülmedi (T7).
4. Önerilen ipucu: **"A clone can't teleport onto a pad you're standing on."**
