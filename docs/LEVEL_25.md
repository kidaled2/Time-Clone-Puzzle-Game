# Bölüm 25 — Ayna Hat (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T15). Mekanikler: [MECHANIC_TELEPORTER](MECHANIC_TELEPORTER.md) + [MECHANIC_LASER_GATE](MECHANIC_LASER_GATE.md). İkisi de henüz kodda yok; kurallar notlardan alındı **[niyet]**. **[kod]** = depoda doğrulandı (11 Aralık 2026).

## Yol haritasından sapma

Yol haritası: "Kutuyu ışınlayarak uzak bir ışın hattına koy." Notların kurallarıyla bu **yapılamaz**: ışın hücresinde ped olamaz (M3 kural 2) ve pedde duran kutu kilitlidir (M2 kural 9). Işınlanan kutu yalnız B pedinde kilitli kalır, hiçbir ışını kesemez ve A pedini kapatır.

Çözüm: aynı ikili (M2 + M3) korunur, yol haritasındaki fikir **cazip yanlış deneme** olur. "Klon ışınlanırken ışını keser" kısmı korunur: klonlar pede giderken yakın ışını kısa süre keser.

## Amaç

- Yakın turkuaz ışın, A pedine giden tek şeritlik yolun **üstündedir**. Kutu oraya konunca ışını kalıcı tutar ama yolu da tıkar.
- **Yeni etkileşim tek:** Kutu şeride, **son klon geçtikten sonra** girmelidir. Erken konan kutuyu, pede yürüyen klon önüne katıp pede iter: kutu B'ye ışınlanır, kilitlenir, A kapanır, klon şeritte takılır.
- Adadaki amber ışını ve mor plakayı klonlar tutar. Kutu ikisini de yapamaz (kutu basmaz **[kod]**, adaya giden kutu pedde kilitlenir).
- Ön koşul: 19–21 (ped, dolu eş, kutu ışınlama), 22–23 (ışın, kutu tutucu, iki klon).

## Düzen (7×7, yalnız zemin)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z), x −3…3, z −3…3.

```
 z\x  -3   -2   -1    0    1    2    3
  3    #    #    #    E    #   Pm   (B)
  2    #   (A)   #   [c]   #    .    .
  1    #    .    #   [a]  Ya    |   Ra      | = amber ışın hücresi (2,1)
  0   Yc    =   Rc   [m]   ~    ~    ~      = = turkuaz ışın hücresi (−2,0)
 -1    .    .    .    .    .    .    .
 -2    .    K    .    .    S    .    .
 -3    .    .    .    .    .    .    .
```

- `S` başlangıç (1,−2). `K` kutu (−2,−2). Ana kara: z −3…−1, 21 hücre.
- **Şerit:** giriş (−2,−1) → ışın hücresi (−2,0) → (−2,1) → `(A)` daire ped (−2,2). Şeridin iki yanı duvar ya da direktir.
- **Turkuaz ışın** `Gate_1`: yayıcı Yc (−3,0), alıcı Rc (−1,0), tek ışın hücresi (−2,0). Direkler şeridin duvarıdır.
- **Ada** (yalnız pedle): `(B)` daire ped (3,3), `Pm` mor plaka `Plate_2` (2,3), (2,2), (3,2), amber ışın hücresi (2,1).
- **Amber ışın** `Gate_3`: yayıcı Ya (1,1), alıcı Ra (3,1), tek hücre (2,1).
- **Çıkış sütunu** x = 0: `[m]` `MagentaDoor` (0,0) → `[a]` `AmberDoor` (0,1) → `[c]` `CyanDoor` (0,2) → `E` (0,3), yeşil. Girişi (0,−1).
- Komşuluk kuralı (M3 kural 8): cyan kapı ile (−2,0), amber kapı ile (2,1) komşu değildir. Pm ile mor kapı komşu değildir.
- `#` duvar, `~` boşluk. (1,2), (1,3), (−1,1…3) adayı ve şeridi çıkış sütunundan ayırır.
- **Mesafeler:** S→A 7 adım (`W A×3 W×3`). B→amber ışın 3 (`S A S`). B→Pm 1 (`A`).

## Ayarlar

- `LevelConfig_25`: `levelName: Level_25`, `levelIndex: 25`, `maxTurns: 3` (2 klon), `nextSceneName: Level_26`, `nextSceneIndex: 27`.
- `TurnTimer.turnDuration: 90`. Çözüm ~12 sn. Par rehberi ~14 sn.
- `minimumWidth` **10,6** (7×7; direkler tahta içinde). QA direk yüksekliğinin portrede kesilmediğini doğrular.
- **Neden 2 klon:** Üç kalıcı tutucu gerekir (turkuaz ışın, amber ışın, mor plaka). Kutu yalnız turkuaz ışına uyar.

## Çözüm

1. **Tur 1 (klon 1 = amber ışın):** `W`, `A×3`, `W×3` ile şeritten A'ya; B'ye çık. `S`, `A`, `S` ile (2,1)'de dur. CLONE.
2. **Tur 2 (klon 2 = plaka):** Aynı yolla (−2,1)'e. Klon 1 B'den çıkana kadar ~0,8 sn bekle (eş dolu, adım engellenir). `W` ile B'ye, `A` ile Pm'ye. CLONE.
3. **Tur 3:** `S`, `A×3` ile kutunun güneyine (−2,−3). **İki klon şeridi geçene kadar ~1 sn bekle.** `W×2` ile kutuyu (−2,0)'a it. `D×2`, `W×4` ile mor, amber, turkuaz kapıdan çık.

### Test dizisi (`LevelTwentyFiveTests`)

```csharp
// Tur 1
yield return Move(Key.W);                 // (1,-1) kayıt t=0
yield return Move(Key.A, 3);              // (-2,-1) ~0,81
yield return Move(Key.W, 3);              // ışın (-2,0) 1,08, (-2,1) 1,35, A → B ~1,62
AssertCell(player, 3, 3);
yield return Move(Key.S);                 // (3,2) ~1,89
yield return Move(Key.A);                 // (2,2)
yield return Move(Key.S);                 // amber ışın (2,1) ~2,43
Assert.That(amberDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.W);
yield return Move(Key.A, 3);
yield return Move(Key.W, 2);              // (-2,1) ~1,38
yield return new WaitForSeconds(0.8f);    // klon 1 B'den ~1,89'da çıkar
yield return Move(Key.W);                 // A → B ~2,45
yield return Move(Key.A);                 // Pm (2,3) ~2,72
Assert.That(magentaDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 3
yield return Move(Key.S);                 // (1,-3)
yield return Move(Key.A, 3);              // (-2,-3) ~0,84
yield return new WaitForSeconds(1.0f);    // klon 2 şeridi ~1,38'de bitirir
yield return Move(Key.W);                 // kutu (-2,-1) ~2,11
yield return Move(Key.W);                 // kutu (-2,0) ~2,38, cyan açılır
Assert.That(cyanDoor.enabled, Is.False);
yield return Move(Key.D, 2);              // (0,-1)
yield return Move(Key.W, 4);              // mor ~3,19, amber, cyan, E
// Level_25 → Level_26
```

### Zamanlama (Δ ≈ 0,255–0,27; tur 2–3 saati tur başından)

- **Klon 1:** ışın (−2,0) 1,08–1,35; B 1,62–1,89; amber ışın 2,43'ten itibaren.
- **Klon 2:** ışın 1,11–1,38; (−2,1)'de bekler; B 2,45; Pm 2,72'den itibaren.
- **Tur 2 eş pay:** A adımı 2,45, B 1,89'da boşalır. **Pay 0,56 sn.**
- **Tur 3 kutu payı:** kutu (−2,−1)'e 2,11'de (klon 2 orayı 1,11'de bıraktı), (−2,0)'a 2,38'de (klon 2 1,38'de bıraktı). **Pay 1,0 sn.**
- **Kapılar:** mor 3,19 (Pm 2,72 → **pay 0,47**), amber 3,46 (pay 1,03), turkuaz 3,73 (kutu 2,38'den beri).
- **Kısa kesme kapı açtırmaz:** Turkuaz kapı sütunun sonundadır. Bir klonun şeritten çıkışı L ise plakası en erken L + 2Δ'de, amber ışını L + 4Δ'de tutulur; oyuncu turkuaz kapıya mor ve amberden geçmeden giremez (≥ L + 4 adım). Kesme L'de biter, kapı hemen kapanır **[niyet: M3 kural 7]**. Kayıt ne kadar hızlı olursa olsun (0,125 sn/adım) ≥ 0,5 sn pay kalır.

## Neden çözülebilir, yanlış denemeler neden başarısız

**Zorunlu dağılım:** Plaka aktör ister, ada yalnız aktörle tutulur (kutu B'de kilitlenir). Kutu yalnız turkuaz ışına uyar. Üç iş, iki klon + kutu.

1. **Kutuyu adaya ışınlamak (yol haritası fikri, cazip):** Tur 1 `S`, `A×3`, `W×4`: kutu şeritten A'ya, oradan B'ye geçer ve kilitlenir. Oyuncu (−2,1)'den `W` ile A'ya basar: eş dolu, adım engellenir **[niyet: M2 kural 3–4]**. Görülen: B'de menekşe halkalı kutu, A'nın irisi "X" ile kapalı, amber alıcı yanık (ışın sağlam).
2. **Kutu erken (asıl zamanlama hatası):** Tur 2 başında 1,5 sn bekleyip yürümek (klon 2 şeride ~2,6'da girer), tur 3'te kutuyu hemen itmek (0,5 sn bekleyip: (−2,−1) ~1,61, (−2,0) ~1,88).
   - Klon 2 ~2,61'de (−2,0)'a adım atar ve kutuyu (−2,1)'e iter, ~2,88'de A'ya iter. Kutu B'ye ışınlanır (klon 1 B'den 1,89'da çıktı), kilitlenir. Klon 2'nin A adımı ~3,15'te engellenir, klon (−2,1)'de kalır **[kod: TryPush klonda; niyet: M2]**.
   - Görülen: ışın kısa bir an açılıp kapanır, kutu adada kilitli, mor kapı kapalı, klonun engel halkası pede bakar.
   - Payler: kutu klon 1'in çıkışından 0,53 sn sonra, klon 2'nin girişinden 0,46 sn önce (−2,−1)'den geçer.
3. **Klon 2 ışında:** Tur 2'de (−2,0)'da kalmak. Pm boş, oyuncu mor kapıda (0,0) çarpar.
4. **Kısayol kontrolü:**
   - **Tek klonla / kutusuz:** Üç tutucu gerekir; kutu plakaya ve adaya uymaz.
   - **Klonu izlemek:** Oyuncu adaya çıkar; adadan çıkış sütununa yol yoktur ((1,2), (1,3) duvar, (1…3,0) boşluk).
   - **Kısa kesmeyi yakalamak:** Yukarıdaki zamanlama maddesine göre mümkün değil.
   - **Kutu şerit girişinde (−2,−1):** Işın hücresi değildir. Klon batıdan girerken kutuyu (−3,−1) köşesine iter, kutu orada kilitlenir (görünür, Sıfırla).
   - **Kutu kapı hücresinde:** Turkuaz kapıya ancak o kapı açıkken ulaşılır.
5. **Soft-lock:** 1. denemede ve kutunun (−3,−1) köşesine gitmesinde. İkisi de görünür; Sıfırla **[kod: RestartLevel]**.

## Kabul ölçütleri

- Menüde `LevelButton_25` → indeks **26**. L24 → L25 → L26 akışı çalışır.
- Klavye ve dokunmatik çözüm Level_26'ya geçer.
- Tur 3'te üç kapı oyuncu çıkana kadar hiç kapanmaz.
- 1. denemede kutunun `LogicalPosition`'ı (3,3), A `Closed`, oyuncu (−2,1)'de; son `W` kayda girmemiş.
- 2. denemede klon 2 `IsBlocked` ve (−2,1)'de, mor kapı collider'ı açık.
- Portre 1080×2340 ve yatay 1280×720'de şerit, iki ped, dört direk, kutu, üç kapı ve çıkış görünür. Kadraj ~10,6 birim.
- Gri tonlamada: pedler daire şeklinden, ışınlar uzunluk ve kıvılcımdan, ışın kapıları üst kenar çubuğundan okunur.

### Test listesi (`LevelTwentyFiveTests`)

1. `MenuSelectionLoadsLevelTwentyFive`: oyuncu (1,−2).
2. `KeyboardMirrorLine`, `TouchMirrorLine`: yukarıdaki dizi, sonunda `Level_26`.
3. `TeleportedBoxLocksThePad`: 1. deneme.
4. `EarlyBoxIsShovedOntoThePad`: 2. deneme.
5. `CloneOnTheBeamLeavesThePlateEmpty`: 3. deneme.
6. `LevelTwentyFourTests` çözümü: sonda `Level_25`.

## Uygulama notları

- Sahne Level_23'ten türetilir; ped çifti Level_21'den kopyalanır. M2 ve M3 bileşenleri bu bloktan önce kurulmuş olmalıdır.
- Kapı yönleri: üç kapı z ekseni boyunca geçilir.
- `LevelTwentyFourTests.Solve` beklenen sahne `Level_25`.

## Riskler ve açık sorular

1. **Yol haritası sapması** (yukarıda). Kullanıcı "ped ışın hücresinde olabilir" kuralını isterse yol haritasındaki fikir doğrudan kurulabilir; bu M3 notunu değiştirir.
2. Kutunun aktör hücresine itilebilmesi (`IsBlocked` yalnız Wall) 2. denemenin tanımında kullanılmaz ama tur 3'te kutu bir klonun hücresine girerse görsel üst üste biner. Çözüm yolu bunu 1,0 sn payla dışlar.
3. Önerilen ipucu: **"Let your clones through before you plug the beam."**

## Uygulama sonucu (T15)

- Düzen notta yazıldığı gibi kuruldu. `#` ve `~` hücreleri görünmez Wall engelleyicileridir. Üç kapı z ekseni boyunca geçilir (dönüş 0).
- Ölçülen paylar (`LevelTwentyFiveTests`): tur 2 ped payı 0,48 sn, tur 3 kutu payı 0,90–0,94 sn.
- Tur 3'te oyuncu (0,−1)'e vardığında mor kapı henüz açılmamış olabilir (ölçülen bekleme ~0,01 sn). Test kapıdan önce `WaitUntilOpen` kullanır. Gerçek oyunda oyuncu bir an bekler.
