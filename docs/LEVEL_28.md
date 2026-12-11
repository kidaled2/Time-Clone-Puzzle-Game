# Bölüm 28 — Yıkık Köprü (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T16). Mekanikler: [MECHANIC_TELEPORTER](MECHANIC_TELEPORTER.md) + çöken karo (L13–15) + rampa ve üst kat (L7). **[kod]** = depoda doğrulandı (11 Aralık 2026, `66453f3` + çalışma ağacı), **[niyet]** = uygulanınca doğrulanacak.

## Amaç

- Ada, ana karaya tek bir çöken karoyla bağlıdır. Klon geçince köprü arkasında yıkılır: **yol tek yöndür**.
- Adadan dönüşün tek yolu, rampadan üst kata çıkıp güvertedeki boşluğa yürümektir. Aktör boşluktan aşağıdaki **B pedine düşer** ve kapalı bir cepteki A pedine çıkar (M2 kural 2: düşerek pede inen ışınlanır).
- **Yeni etkileşim tek: pede düşerek varmak, bir klonun ikinci işine giden yoldur.** L21'de bu yalnız yanlış denemenin geri bildirimiydi; burada doğru çözümün parçasıdır.
- Bunun sonucu: klon 1 **iki iş** yapar. Önce adadaki turkuaz plakayı, ötekiler turkuaz kapıdan geçene kadar tutar. Sonra güverteden düşüp ışınlanır ve cepteki mor plakayı kalıcı tutar.
- Ön koşul: 7 (rampa, üst kat), 13–14 (çöken karo), 19–21 (ped, düşerek ışınlanma). Zamanlı anahtar ve ışın yoktur.

## Düzen (7×8; zemin y = 0,5, üst kat y = 1,6)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z), x −3…3, z −4…3.

```
 z\x  -3   -2   -1    0    1    2    3
  3    U    U    U   (B)   #    #   (A)     ← U üst kat; (0,3)'te üst karo yok, altında B
  2   R↑    #    #    #    #    #   Pm
  1    .    ~    ~    ~    ~    ~    #
  0   Pc    ~    ~    ~    ~    ~    E
 -1    X    ~    ~    ~   Pa    #   [m]
 -2    .    .    .    #    .    #    .
 -3    .    .    .   [c]   .   [a]   .
 -4    .    .    S    #    ~    ~    ~
```

- **Başlangıç bölgesi** x −3…−1, z −4…−2. `S` (−1,−4).
- `X` çöken karo (−3,−1), `collapseDelay 1,0` (varsayılan **[kod]**). Ada ile tek zemin bağlantısıdır.
- **Ada:** `Pc` turkuaz plaka `Plate_1` (−3,0), rampa girişi (−3,1), `R↑` rampa (−3,2) kuzeye (W) çıkar **[kod: RampTile ascendDirection]**.
- **Güverte (üst kat):** (−3,3), (−2,3), (−1,3), altlarında destek duvarı (L7/L21 düzeni). **(0,3)'te üst karo yoktur.** Altındaki zemin hücresi `(B)` daire pedidir; komşuları duvardır.
- **Mor cep:** `(A)` daire ped (3,3), `Pm` mor plaka `Plate_2` (3,2). Cebe yalnız ışınlanarak girilir; çıkmazdır.
- **Doğu bölgesi:** `[c]` `CyanDoor` (0,−3) başlangıç bölgesiyle bağlar (Pc'ye bağlı). Kol: (1,−3) → (1,−2) → `Pa` amber plaka `Plate_3` (1,−1). Çıkış yolu: (1,−3) → `[a]` `AmberDoor` (2,−3) → (3,−3) → (3,−2) → `[m]` `MagentaDoor` (3,−1) → `E` (3,0), yeşil.
- **Mesafeler:** S→Pc 6 adım (`W W A A W W`). Pc→Pm 7 adım (`W W W D D D S`, altıncısı düşüş). S→cyan kapı 2 (`W D`).

## Ayarlar

- `LevelConfig_28`: `levelName: Level_28`, `levelIndex: 28`, `maxTurns: 3` (2 klon), `nextSceneName: Level_29`, `nextSceneIndex: 30`.
- `TurnTimer.turnDuration: 90`. Çözüm ~5 sn. Par rehberi ~7 sn.
- `minimumWidth` **11,6**: 7×8 için (7+8)/√2 + 0,7 ≈ 11,3, üst kat yüksekliği için +0,3 (L21 deseni).
- **Neden 2 klon:** Üç plaka (Pc, Pa, Pm) ve iki klon vardır. Bu yüzden bir klon iki plaka tutmalıdır. Bunu yalnız ada-düşüş-cep yolu sağlar.

## Çözüm

1. **Tur 1 (klon 1 = Pc, sonra Pm):** `W W A A W W` ile köprüden Pc'ye geç. Köprü arkanda yıkılır. **~0,8 sn Pc'de bekle.** `W W W` ile rampadan güverteye çık, `D D D` ile boşluğa yürü: B'ye düşer, A'ya çıkarsın. `S` ile Pm. CLONE.
2. **Tur 2 (klon 2 = Pa):** `W`. Turkuaz kapı açılınca `D`, `D W W` ile Pa. CLONE.
3. **Tur 3:** `W`, kapı açılınca `D D` ile turkuaz ve amber kapı, `D W` ile (3,−2). Mor kapı açılınca `W W` ile çıkış.

### Test dizisi (`LevelTwentyEightTests`)

```csharp
// Tur 1
yield return Move(Key.W, 2);              // kayıt t=0
yield return Move(Key.A, 2);              // (-3,-2) ~0,81
yield return Move(Key.W, 2);              // X ~1,08, Pc (-3,0) ~1,35; X ~2,35'te çöker
Assert.That(cyanDoor.enabled, Is.False);
yield return new WaitForSeconds(0.78f);   // Pc'de ~2,40'a kadar
yield return Move(Key.W, 3);              // (-3,1) 2,40, rampa, güverte (-3,3)
yield return Move(Key.D, 3);              // (-2,3), (-1,3), boşluk → B → A (3,3) ~3,75
AssertCell(player, 3, 3);
yield return Move(Key.S);                 // Pm (3,2) ~4,02
Assert.That(magentaDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.W);                 // (-1,-3)
yield return WaitUntilOpen(cyanDoor, 3f); // klon 1 Pc'de ~1,35
yield return Move(Key.D);                 // kapı (0,-3) ~1,50
yield return Move(Key.D);                 // (1,-3) ~1,77 (kapıdan çıkış)
yield return Move(Key.W, 2);              // Pa (1,-1) ~2,31
Assert.That(amberDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 3
yield return Move(Key.W);
yield return WaitUntilOpen(cyanDoor, 3f);
yield return Move(Key.D, 2);              // kapı ~1,50, (1,-3) ~1,77
yield return WaitUntilOpen(amberDoor, 3f);// klon 2 Pa'da ~2,31
yield return Move(Key.D, 2);              // amber (2,-3) ~2,46, (3,-3)
yield return Move(Key.W);                 // (3,-2) ~3,00
yield return WaitUntilOpen(magentaDoor, 3f); // klon 1 Pm'de ~4,02
yield return Move(Key.W, 2);              // mor (3,-1) ~4,17, E
// Level_28 → Level_29
```

### Zamanlama (Δ ≈ 0,255–0,27; tur 2–3 saati tur başından)

- **Klon 1:** Pc'de 1,35–2,40. Rampaya 2,40'ta adım atar, düşüş ~3,75, Pm 4,02'den itibaren (tetik ~4,15).
- **Turkuaz kapı:** klon 2 ve oyuncu kapı hücresini 1,77'de bırakır, Pc 2,40'ta boşalır. **Pay 0,63.** Plaka kapısı içeride kimse olsa da hemen kapanır **[kod: PressurePlate.EvaluateState]**; pay bu yüzden kapıdan çıkışa göre ölçülür.
- **Amber kapı:** Pa 2,31'den (tetik ~2,44) dolu, oyuncu 2,46'da girer (test, açılış + 0,15).
- **Mor kapı:** oyuncu (3,−2)'de ~1,2 sn bekler. Üst sınır yoktur, Pm kalıcıdır.
- Rampa adımında `rampMountDuration 0,2` **[kod: PlayerMovementController]** girdiyi geciktirebilir. Testler `Move` dönüşünü kullanır; düşüş anı ölçülür, sabit sayı varsayılmaz **[niyet]**.

## Neden çözülebilir, yanlış denemeler neden başarısız

**Zorunlu dağılım:** Pc adadadır, Pm cepte, Pa doğu kolunda. Doğu koluna turkuaz kapıdan, cebe yalnız düşüşle varılır. Pa'yı tutan klonun turkuaz kapıdan geçmesi için Pc o sırada dolu olmalıdır. Bu yüzden 1. tur klonu Pc → Pm yapar, 2. tur klonu Pa'yı tutar. Sıra da zorunludur: 1. turda Pa'ya ulaşılamaz.

1. **Pc'de kalmak (asıl yanlış deneme, L1 alışkanlığı):** Tur 1 `W W A A W W` ve dur. Tur 3'te Pm boştur; oyuncu (3,−2)'de mor kapıya çarpar. Görülen: cepteki Pm sönük, A pedi boş.
2. **Köprüden geri dönmek:** Tur 1'de Pc'den sonra `S`: X çukurdur, adım reddedilir **[kod: IsHoleAt]**. Görülen: yıkık köprü. Bu, bölümün "aha" anıdır: dönüş yolu güvertedeki boşluktur.
3. **İki klonu adaya yollamak:** Tur 2'de klon 1'in ardından köprüden geç (X'e ~1,11'de; klon 1 X'i 1,35'te bırakır, köprü ~2,38'e kadar durur) ve Pc'de kal. Tur 3'te Pa boştur; oyuncu (1,−3)'te amber kapıya çarpar. **Görülen:** iki klon adada, amber plaka sönük.
4. **Önden düşüp A'da beklemek ("mahsur klon"):** 3. denemenin devamı gibi, ama 2. tur oyuncusu klon 1'den önce güverteye çıkar, ~3,0'te düşer ve **A'da durur**.
   - Klon 1'in düşüşü ~3,75'te engellenir (eş dolu) ve klon güvertenin ucunda (−1,3) mahsur kalır **[niyet: M2 kural 3–4]**. Pc de 2,40'ta boşalmıştır.
   - Görülen: klonun engel halkası boşluğa bakar, A'nın irisi kapalıdır.
5. **Kısayol kontrolü:**
   - **Daha az klon:** Üç plaka kalıcı tutulmalı (Pa, Pm) ya da geçiş anında dolu olmalı (Pc). Oyuncu kendi geçtiği kapıların plakasını tutamaz.
   - **Klonu izlemek:** Ada ve cep çıkmazdır; çıkış doğu bölgesindedir.
   - **Durmak / erken-geç:** Pc'den çok erken ayrılmak (beklemeden, ~1,62) turkuaz kapıyı 0,27 sn açık bırakır. Kapının önünde bekleyen hızlı bir oyuncu buna yetişebilir. Bu aynı çözümdür, kısayol değildir.
   - **Kutu:** yoktur.
6. **Soft-lock:** Cepteki aktör çıkamaz; B'nin hücresi de kapalıdır (A'ya basan B'ye döner, B'den adım atılacak yer yoktur). İkisi de yalnız o turu bitirir; CLONE ya da Sıfırla **[kod: RestartLevel]**.

## Kabul ölçütleri

- Menüde `LevelButton_28` → indeks **29**. L27 → L28 → L29 akışı çalışır.
- Klavye ve dokunmatik çözüm Level_29'a geçer.
- Tur 1'de oyuncu güverteden düşer ve (3,3)'te çıkar; kayıttaki düşüş karesinin hedefi (0,3)'tür (M2 kural 8).
- 1., 3. ve 4. denemede ilgili kapı collider'ı açık kalır; 4. denemede klon 1 `IsBlocked` ve (−1,3)'te.
- Portre 1080×2340 ve yatay 1280×720'de köprü, rampa, güverte boşluğu, iki ped, üç kapı ve çıkış görünür; B güverte desteğinin arkasında kalmaz. Kadraj ~11,6.
- Gri tonlamada: çatlak köprü, daire pedler ve boşluk şekilden okunur.

### Test listesi (`LevelTwentyEightTests`)

1. `MenuSelectionLoadsLevelTwentyEight`: oyuncu (−1,−4).
2. `KeyboardBrokenBridge`, `TouchBrokenBridge`: yukarıdaki dizi, sonunda `Level_29`.
3. `StayingOnTheIslandPlateLeavesTheExitShut`: 1. deneme.
4. `TwoClonesOnTheIslandLeaveAmberEmpty`: 3. deneme.
5. `WaitingOnTheArrivalPadStrandsTheClone`: 4. deneme.
6. `LevelTwentySevenTests` çözümü: sonda `Level_28`.

## Uygulama notları

- Sahne Level_21'den türetilir (güverte, boşluk, B, rampa). Çöken karo Level_15'ten kopyalanır.
- Kapı yönleri: turkuaz ve amber x boyunca, mor z boyunca geçilir.
- `LevelTwentySevenTests.Solve` beklenen sahne `Level_28`.

## Riskler ve açık sorular

1. **Yol haritası sapması:** "Bloklanırsa klon mahsur kalır" çözümün parçası değil, 4. yanlış denemedir. Çözümün çekirdeği düşerek ışınlanmadır.
2. Klonun düşüşü kayıttaki hedefle `(0, zemin y, 3)` tekrar edilir. `IsOneStepAway` yalnız x/z bakar **[kod]**; klon ped çözümü kodlanınca düşüş testi ayrıca doğrulanmalıdır.
3. Önerilen ipucu: **"The bridge falls behind you. Drop through the gap to come back."**

## Uygulama sonucu (T16)

- Düzen notta yazıldığı gibi kuruldu: rampa (−3,2) kuzeye çıkar, güverte (−3…−1,3) destek duvarlı, (0,3)'te üst karo yok ve altında B pedi. Tüm kenar engelleyicileri iki kat yüksekliğindedir (L21 deseni). Turkuaz ve amber kapı x boyunca (dönüş 90), mor kapı z boyunca geçilir.
- Test, tur 2'de turkuaz kapı açıldıktan **0,15 sn sonra** adım atar; aynı karede atılan adım tekrarda kapıya bir kare erken çarpabiliyordu.
- Ölçülen: turkuaz plaka oyuncu kapıyı geçtikten 0,77–0,78 sn sonra boşalır; oyuncu mor kapıda ~0,81 sn bekler. 4. denemede klon 1 (−1,3)'te `IsBlocked`, Sıfırla temiz başlatır.
