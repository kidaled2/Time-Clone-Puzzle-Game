# Bölüm 29 — Üçlü (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T16). Mekanikler: [MECHANIC_TIMED_SWITCH](MECHANIC_TIMED_SWITCH.md) + [MECHANIC_TELEPORTER](MECHANIC_TELEPORTER.md) + [MECHANIC_LASER_GATE](MECHANIC_LASER_GATE.md). **[kod]** = depoda doğrulandı (11 Aralık 2026, `66453f3` + çalışma ağacı), **[niyet]** = uygulanınca doğrulanacak. Işın kapısı henüz kodda yoktur **[niyet]**.

## Amaç

- İlk 3 klon / 4 turluk bölüm. Her klon tek bir mekaniği üstlenir ve işi, bir sonrakinin yolunu açar:
  1. **Klon 1** zamanlı anahtara geç basar.
  2. **Klon 2** pencerede turkuaz kapıdan geçer, pedle adaya ışınlanır ve amber ışını keser.
  3. **Klon 3** ışın kapısından geçer ve mor plakayı tutar.
  4. **Oyuncu** mor kapıdan çıkar.
- **Yeni etkileşim tek: üç halkalı zincir, kayıt sırasını tek bir diziye zorlar.** Adadaki ışını tutan klon, ana karadaki kapıyı açar; o klona da adaya bir pencere ve bir ped götürür. Her parça daha önce öğretildi, yeni olan halkaların birbirine bağlanmasıdır.
- Ön koşul: 17 (basışı geciktirmek, ilk adımdan önce beklemek işe yaramaz), 19 (ped), 22–23 (aktör ışını keser), 18 (iki klon zinciri).

## Düzen (7×7, yalnız zemin)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z), x −3…3, z −4…2.

```
 z\x  -3   -2   -1    0    1    2    3
  2   Ya    =    =   Yr    ~    ~    ~      = amber ışın hücreleri (-2,2), (-1,2)
  1    ~   (B)   ~    ~   Pm    ~    ~
  0    ~    ~    ~    ~    .    ~    E
 -1    #    #    #    #   [a]   #   [m]
 -2   (A)  [c]   .    .    .    .    .
 -3    #    #    #    #    #    #    .
 -4    T    S    .    .    .    .    .
```

- `S` başlangıç (−2,−4). `T` turkuaz zamanlı anahtar `CyanSwitch` (−3,−4), `Switch_1`, **N = 1,0 sn**. T, S'nin hemen batısındaki çıkmaz hücredir.
- **Yılan yol:** z = −4 sırası doğuya, (3,−3), (3,−2), sonra z = −2 sırası batıya. `[c]` `CyanDoor` (−2,−2), arkasında `(A)` daire ped (−3,−2).
- **Ada:** `(B)` daire ped (−2,1). Kuzeyinde amber ışın `Gate_3`: yayıcı `Ya` (−3,2), alıcı `Yr` (0,2), ışın hücreleri (−2,2) ve (−1,2). Ada yalnız B ve ışın hücreleridir.
- `[a]` `AmberDoor` (1,−1), ışına bağlı; (1,−2)'den kuzeye geçilir. Arkası (1,0) → `Pm` mor plaka `Plate_2` (1,1), çıkmaz cep.
- `[m]` `MagentaDoor` (3,−1), Pm'ye bağlı; (3,−2)'den geçilir. `E` (3,0), yeşil.
- Komşuluk kuralı (M3 kural 8): amber kapı hiçbir ışın hücresine komşu değildir. A ile B komşu değildir. Ped hücrelerinde başka mekanik yoktur.
- **Mesafeler:** S→T 1 adım. S→cyan kapı 12 adım (`D×5 W×2 A×4 A`). T→cyan kapı 13. S→amber kapı 10 (`D×5 W×2 A×2 W`). S→mor kapı 8.

## Ayarlar

- `LevelConfig_29`: `levelName: Level_29`, `levelIndex: 29`, **`maxTurns: 4`** (3 klon), `nextSceneName: Level_30`, `nextSceneIndex: 31`.
  - **Kod değişikliği gerekir:** `LevelConfig.maxTurns` bugün `[Range(1, 3)]`'tür **[kod: LevelConfig.cs:11]**; `[Range(1, 4)]` olmalıdır. `CanEndTurn` sınırı zaten `maxTurns`'ü okur **[kod: LevelResetManager.cs:174]**.
  - HUD: sahnedeki `CloneCounterUI.maxDisplayIcons` 2'dir (Level_18 **[kod]**). Yeni sahnelerde **3** olmalıdır.
  - Üçüncü klon, ikinci klonun malzemesini kullanır (`index == 0 ? 1 : 2` **[kod: LevelResetManager.cs:513–514]**). Ayırt edilmesi gerekiyorsa yeni malzeme renk onayı ister (Riskler).
- `TurnTimer.turnDuration: 90`. Çözüm ~5 sn. Par rehberi ~6 sn.
- `minimumWidth` **10,9**: 7×7 için 10,6, direkler için +0,3.

## Çözüm

1. **Tur 1 (klon 1 = anahtar):** `D` ile bir adım çık (kayıt başlar), `A` ile S'ye dön, **~2,5 sn bekle**, `A` ile T'ye bas. CLONE.
2. **Tur 2 (klon 2 = ışın):** `D×5 W×2 A×4` ile kapının önüne (−1,−2). Kapı ~3,0'te açılınca `A` ile kapı, `A` ile A pedi → B. `W` ile ışın hücresine (−2,2). CLONE.
3. **Tur 3 (klon 3 = plaka):** `D×5 W×2 A×2` ile (1,−2). Amber kapı ~3,7'de açılınca `W×3` ile kapı, (1,0), Pm. CLONE.
4. **Tur 4:** `D×5 W×2` ile (3,−2). Mor kapı ~4,4'te açılınca `W×2` ile çıkış.

### Test dizisi (`LevelTwentyNineTests`)

```csharp
// Tur 1
yield return Move(Key.D);                 // (-1,-4) kayıt t=0
yield return Move(Key.A);                 // S ~0,27; dönüş ~0,54
yield return new WaitForSeconds(2.46f);
yield return Move(Key.A);                 // T ~3,00 = basış p
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.D, 5);
yield return Move(Key.W, 2);
yield return Move(Key.A, 4);              // (-1,-2) ~2,73
yield return WaitUntilOpen(cyanDoor, 3f); // ~3,00
yield return Move(Key.A);                 // kapı (-2,-2) ~3,15
yield return Move(Key.A);                 // A → B (-2,1) ~3,42
yield return Move(Key.W);                 // ışın (-2,2) ~3,69
Assert.That(amberDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 3
yield return Move(Key.D, 5);
yield return Move(Key.W, 2);
yield return Move(Key.A, 2);              // (1,-2) ~2,19
yield return WaitUntilOpen(amberDoor, 3f);// klon 2 ~3,69
yield return Move(Key.W, 3);              // kapı ~3,84, (1,0), Pm ~4,38
Assert.That(magentaDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 4
yield return Move(Key.D, 5);
yield return Move(Key.W, 2);              // (3,-2) ~1,65
yield return WaitUntilOpen(magentaDoor, 4f); // klon 3 ~4,38 (tetik ~4,51)
yield return Move(Key.W, 2);              // mor (3,-1), E
// Level_29 → Level_30
```

### Zamanlama (Δ ≈ 0,255–0,27; tur 2–4 saati tur başından)

- **Pencere:** p = 3,00 → [3,00; 4,00]. Klon 2 kapıya 3,15'te girer: **kapanışa pay 0,85**, açılışa 0,15 (M1 test deseni; tekrar da aynı 0,15'i korur). Alt sınır: p ≥ 3,00 − 1,0 + 0,4 = 2,40.
- **Ped:** yalnız klon 2 kullanır, çakışma yoktur.
- **Işın:** klon 2 3,69'dan itibaren keser, kalıcı. Klon 3 amber kapıya 3,84'te girer.
- **Mor kapı:** Pm 4,38'den (tetik ~4,51) kalıcı. Oyuncu (3,−2)'de ~2,7 sn bekler.

## Neden çözülebilir, yanlış denemeler neden başarısız

**Zorunlu sıra:** Pm amber kapının, amber kapı adadaki ışının, ada pedin, ped turkuaz kapının, turkuaz kapı anahtarın arkasındadır. Tek başına yapılabilen tek iş anahtara basmaktır. Bu yüzden sıra ancak anahtar → ışın → plaka → çıkış olabilir. Kutu yoktur; ışını yalnız bir aktör tutar.

1. **Hemen basmak / ilk adımdan önce beklemek (asıl yanlış deneme):** Tur 1 yalnız `A` (T, kayıt t = 0) ya da beklemeden `D A A`. Pencere [0; 1,0] ya da [0,54; 1,54]. Kapıya 12 adım: en hızlı girdiyle 1,5 sn, testte 3,0 sn. **Pay ≥ 0,5 sn** (L17 dersi, kayıt ilk adımda başlar **[kod]**). Görülen: halka oyuncu yılan yolun ortasındayken boşalır.
2. **Yanlış sıra:** Tur 1'de doğrudan ışına ya da plakaya gitmek. Turkuaz kapı (yalnız klon basabilir) ya da amber kapı kapalıdır, oyuncu çarpar. Görülen: sönük anahtar halkası, sağlam ışın. Kayıt boşa gider; 3 klonun hepsi gerektiği için Sıfırla.
3. **Klon 2'nin ışından geçip dönmesi:** Tur 2'de ışın hücresinden B'ye geri basmak (A'ya döner). Işın yalnız geçerken kesilir, amber kapı klon 3 varmadan kapanır **[niyet: M3 kural 7]**. Görülen: kısa kıvılcım, sonra tam ışın.
4. **Kısayol kontrolü:**
   - **Tek başına pencere:** T'den kapıya 13 adım = 1,625 sn > 1,0. **Pay 0,625.** Bu yüzden 2 klonla (basış + kapıdan kendin geçmek) olmaz.
   - **Daha az klon:** Pm, oyuncunun yolundaki mor kapıyı açar; ışını tutan klon adada kalır; anahtar tek basıştır. Üç iş, üç klon.
   - **Klonu izlemek:** Klon 2'yi izleyen oyuncu adada kalır (B'ye basınca A'ya döner, ama çıkış yolu ana karadadır ve zincir eksiktir).
   - **Erken / geç:** Geç basış serbesttir, klon 2 kapının önünde bekler. Sayaç 90 sn'dir.
   - **Işın kapısı komşuluğu:** amber kapı ada ışınından uzaktır; ışından tek adımda kapıya geçilemez.
5. **Soft-lock yok:** Adadan B'ye basmak A'ya döndürür; turkuaz kapı kapalıysa oyuncu A–B arasında kalır, yalnız o tur için. CLONE ya da Sıfırla.

## Kabul ölçütleri

- Menüde `LevelButton_29` → indeks **30**. L28 → L29 → L30 akışı çalışır. HUD 3 klon simgesi gösterir.
- Klavye ve dokunmatik çözüm Level_30'a geçer.
- 1. denemede klon 2 (tur 2 oyuncusu) (−1,−2)'de kalır; turkuaz collider açıktır.
- 3. denemede amber kapı ışın tamamlandıktan ≤ 2 kare sonra kapanır.
- Portre 1080×2340 ve yatay 1280×720'de anahtar, yılan yol, iki ped, ışın direkleri, üç kapı ve çıkış görünür. Kadraj ~10,9.
- Gri tonlamada: anahtar dilim halkası, pedlerin daire şekli, ışının uzunluk/kıvılcımı ve ışın kapısının üst kenar çubuğu renksiz okunur.

### Test listesi (`LevelTwentyNineTests`)

1. `MenuSelectionLoadsLevelTwentyNine`: oyuncu (−2,−4); `maxTurns == 4`.
2. `KeyboardTriple`, `TouchTriple`: yukarıdaki dizi, sonunda `Level_30`.
3. `PressingAtOnceMissesTheWindow`: 1. deneme.
4. `BeamFirstCannotPassTheTimedDoor`: 2. deneme (tek tur).
5. `PassingThroughTheBeamOnlyFlashesTheDoor`: 3. deneme.
6. `FourthTurnIsAvailable`: üç CLONE sonrası `CanEndTurn == false`, HUD simgeleri 3/3 kullanılmış.
7. `LevelTwentyEightTests` çözümü: sonda `Level_29`.

## Uygulama notları

- Sahne Level_25'ten (ped + ışın) türetilir; anahtar Level_17'den. Boşluk birleşik bloklarla.
- `LevelConfig.maxTurns` aralığı ve `maxDisplayIcons: 3` bu bloğun paylaşılan değişikliğidir (V3).
- Kapı yönleri: turkuaz x boyunca, amber ve mor z boyunca geçilir.

## Riskler ve açık sorular

1. **Üçüncü klonun görünüşü:** ikinci klonla aynı malzemeyi kullanır **[kod]**. Okunurluk için ayrı bir ton gerekebilir; yeni renk kullanıcı onayı ister. Öneri: aynı renk, farklı rim parlaklığı.
2. **4 tur sınırı** LevelConfig aralığını genişletir; mevcut bölümleri etkilemez (hepsi ≤ 3).
3. Önerilen ipucu: **"Each echo opens the way for the next. Record them in order."**

## Uygulama sonucu (T16)

- Düzen notta yazıldığı gibi kuruldu. Turkuaz kapı x boyunca (dönüş 90), amber ve mor z boyunca geçilir.
- Kod: `LevelConfig.maxTurns` `[Range(1, 4)]`. Klon 3 yeni renk almaz: klon 1'in turkuaz gövdesi + klon 2'nin mor göz/anten parıltısı, zemin halkası turkuaz kare (klon 1 turkuaz daire, klon 2 mor kare). `CloneStatusRing` artık 3 yuva malzemesi tutar (önceden klon 2 ve 3 aynı halka malzemesini paylaşırdı).
- HUD: `maxDisplayIcons 3`. Üçüncü simge "CLONES" yazısına biniyordu; L29/L30'da sayaç paneli 270→286 genişletildi, simge aralığı 10→3.
- Test, kapılar açıldıktan 0,15 sn sonra adım atar (tekrarda kare kayması). Ölçülen: turkuaz kapıda kalan pencere 0,85 sn, hemen basmak 1,83 sn geç kalır, oyuncu mor kapıda 2,58 sn bekler.
