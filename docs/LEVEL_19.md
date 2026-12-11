# Bölüm 19 — Öte Yaka (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T13). Mekanik: [MECHANIC_TELEPORTER](MECHANIC_TELEPORTER.md). **[kod]** = depoda doğrulandı (`6920816`), **[niyet]** = uygulanınca doğrulanacak.

## Amaç

Bölüm, ışınlayıcıyı tek başına tanıtır. Öğrettiği tek fikir şudur: **daire pede basan, karşı yakadaki daire pede çıkar.**

- Turkuaz plaka, yürüyerek ulaşılamayan adadadır. Kapı ve çıkış ise ana karadadır. Oyuncu 1. turda adaya geçer ve plakaya basar. Kapı açılır, ama oyuncu geri dönmek için plakadan inince kapanır. Bu, L1'in "klon tutar, sen geç" fikrinin ışınlayıcılı hâlidir.
- Pedi önce oyuncu kullanır (tur 1), sonra klon (tur 2). Yani aynı ped turlar boyunca sırayla kullanılır. Klonun pedi ise oyuncu ile klonun aynı anda kullanmaması gerektiğini ilk kez gösterir. Bu bir yanlış deneme olarak görülür ve L20'yi hazırlar.
- Ön koşul: 1 (plaka, kapı, klon), 13 (sabit boşluk görünümü). Kutu, rampa ve çöken karo yoktur.

## Düzen (6×7, yalnız zemin, y = 0,5)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z). Tahta x −3…2, z −3…3, merkez (−0,5, 0).

```
 z\x  -3   -2   -1    0    1    2
  3    P    .    .    .    ~    ~
  2    .    ~    ~    .    ~    ~
  1    .    .    .   (B)   ~    ~
  0    ~    ~    ~    ~    ~    ~
 -1    .   (A)   .    .    ~    E
 -2    .    .    .    .   [c]   .
 -3    .    .    .    S    ~    ~
```

- `S` başlangıç (0,−3).
- `(A)` daire ped `PadCircle_A` (−2,−1), ana karada. `(B)` daire ped `PadCircle_B` (0,1), adada. `shape = Circle`, birbirinin `partner`'ı.
- `P` turkuaz plaka `CyanPlate` (−3,3), adanın uzak köşesindedir.
- `[c]` turkuaz kapı `CyanDoor` (1,−2). `E` çıkış (2,−1), yeşil.
  - E'nin komşuları (1,−1) boşluk, (2,0) boşluk ve (2,−2)'dir. (2,−2)'nin komşuları kapı ve boşluk (2,−3)'tür. Çıkışa yalnız kapıdan girilir.
- `~` sabit boşluk (L13 görünümü). Tahta kenarında görünmez duvar vardır.
- **Ada:** Yalnız B üzerinden ulaşılır. B'den P'ye iki yol vardır, ikisi de 5 adımdır (`W×2 A×3` ya da `A×3 W×2`).
- **Mesafeler (adım):**
  - S→A girişi: 4 (`W×2 A×2`)
  - S→kapı önü (0,−2): 1
  - kapı önü → çıkış: 3 (`D D W`)

## Ayarlar

- `LevelConfig_19`: `levelName: Level_19`, `levelIndex: 19`, `maxTurns: 2` (1 klon), `nextSceneName: Level_20`, `nextSceneIndex: 21`.
- `LevelConfig_18`: `nextSceneName: Level_19`, `nextSceneIndex: 20`. Bugün `MainMenu`/0 olarak plandadır **[kod: LEVEL_18 notu]**.
- `TurnTimer.turnDuration: 60`. Çözüm ~4 sn sürer. Par rehberi ~5 sn.
- `OrthographicBoardFraming.minimumWidth` **9,9**: 6×7'nin köşegen izdüşümü (6+7)/√2 ≈ 9,2, üstüne 0,7 pay (L18'in 10,6 / 7×7 oranı).
- **Neden 1 klon:** İki rol vardır, plakayı tutan ve geçen. Zamanlama baskısı yoktur, çünkü plaka klon üstünde kaldıkça kapı açıktır.

## Çözüm

1. **Tur 1:** `W×2 A×2` ile A'ya bas ve B'ye çık. `W×2 A×3` ile P'ye git. CLONE.
2. **Tur 2:** `W` ile kapının önüne (0,−2) geç ve bekle. Klon ~2,1 sn'de P'ye basar ve kapı açılır. `D D W` ile çıkışa git.

### Test dizisi (`LevelNineteenTests`, L16 biçimi)

```csharp
// Tur 1
yield return Move(Key.W, 2);
yield return Move(Key.A, 2);              // 4. adım A'ya → B'ye ışınlanır
AssertCell(player, 0, 1);
yield return Move(Key.W, 2);
yield return Move(Key.A, 3);
AssertCell(player, -3, 3);
Assert.That(cyanDoorCollider.enabled, Is.False, "The island plate opens the door.");
yield return StartCloneTurn();
AssertCell(player, 0, -3);
// Tur 2
yield return Move(Key.W);
AssertCell(player, 0, -2);
yield return WaitUntilOpen(cyanDoor, 5f);   // klon P'ye ~2,05–2,2 sn'de basar
yield return Move(Key.D);
AssertCell(player, 1, -2);
yield return Move(Key.D);
yield return Move(Key.W);
// Level_19 → Level_20 (≤ 4 sn içinde aktif sahne "Level_20")
```

### Zamanlama (Δ ≈ 0,255–0,27 sn **[kod: Move = 2 kare + 0,24 sn]**; saat tur başından)

- Tur 1 kaydı ilk kabul edilen adımda t = 0 ile başlar **[kod]**. Klonun A'ya adımı 3Δ ≈ 0,77–0,81'dedir. B'de [3Δ; 4Δ) aralığında durur, P'ye 8Δ ≈ 2,04–2,16'da basar.
- Oyuncu kapının önüne ~0,03'te varır ve beklenir. Plaka kalıcı tutulduğu için kapı kapanmaz, üst sınır yoktur. Pay sınırsızdır.
- Klonun ana karadaki yolu (0,−2) ve (0,−1)'den geçer. Aktörler birbirini engellemez **[kod: L18 notu]**.

## Neden çözülebilir, yanlış denemeler neden başarısız

1. **Tek başına plaka (asıl yanlış deneme):** Oyuncu adada P'ye basar ve kapının açıldığını görür. Geri dönmek için plakadan iner, kapı hemen kapanır (`SlidingDoor.Close` collider'ı açar **[kod]**). Dönüş yolu B'ye 5 adım, ışınlanma, sonra (0,−2)'ye 3 adımdır. Oyuncu kapıya çarpar. Ders: plakayı biri tutmalı. Bu tur doğru bir kayıttır: CLONE'a basınca çözüm turuna geçilir.
2. **Klonun peşinden adaya gitmek:** Tur 2'de oyuncu aynı yolu izler.
   - Oyuncu klondan sonra A'ya basarsa ya çarpar (klon o an B'dedir, ped kapalıdır) ya da adaya geçer. Adada yapacak iş yoktur.
   - Oyuncu klondan önce B'ye varır ve orada beklerse klonun A adımı engellenir. Klon (−1,−1)'de kalır, engel halkası pede döner. Plakaya kimse basmaz, kapı kapalı kalır.
   - Ekranda A'nın irisi kapalıdır (eş dolu). Ders: pedi aynı anda iki kişi kullanamaz. L20 bunun üstüne kurulur.
3. **Kısayol kontrolü:**
   - **Ada başka yoldan:** Boşluk satırı z = 0 tamdır. Adaya yalnız pedle geçilir.
   - **Çıkış başka yoldan:** Yalnız kapıdan.
   - **Hiç kıpırdamamak / klonu izlemek:** Kapı açılmaz ya da 2. deneme olur.
   - **Erken davranmak:** Kapalı kapıya atılan adım reddedilir, kayda girmez **[kod]**.
   - **Klon dönüşte bloklanır mı:** Klonun kaydı A'ya bir kez basar. Kayıt sonrası adımlar adadadır ve yeniden eşleşmeye yol açacak bir ana kara hücresi yoktur.
4. **Soft-lock yok:** Adadan B'ye basarak dönülür, A boş olduğu sürece. Sıfırla düğmesi ve sayaç her zaman vardır.

## Kabul ölçütleri

- Menüde `LevelButton_19`, build indeksi **20**'yi açar (sayfa 2). 18 → 19 → 20 akışı çalışır.
- Klavye ve dokunmatik (kaydırma ve ekrandaki CLONE) ile tam çözüm Level_20'ye geçer.
- Tek başına denemede oyuncu (0,−2)'de çarpar ve kapı collider'ı açıktır.
- Kamera 45°/−45°/0 **[kod: kural]**, `minimumWidth` 9,9. 9:19,5 portrede ve 16:9 yatayda iki ped, plaka, kapı ve çıkış güvenli alanda görünür.
- Gri tonlamada iki pedin daire çerçevesi aynı, irisleri aynı anda döner ya da kapanır. Plakanın gömülmesiyle kapının açılması renksiz eşleşir.

### Test listesi (`LevelNineteenTests`)

1. `MenuSelectionLoadsLevelNineteen`: `SelectFromMenu(19)`, oyuncu (0,−3).
2. `KeyboardCloneHoldsTheIslandPlate` ve `TouchCloneHoldsTheIslandPlate`: yukarıdaki dizi, sonunda `Level_20`.
3. `LeavingThePlateClosesTheDoor`: Tur 1 P'ye kadar. Sonra `D×3 S×2` (B'ye basar, A'ya çıkar), `D×2 S D`. Beklenen: oyuncu (0,−2)'de, collider açık.
4. `WaitingOnTheArrivalPadStopsTheClone`: Tur 1 `W×2 A`, 1,5 sn bekle, `A W×2 A×3`, CLONE. Tur 2 `W×2 A×2`, B'de 5 sn bekle. Beklenen: klon (−1,−1)'de ve `IsBlocked`, kapı kapalı. Pay: oyuncu B'ye ~0,8'de varır, klonun adımı ~2,3'tedir (1,5 sn).
5. `LevelEighteenTests.Solve`: sonda beklenen sahne `Level_19` olur.
6. `TeleporterTests` bu sahnede koşar (mekanik notu, 1–5 ve 10–11).

## Uygulama notları

- **gameplay-engineer:**
  - `Assets/Scenes/Level_19.unity`, L16 sahnesinden türetilir. Anahtar kaldırılır, plaka ve kapı L1 prefab'larıyla eklenir.
  - Build sırası: `Level_19` indeks **20**. Zincir: L18 → L19 → L20 → L21 → MainMenu.
  - Diorama tabanı, motes ve HUD yalnız yeni sahneye eklenir.
- **visual-artist:** `TeleporterPadBuilder` ile daire ped prefab'ı kurulur. V1: bu sahnede bir yatay ve bir portre görüntü alınır.

## Riskler ve açık sorular

1. **Kolaylık:** Bölüm L1 kadar kolaydır. Tanıtım bölümü için bilerek böyle tutuldu. Zorluk L20'de artar.
2. **Peşinden gitme denemesi:** 2. denemenin sonucu zamana bağlıdır: oyuncu ya zararsızca çarpar ya da klonu durdurur. İkisi de görünür ve açıklanabilir, ama aynı hareket iki farklı sonuç verebilir. Kabul edildi, çünkü bu çözüm yolu değildir.
3. Önerilen ipucu: **"Pads come in pairs. Step on one to cross."**
