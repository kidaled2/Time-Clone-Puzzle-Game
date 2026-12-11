# Bölüm 21 — Kargo (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T13). Mekanik: [MECHANIC_TELEPORTER](MECHANIC_TELEPORTER.md). **[kod]** = depoda doğrulandı (`6920816`), **[niyet]** = uygulanınca doğrulanacak.

## Amaç

Yeni etkileşim tek: **pede itilen kutu eş pede geçer, ama yalnız eş ped boşsa.**

- Üst kattaki geçitte bir boşluk vardır. Boşluğun altındaki zemin hücresi kapalı bir cebin içindedir ve orada B pedi durur. Kutu, o hücreye yalnız ışınlanarak ulaşır ve L7'deki gibi köprü olur.
- Aynı cepte mor plaka vardır. Ona da yalnız pedle gidilir. Bu yüzden **sıra** önemlidir: önce klon pedden geçer ve B'yi boşaltır, sonra kutu gönderilir.
- İlk akla gelen hamle "kutu pedin önünde, it gitsin" hamlesidir. Bu hamle oyuncunun kendi yolunu kapatır.
- Ön koşul: 7 (kutu köprüsü, rampa, üst kat), 8 (iki klon), 19 (ped). Çöken karo ve anahtar yoktur.

## Düzen (7×6; zemin y = 0,5, üst kat y = 1,6)

W = +Z, S = −Z, A = −X, D = +X. Tahta x −3…3, z −3…2, merkez (0, −0,5).

```
 z\x  -3    -2    -1     0     1     2     3
  2    U     U     U    (B)    U    [m]U   E·U      ← üst kat sırası; (0,2)'de üst karo yok
  1    R↑    ~     ~    Pm     ~     ~     ~
  0   [c]    .     .     ~    (A)    .     .
 -1    .     .     .     .     X     .     .
 -2    .     .     .     .     .     .     .
 -3    .     .     .     S     .     .    Pc
```

- **Üst kat (z = 2):**
  - `U` üst karolardır: (−3,2), (−2,2), (−1,2), (1,2). Altlarında destek duvarı vardır (L7 düzeni **[kod: LEVEL_7 notu]**).
  - (2,2)'de üst kattaki mor kapı `[m]`, Pm'ye bağlıdır. (3,2)'de üst kattaki çıkış `E`, yeşildir. İkisinin altında da destek vardır.
  - **(0,2)'de üst karo yoktur.** Burası köprü boşluğudur. Altındaki zemin hücresi daire ped **B**'dir.
- `R↑` rampa (−3,1), kuzeye (W) çıkar ve (−3,2)'ye ulaşır. Rampaya yalnız (−3,0)'dan girilir.
- `[c]` turkuaz kapı (−3,0), rampanın tek girişidir. `Pc` turkuaz plaka (3,−3).
- `(A)` daire ped (1,0). Komşuları (2,0) ve (1,−1); (0,0) ile (1,1) boşluktur.
- `X` ahşap kutu (1,−1). (1,−2)'den kuzeye itilince A'ya, oradan B'ye geçer.
- **Cep {B, Pm}:**
  - B (0,2)'nin komşuları destek duvarları (−1,2) ve (1,2), tahta kenarı ve Pm'dir.
  - Pm (0,1)'in komşuları boşluklar (−1,1), (1,1), (0,0) ve B'dir.
  - Cebe yalnız A'dan ışınlanarak (ya da üst kattan B'ye düşerek, bkz. yanlış deneme 3) girilir.
- `S` başlangıç (0,−3).
- **Görünürlük:** Kamera +X/−Z tarafından bakar (yaw −45°). B'nin ön çaprazı (1,1) boşluktur. 45° bakışta (1,2) desteği B'yi örtmez: ışın 1,1 birim yükseklikte z ≈ 1,22'dedir, destek ise z ≥ 1,5'tedir. Pm, B'nin önündedir.
- **Mesafeler (adım):**
  - S→A: 6 (`D D W W W A`)
  - S→kutu itme: 3 (`D W W`)
  - itme sonrası (1,−1) → E: 13 (`A×4 W W W D×6`)

## Ayarlar

- `LevelConfig_21`: `levelName: Level_21`, `levelIndex: 21`, `maxTurns: 3` (2 klon), `nextSceneName: MainMenu`, `nextSceneIndex: 0`. Bu, zincirin şimdilik sonudur. L22 gelince güncellenir.
- `TurnTimer.turnDuration: 90`. Çözüm ~10 sn sürer. Par rehberi ~11 sn.
- `minimumWidth` **10,2**: 7×6 için 9,9, üstüne üst kat ve kapı yüksekliği için 0,3. QA portrede çıkışın kesilmediğini doğrular.
- **Neden 2 klon:** Sonda iki plaka kalıcı tutulmalıdır: Pc (rampa kapısı) ve Pm (çıkış kapısı). Kutuyu oyuncu iter.

## Çözüm

1. **Tur 1:** `D D W W W` ile (2,0)'a git. Kutuya dokunma. `A` ile A'ya bas ve B'ye çık. `S` ile Pm'ye bas. CLONE.
2. **Tur 2:** `D D D` ile Pc'ye bas. CLONE.
3. **Tur 3:**
   - `D W` ile kutunun arkasına (1,−2) geç.
   - **Klon 1 B'den Pm'ye inene kadar bekle.** Ped irisi açılır.
   - `W` ile kutuyu A'ya it. Kutu B'ye geçer ve boşluğu doldurur.
   - `A×4` ile (−3,−1)'e git. `W` turkuaz kapı (klon 2 Pc'de), `W` rampa, `W` üst kat (−3,2).
   - `D×3` ile kutunun üstünden geç, `D` (1,2), `D` mor kapı (klon 1 Pm'de), `D` çıkış.

Geçerli bir varyant: 2. turda oyuncu klon 1'i bekleyip kutuyu kendisi iter, sonra Pc'ye gider. 3. turda yalnız yürünür. Bu varyant da aynı dersi kullanır.

### Test dizisi (`LevelTwentyOneTests`)

```csharp
// Tur 1
yield return Move(Key.D, 2);
yield return Move(Key.W, 3);
AssertCell(player, 2, 0);
yield return Move(Key.A);                         // A → B
AssertCell(player, 0, 2);
yield return Move(Key.S);
AssertCell(player, 0, 1);                         // Pm
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.D, 3);
AssertCell(player, 3, -3);                        // Pc
yield return StartCloneTurn();
// Tur 3
yield return Move(Key.D);
yield return Move(Key.W);
AssertCell(player, 1, -2);
yield return new WaitForSeconds(1.6f);            // klon 1 B'den ≤ 1,62'de ayrılır
AssertCell(clone1, 0, 1);
yield return Move(Key.W);                         // kutu A → B
AssertCell(player, 1, -1);
AssertBoxLogical(box, 0, 2);
yield return Move(Key.A, 4);
yield return Move(Key.W, 3);
AssertCell(player, -3, 2);                        // üst kat
yield return Move(Key.D, 6);
// Level_21 → MainMenu
```

### Zamanlama (Δ ≈ 0,255–0,27 sn; saat tur başından)

- **Klon 1:** A'ya 5Δ ≈ 1,28–1,35 (B'ye varır), Pm'ye 6Δ ≈ 1,53–1,62. B, 6Δ'da boşalır.
- **Klon 2:** Pc'ye 2Δ ≈ 0,51–0,54'te basar. Turkuaz kapı tur boyunca açıktır.
- **Oyuncu (tur 3):**
  - (1,−2)'ye ~0,3'te varır. `Move` ~0,57'de döner. 1,6 sn bekleme ile itme ~2,17'dedir.
  - B'nin boşalmasından sonraki **pay ≈ 0,55 sn.** Üst sınır yoktur, iki plaka kalıcı tutulur.
- **Erken itme payı (yanlış deneme 2):** İtme ~0,57'de olur, klon 1'in A adımı 1,28'dedir. Kutu klondan **≈ 0,7 sn** önce B'dedir.

## Neden çözülebilir, yanlış denemeler neden başarısız

1. **Önce kutu (tur 1 `D W W`, asıl yanlış deneme):**
   - Kutu B'ye geçer. Oyuncu `D W` ile (2,0)'a gelir ve `A` ile A'ya basar. Eş pedde kutu vardır, bu yüzden adım engellenir ve oyuncu çarpar.
   - A'nın irisi kapalıdır. B'de kutunun altında menekşe "kilitli kargo" halkası görünür.
   - Cebe girilemez, mor plakaya kimse basamaz.
   - Ders: önce yolcu, sonra kargo.
2. **3. turda kutuyu hemen itmek:**
   - Kutu klon 1'den önce B'ye varır. Klon 1'in A adımı engellenir, klon (2,0)'da kalır ve engel halkası pede döner.
   - Mor kapı kapalı kalır. Oyuncu üst katta (1,2)'de çarpar.
   - Klon 1'in B'de olduğu kısa anda (5Δ–6Δ) itilirse itme reddedilir. Bu zararsız bir çarpmadır, oyuncu biraz sonra yeniden itebilir.
3. **Kutusuz geçit:**
   - Oyuncu üst kattan (0,2)'ye adım atar ve boşluktan B'ye düşer.
   - Bu kabul edilmiş bir zemin adımıdır, bu yüzden A'ya ışınlanır (1,0) (mekanik kural 2). Oyuncu ana karaya geri döner.
   - Ders: boşluğa köprü gerek. Bu deneme klon 2 Pc'deyken 2. turda yapılabilir.
4. **Kaydı B'de bitirmek (tur 1 `D D W W W A`):** Klon 1 B'de kalır. Kutu itmesi reddedilir ve Pm boştur. Oyuncu iki engeli de görür.
5. **Kısayol kontrolü:**
   - **Rampa başka yoldan:** Rampaya yalnız turkuaz kapıdan girilir. (−2,1) boşluktur.
   - **Cep başka yoldan:** Cebe yalnız A'dan ya da üstten düşerek girilir. Düşen aktör hemen A'ya çıkar, cepte kalamaz.
   - **Pm'yi kendin tutmak:** Cepten çıkınca (B'ye basıp A'ya ışınlanınca) mor kapı kapanır.
   - **Kutu başka yere:** Kutu her tur başında (1,−1)'e döner **[kod: ResetBox]**. Boşluklara itilemez (Wall engelleyicisi). Pedde duran kutu kilitlidir, geri alınamaz.
   - **Tek klonla:** İki plaka kalıcı tutulmalıdır.
   - **Hiç kıpırdamamak / klonu izlemek:** Klonu izleyen oyuncu cebe ya da Pc'ye gider, kutuyu kimse itmez.
6. **Soft-lock:** Kutuyu köşeye sıkıştırmak tur içinde kalıcıdır. Bir sonraki tur ya da Sıfırla onu geri getirir.

## Kabul ölçütleri

- Menüde `LevelButton_21`, indeks **22**'yi açar. 20 → 21 → MainMenu akışı çalışır.
- Klavye ve dokunmatik ile tam çözüm MainMenu'ye döner.
- İtmeden sonra kutunun mantıksal ve görsel konumu (0,2)'dir. Oyuncu kutunun üstünden geçerken y ≥ 1,2 kalır ve ışınlanmaz.
- `minimumWidth` 10,2. Portre ve yatayda üst kat, cep (B ve Pm), iki ped ve çıkış görünür. Kutunun B'ye inişi kesilmez.
- Renksiz okuma:
  - A ile B, daire çerçeveleriyle eşleşir.
  - "Kapalı" iris şekliyle okunur.
  - Kutunun altındaki halka bir halkadır, sarı hedef çerçevesi değildir. Hedef işareti yoktur.

### Test listesi (`LevelTwentyOneTests`)

1. `MenuSelectionLoadsLevelTwentyOne`.
2. `KeyboardPassengerThenCargo` ve `TouchPassengerThenCargo`: yukarıdaki dizi.
3. `BoxFirstBlocksYourOwnTeleport`: Tur 1 `D W W D W A`. Beklenen: kutu (0,2)'de, oyuncu (2,0)'da, Pm boş.
4. `PushingTooEarlyStrandsCloneOne`: Tur 1–2 doğru. Tur 3 `D W W` beklemeden, sonra 2 sn bekle. Beklenen: klon 1 (2,0)'da `IsBlocked`, mor kapı collider'ı açık.
5. `WalkwayWithoutBoxDropsOntoThePad`: Tur 1 `D×3` (Pc), CLONE. Tur 2 `A×3 W×5 D×3`. Beklenen: oyuncu (1,0)'da (A). Bu, mekanik testi 9'dur.
6. `LevelTwentyTests` çözümü: sonda `Level_21`.

## Uygulama notları

- **gameplay-engineer:**
  - `Level_21.unity`, Level_7 (üst kat, rampa, destekler, kutu, üst kapı) ile Level_19'un ped prefab'larından kurulur. Kutu, L7 ahşap kutusudur.
  - B pedi, boşluk hücresinin **zeminine** konur (y = 0,5 yüzeyi). Üstünde üst karo olmaz.
  - Build indeksi **22**.
- **visual-artist:** Kutu altı "kilitli kargo" halkası ve kutunun belirme efekti, ped builder'ına eklenir. V1: bu sahnede yatay ve portre görüntü alınır.

## Riskler ve açık sorular

1. **Kutu üst yüzeyinin yüksekliği:** Teleport kuralı `to.y < 1,2` ile zemin adımını ayırır. Kutunun üstünde durma yüksekliği (`StandingY = y + 1`) L7'de üst kattan geçişe izin veriyor **[kod: LevelSevenTests]**. Bu değerin ≥ 1,2 olduğu uygulamada doğrulanmalı. Değilse `Resolve` zaten yalnız "hedefte fiziksel kutu yok" dalında çağrılır (mekanik notu, kod yolu), yani kutu üstü yine ışınlanmaz.
2. **Düşerek ışınlanma (yanlış deneme 3):** Kullanıcı bu kuralı istemezse düşen oyuncu cebe kapanır ve yalnız Sıfırla ile çıkar.
3. Önerilen ipucu: **"Send the crate through the pads — but only once the far pad is clear."**
