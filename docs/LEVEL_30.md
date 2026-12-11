# Bölüm 30 — Final: Yankı (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T16). Mekanikler: [MECHANIC_TIMED_SWITCH](MECHANIC_TIMED_SWITCH.md) + [MECHANIC_TELEPORTER](MECHANIC_TELEPORTER.md) + [MECHANIC_LASER_GATE](MECHANIC_LASER_GATE.md) + kutu + çöken karo + rezonans kilidi (L11). **[kod]** = depoda doğrulandı (11 Aralık 2026, `66453f3` + çalışma ağacı), **[niyet]** = uygulanınca doğrulanacak.

## Amaç

- Son kapı bir **rezonans kilididir**: üç halka plaka **aynı anda** tutulunca kapı açılır ve açık kalır (L11 **[kod: ResonanceLock, CompletedChords kalıcı]**).
- Her halka bir mekaniğin arkasındadır: R1 ışın kapısının, R2 ışınlayıcının, R3 zamanlı kapının arkasında.
- Anahtara basan klon tek kullanımlık bir köprüden geçer ve cepte kalır. Kutu ışını tutmazsa bir klon daha gerekir. Bu yüzden halkaları iki klon ve **oyuncunun kendisi** tutar.
- **Yeni etkileşim tek: kilit tutar, zamanlı kapı tutmaz.** Oyuncu üçüncü halkaya yalnız bir an basar, akor tamamlanır, kilit açık kalır. Ama turkuaz pencere kapanmadan halkadan geri çıkmalıdır. Aksi hâlde kapı açık ama oyuncu içeride kilitlidir.
- Ön koşul: 11 (rezonans), 20 (tek kullanımlık köprü), 22 (kutu ışın tutar), 19 (ped), 16–17 (pencere).

## Düzen (7×8, yalnız zemin)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z), x −3…3, z −4…3.

```
 z\x  -3   -2   -1    0    1    2    3
  3   R1    #    ~    E    ~    ~   R2
  2   [a]   #    ~   [G]   ~    ~   (B)
  1    .    #    #    .    #    #    ~
  0    .    .    .    .    .   [c]  R3
 -1    #    .    #    .    #    #    #
 -2   Le    =   Lr    .   (A)   #    #
 -3    #    K    #    .    .    X    T
 -4    #    .    .    S    #    #    #
```

- `S` başlangıç (0,−4). Merkez: x = 0 sütunu (z −4…1) ve z = 0 sırası.
- **Işın kolu:** amber ışın `Gate_3`, yayıcı `Le` (−3,−2), alıcı `Lr` (−1,−2), tek ışın hücresi (−2,−2). `K` ahşap kutu (−2,−3); yalnız (−2,−4)'ten kuzeye itilir. `[a]` `AmberDoor` (−3,2), yol (−2,0) → (−3,0) → (−3,1) → kapı → `R1` halka (−3,3).
- **Ped kolu:** `(A)` daire ped (1,−2), `(B)` daire ped (3,2), `R2` halka (3,3). Ada {B, R2}.
- **Zamanlı kol:** `X` çöken karo (2,−3), **`collapseDelay 0,05`** (L20 tek kullanımlık köprüsü, alt sınır **[kod: Min(0.05f)]**). `T` turkuaz zamanlı anahtar `CyanSwitch` (3,−3), `Switch_1`, **N = 1,5 sn**. Cep {X, T}. `[c]` `CyanDoor` (2,0), arkası `R3` halka (3,0), çıkmaz.
- **Kilit:** `[G]` rezonans kapısı (0,2), `E` (0,3), yeşil. Akor: R1 + R2 + R3, etiket "rings" (L11 halka plakaları).
- Kural kontrolü: ışın hücresinde ped/plaka yok; amber kapı ışına komşu değil; pedler komşu değil; ped hücrelerinde başka mekanik yok.
- **Mesafeler:** S→kutu itişi 3 (`A A W`). İtişten R1'e 13 (`S D D W×4 A×3 W W W`). S→A 3 (`W W D`). S→X 3 (`W D D`). S→(1,0) 5 (`W×4 D`). R3→E 6 (`A×3 W×3`, ilk adım kapı hücresi).

## Ayarlar

- `LevelConfig_30`: `levelName: Level_30`, `levelIndex: 30`, **`maxTurns: 4`** (3 klon; L29 notundaki `Range(1, 4)` değişikliği), `nextSceneName: MainMenu`, `nextSceneIndex: 0` (zincirin sonu).
- `TurnTimer.turnDuration: 100`. Çözüm ~7 sn. Par rehberi ~9 sn.
- `minimumWidth` **11,6**: 7×8 için 11,3, direkler ve kapılar için +0,3.
- **Neden 3 klon:** Anahtara basan klon cepte kalır (1). Üç halkadan ikisini klonlar tutar (2). Üçüncüsünü oyuncu tutar ve bırakır. Işını kutu tutar.

## Çözüm (bir çözüm; halka dağılımı değişebilir, bkz. 6. madde)

1. **Tur 1 (klon 1 = kutu + R1):** `A A W` ile kutuyu ışına it (amber kapı açılır). `S D D` ile S'ye dön, `W×4 A×3 W W W` ile R1. CLONE.
2. **Tur 2 (klon 2 = R2):** `W W D` ile A'ya bas, B'ye çık; `W` ile R2. CLONE.
3. **Tur 3 (klon 3 = anahtar):** `W D D` ile çöken karoya çık. **Karonun üstünde ~3,8 sn bekle** (üstünde aktör varken çökmez **[kod]**). `D` ile T'ye bas; karo arkanda düşer. CLONE.
4. **Tur 4:** `W×4 D` ile (1,0). Kapı ~4,6'da açılınca `D` ile kapı, `D` ile R3: **akor tamam, kilit açılır.** Hemen `A` ile kapıya geri dön, `A A W W W` ile kilitten çıkışa.

### Test dizisi (`LevelThirtyTests`)

```csharp
// Tur 1
yield return Move(Key.A, 2);              // kayıt t=0; (-2,-4) ~0,27
yield return Move(Key.W);                 // kutu → (-2,-2) ~0,54, amber açılır
Assert.That(amberDoor.enabled, Is.False);
yield return Move(Key.S);
yield return Move(Key.D, 2);              // S ~1,35
yield return Move(Key.W, 4);              // (0,0) ~2,43
yield return Move(Key.A, 3);              // (-3,0) ~3,24
yield return Move(Key.W, 3);              // (-3,1), kapı, R1 (-3,3) ~4,05
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.W, 2);
yield return Move(Key.D);                 // A → B (3,2) ~0,57
yield return Move(Key.W);                 // R2 (3,3) ~0,84
yield return StartCloneTurn();
// Tur 3
yield return Move(Key.W);
yield return Move(Key.D, 2);              // X (2,-3) ~0,57; dönüş ~0,84
yield return new WaitForSeconds(3.76f);
yield return Move(Key.D);                 // T ~4,60 = basış p; X ~4,65'te düşer
yield return StartCloneTurn();
// Tur 4
yield return Move(Key.W, 4);
yield return Move(Key.D);                 // (1,0) ~1,11
yield return WaitUntilOpen(cyanDoor, 5f); // ~4,60
yield return Move(Key.D);                 // kapı (2,0) ~4,75
yield return Move(Key.D);                 // R3 (3,0) ~5,02 → akor
yield return new WaitForSeconds(0.2f);    // halka tetiği için tampon
Assert.That(gate.enabled, Is.False);      // G açık (collider kapalı)
yield return Move(Key.A);                 // kapıya geri ~5,49 (pencere 6,10'da biter)
yield return Move(Key.A, 2);              // (0,0)
yield return Move(Key.W, 3);              // (0,1), G, E
// Level_30 → MainMenu
```

### Zamanlama (Δ ≈ 0,255–0,27; tur 2–4 saati tur başından)

- **Kutu:** 0,54'te ışında, tur boyunca. Klon 1 amber kapıya 3,78'de girer.
- **Halkalar:** R2 ~0,97'den (tetik), R1 ~4,18'den itibaren dolu. Oyuncu R3'e 5,02'de basar: **R1'e pay 0,84.** Alt sınır: p + 0,42 ≥ 4,18 + 0,4 → p ≥ 4,16.
- **Pencere:** [4,60; 6,10]. Oyuncu 4,75'te girer, 5,49'da kapı hücresine geri döner: **kapanışa pay 0,61** (tampon 0,2 dahil; tamponsuz 0,81). Kapı hücresindeyken pencere biterse kapı bekler (M1 kural 5), kimse ezilmez.
- **Kilit:** akor kurulduğu karede `gate.Open()` **[kod: ResonanceLock.Update]**; oyuncu G'ye ~6,4'te varır. Pay ≥ 1,2.
- **Anahtar cebi:** klon 3, X'te 0,57–4,60 bekler; X 4,65'te düşer. Klon 3 T'de kalır.

## Neden çözülebilir, yanlış denemeler neden başarısız

**Zorunlu dağılım:** Basan aktör cepte kalır: X, ayrıldıktan 0,05 sn sonra düşer, sonraki adım en erken 0,125 sn sonradır **[kod: isMoving]**. Kalan iki klon ve oyuncu üç halkayı tutar. Işını tutacak aktör kalmaz: kutu şarttır. 3. turda en fazla iki halka dolu olabilir (bir klon cepte ya da hiç basan yok), bu yüzden akor 4. turdan önce kurulamaz.

1. **Hemen basmak:** Tur 3'te X'te beklemeden `D` (p ≈ 0,84). Pencere [0,84; 2,34].
   - Oyuncu R3'e ~1,6'da basar ama R1 boştur (klon 1 4,18'de varır): akor 2/3.
   - Halkada beklerse pencere biter, kapı arkasından kapanır. Klon 1 R1'e varınca akor tamamlanır ve **G açılır, ama oyuncu R3 cebinde kilitlidir.** **Pay 1,84 sn.** Görülen: kilit sayacı 3/3, "Exit open", kapalı turkuaz kapı. Sıfırla gerekir.
2. **Halkada kalmak (asıl yanlış deneme, L11 alışkanlığı):** Doğru basış, ama oyuncu akoru görünce R3'te bekler. 6,10'da pencere biter; kapı hücresi boştur, kapı kapanır. Oyuncu içeride kalır. **Pay:** geri adım en geç ~5,7'de atılmalı, oyuncunun önünde ~0,7 sn vardır. Görülen: anahtar halkası boşalır, G açık, turkuaz kapı kapalı.
3. **Kutuyu kullanmamak / ikinci kez itmek:** Kutu (−2,−1)'e geçer ve ışından çıkar; amber kapı kapanır, R1'e kimse ulaşamaz. Kutu (−2,0)'a itilirse merkez yolunu da tıkayabilir. Görülen: tam ışın, sönük alıcı tacı. Sıfırla.
4. **Basan klonun geri dönmesi:** Tur 3'te T'den sonra `A`: X çukurdur **[kod: IsHoleAt]**. Bu tasarımdır, klon cepte kalır.
5. **Kısayol kontrolü:**
   - **Daha az klon:** 2 klonla akor kurulamaz (yukarıdaki sayım). Tur 3'te çıkmaya çalışan oyuncu G'de çarpar.
   - **Kutu kapı takozu:** Kutu z = 0 sırasından turkuaz kapıya itilebilir ama ışından çıkar. Işını bir klon tutmalıdır; aktör sayısı 4'e çıkar. Kısayol değildir.
   - **Tek başına pencere:** Oyuncu basarsa cepte kalır.
   - **Klonu izlemek:** Her kol çıkmazdır; izleyen oyuncu bir halkada kalır.
   - **Erken / geç:** Geç basış serbesttir. Alt sınır p ≥ 4,16'dır (R1 dolmadan R3'e basmak akoru kurmaz).
6. **Başka geçerli dağılım:** Tur 1 anahtar, tur 2 pencerede R3'te kalan klon, tur 3 kutu + R1. Oyuncu R2'ye ışınlanır, akoru kurar, B'ye basıp A'ya döner ve çıkar. Kilidin tutma kuralı burada da gerekir. Kabul edilir.
7. **Soft-lock:** 1. ve 2. denemede (R3 cebi), 3. denemede (kutu). Hepsi görünür; Sıfırla **[kod: RestartLevel]**.

## Kabul ölçütleri

- Menüde `LevelButton_30` → indeks **31**. L29 → L30 → MainMenu akışı çalışır.
- Klavye ve dokunmatik çözüm MainMenu'ya döner.
- Tur 4'te G, akor kurulduktan sonra oyuncu çıkana kadar hiç kapanmaz. Turkuaz kapı oyuncu çıktıktan sonra kapanır.
- 1. denemede: `CompletedChords == 1`, G açık, turkuaz collider açık, oyuncu (3,0)'da.
- Kilit metni tek akor için doğru sayıyı ve etiketi gösterir (aşağıdaki kod değişikliği).
- Portre 1080×2340 ve yatay 1280×720'de üç halka, kutu, ışın direkleri, iki ped, anahtar cebi, iki kapı, G ve çıkış görünür. Kadraj ~11,6. Batch ≤ 120 (klonlar oynarken).
- Gri tonlamada: halkalar şekliyle, ışın uzunluk/kıvılcımla, anahtar dilim halkasıyla, pedler daireyle okunur.

### Test listesi (`LevelThirtyTests`)

1. `MenuSelectionLoadsLevelThirty`: oyuncu (0,−4).
2. `KeyboardEcho`, `TouchEcho`: yukarıdaki dizi, sonunda `MainMenu`.
3. `PressingAtOnceLocksYouBehindTheTimedDoor`: 1. deneme.
4. `StayingOnTheLastRingLocksYouIn`: 2. deneme.
5. `OverpushedBoxClosesTheBeamDoor`: 3. deneme (tek tur).
6. `ChordCannotFormBeforeTheLastTurn`: tur 3'te iki klonla akor 2/3 kalır.
7. `LevelTwentyNineTests` çözümü: sonda `Level_30`.

## Uygulama notları

- Sahne Level_11'den (rezonans kilidi, halkalar, metin) türetilir; kutu ve ışın Level_22'den, ped Level_19'dan, anahtar Level_17'den, çöken karo Level_20'den.
- Halka plakaları `pairedDoor` olmadan kurulur (L11 deseni **[niyet]**), renk mor (`Plate_2`); turkuaz anahtar ve amber ışınla karışmaz.
- **Paylaşılan kod değişiklikleri (V3):**
  1. `ResonanceLock`: metin bugün sabit "Hold three … / Triangles / Diamonds / Rings" yazar **[kod]**. Sayı `plates.Length`'ten gelmeli, şekil satırı yalnız çok akorlu kilitte çıkmalı.
  2. `ResonanceLock.ResetLock()` (`CompletedChords = 0`, metni yenile), `LevelResetManager` tur başında çağırır. Bugün `CompletedChords` hiç sıfırlanmaz ama kapı `ResetDoor` ile kapanır **[kod: LevelResetManager.cs:222–227]**; kilit son turdan önce tamamlanırsa kalıcı kilitlenir. L30'da bu olamaz (yukarıdaki sayım), ama güvenlik için önerilir. L11'i etkilemez: L11 akorları üç aktör ister, bu da yalnız son turda vardır.
- `LevelTwentyNineTests.Solve` beklenen sahne `Level_30`.

## Riskler ve açık sorular

1. **Okunurluk:** 14 mekanik parça. Kollar ayrıdır ve her kolda tek mekanik vardır. Yine de QA portrede batch ve okunurluğu ölçmelidir.
2. **Halkaya kısa basış:** Plakalar fizik tetiğiyle sayar **[kod: PressurePlate OnTriggerEnter/Exit]**. Oyuncunun R3'te geçirdiği süre en az ~0,2 sn olmalıdır; test bunu bekleyerek güvenceye alır. Cihazda doğrulanmadı (T7).
3. **Üçüncü klonun görünüşü** L29 ile aynı risk (aynı malzeme).
4. Önerilen ipucu: **"The lock remembers. The timed door does not — step out before it shuts."**

## Uygulama sonucu (T16)

- Düzen notta yazıldığı gibi kuruldu. Halkalar mor plaka (`pairedDoor` yok), sembolleri L11'in halka çizgisi. Rezonans kapısı mor (halkalarla aynı), amber kapı z, turkuaz kapı x boyunca (dönüş 90) geçilir. Kilit metni `ChordScore` L11'den kopyalandı.
- Kod: `ResonanceLock` metni sayıyı plaka sayısından yazar, şekil satırını yalnız çok akorlu kilitte gösterir; `ResonanceLock.ResetAll()` tur başında `CompletedChords`'u sıfırlar (`LevelResetManager`). L11 testleri değişmeden geçti.
- Ölçülen: oyuncu R3'e klon 1 R1'e vardıktan 0,96–0,98 sn sonra basar; kapı hücresine geri döndüğünde pencerede 0,54 sn kalır; hemen basışta akor pencere kapandıktan 1,59 sn sonra kurulur (oyuncu R3 cebinde kilitli, Sıfırla temiz).
