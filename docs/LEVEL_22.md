# Bölüm 22 — Kesik Işın (tasarım)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T14). Mekanik: [MECHANIC_LASER_GATE](MECHANIC_LASER_GATE.md). **[kod]** = depoda doğrulandı (`6920816` + çalışma ağacı), **[niyet]** = uygulanınca doğrulanacak.

## Amaç

Yeni fikir tek: **ışını kesen her şey kapıyı açar, kutu da.** Kutu, ışında bırakılan kalıcı bir tutucudur.

- Oyuncu önce ışına kendisi basar: kapı açılır, inince hemen kapanır. "Bu bir hat plakası" der.
- Kutuyu ışına iter: kapı açık kalır, oyuncu kendisi geçer.
- Arkada mor plaka ve mor kapı vardır. **Plakayı kutu tutamaz** (mevcut kural **[kod: PressurePlate yalnız `IActorTag` sayar]**). İş bölümü kendiliğinden çıkar: klon plakaya, kutu ışına.
- Ön koşul: 1–6 (plaka/kapı, klon), 7 (kutu itme). Yeni etkileşim tek: kutunun ışını tutması.

## Düzen (6×7, yalnız zemin)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z), x −3…2, z −3…3.

```
 z\x  -3   -2   -1    0    1    2
  3    .    .    .    .   [m]   E
  2    M    .    .    #    #    #
  1    .    .    .    #    #    #
  0    #   [c]   #    #    #    R      R = cyan alıcı direği
 -1    .    .    .    .    .    |      | = ışın hücresi
 -2    S    .    .    .    K    |
 -3    .    .    .    .    .    Y      Y = cyan yayıcı direği
```

- `S` başlangıç (−3,−2). `K` kutu (1,−2), L7 ahşap kutusu.
- **Cyan ışın** `Gate_1`: yayıcı Y (2,−3), alıcı R (2,0). İkisi de katı direktir. Işın hücreleri (2,−2) ve (2,−1).
- `[c]` `CyanDoor` (−2,0), `Gate_1`'e bağlıdır. En yakın ışın hücresine 5 adım uzaktadır, komşu değildir.
- `M` mor plaka `Plate_2` (−3,2). `[m]` `MagentaDoor` (1,3). Plakaya 5 adım uzaktadır, komşu değildir.
- `E` çıkış (2,3), yeşil. Komşuları: mor kapı ve duvar. Çıkışa yalnız mor kapıdan girilir.
- `#` duvar ya da boşluk bloğu (Wall engelleyicisi). Alt bölge (z −3…−1) ile üst bölge (z 1…3) arasındaki tek geçit cyan kapıdır.
- **Kutu ışına girince bir daha çıkamaz:** Doğuda kenar vardır. Kuzeyde R direği, güneyde Y direği durur. Kutu hat boyunca (2,−2) ile (2,−1) arasında itilebilir. Bu "kalıcı tutucu" fikrini görsel olarak da taşır.

## Ayarlar

- `LevelConfig_22`: `levelName: Level_22`, `levelIndex: 22`, `maxTurns: 2` (1 klon), `nextSceneName: Level_23`, `nextSceneIndex: 24`.
- `LevelConfig_21`: `nextSceneName: Level_22`, `nextSceneIndex: 23` (bugün plan `MainMenu`/0 **[kod: LEVEL_21 notu]**).
- Build indeksi **23**. Menüde `LevelButton_22` → 23.
- `TurnTimer.turnDuration: 60`. Çözüm ~7 sn sürer (tur 1 ~3 sn, tur 2 ~4 sn). Par rehberi ~8 sn.
- `OrthographicBoardFraming.minimumWidth` **9,9** (6×7, L19 değeri **[kod: LEVEL_19 notu]**). Direkler tahtanın içindedir.

## Çözüm

1. **Tur 1:** `D×3` ile (0,−2)'ye yürü, `D` ile kutuyu ışına it (kutu (2,−2), kapı açılır). `W`, `A×3` ile (−2,−1)'e, `W` ile kapıdan geç, `W`, `A`, `W` ile plakaya (−3,2) çık. CLONE.
2. **Tur 2:** Klon kutuyu ~0,81 sn'de iter ve ~2,97 sn'de plakaya çıkar. Oyuncu `W`, `D` ile kapının önüne (−2,−1) gider, kapı açılınca `W×4` ile (−2,3)'e, `D×2` ile (0,3)'e yürür. Mor kapı açılınca `D×2` ile çıkar.

- Eşdeğer: tur 2'de kutuyu oyuncu iter (klon itişinden ≥ 0,2 sn önce ya da sonra). Kutu zaten ışındaysa klonun adımı boş hücreye düşer, klon yoluna devam eder.

### Test dizisi (`LevelTwentyTwoTests`)

```csharp
// Tur 1 (kayıt ilk adımda başlar)
yield return Move(Key.D, 3);              // (0,-2)
yield return Move(Key.D);                 // iter: kutu (2,-2), oyuncu (1,-2), ~0,81 sn
Assert.That(cyanDoor.enabled, Is.False);
yield return Move(Key.W);                 // (1,-1)
yield return Move(Key.A, 3);              // (-2,-1)
yield return Move(Key.W);                 // kapı (-2,0)
yield return Move(Key.W);                 // (-2,1)
yield return Move(Key.A);                 // (-3,1)
yield return Move(Key.W);                 // plaka (-3,2), ~2,97 sn
AssertCell(player, -3, 2);
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.W);                 // (-3,-1)
yield return Move(Key.D);                 // (-2,-1)
yield return TimedSwitchTestUtil.WaitUntilOpen(cyanDoor, 2f);
yield return new WaitForSeconds(0.15f);
yield return Move(Key.W, 4);              // kapı, (-2,1), (-2,2), (-2,3)
yield return Move(Key.D, 2);              // (0,3)
yield return TimedSwitchTestUtil.WaitUntilOpen(magentaDoor, 3f);
yield return new WaitForSeconds(0.15f);
yield return Move(Key.D, 2);              // mor kapı (1,3), çıkış (2,3)
// Level_22 → Level_23
```

### Zamanlama (Δ ≈ 0,255–0,27 sn test adımı, klon adımı 0,125 sn)

- **Tur 1 kaydı:** itme 3Δ ≈ 0,81 sn'de, plaka 11Δ ≈ 2,97 sn'de.
- **Tur 2:** Oyuncu (−2,−1)'e ~0,3 sn'de varır ve cyan kapıyı bekler (açılış ~0,81). Mor kapının önüne (0,3) ~2,4 sn'de varır ve açılışı bekler (~2,97).
- **Pay:** İki tutucu da kalıcıdır (kutu ışında, klon plakada tekrarını bitirir). Kapanma penceresi yoktur, pay sınırsızdır. Erken varan oyuncu yalnız bekler. Test, iki kapının oyuncu çıkana kadar hiç kapanmadığını doğrular.

## Neden çözülebilir, yanlış denemeler neden başarısız

Tur 2'de üç iş vardır: ışını tut, plakayı tut, iki kapıdan geç. Geçen oyuncu tutamaz. Plaka aktör ister. Bu yüzden klon plakaya, kutu ışına gider. Tek klon iki işi sırayla da yapamaz: plakadan ışına giden klon cyan kapıdan geçmeli. Klon ışından inince ışın tamamlanır ve kapı hemen kapanır.

1. **Klon ışını tutsun (asıl yanlış deneme, plaka alışkanlığı):** Tur 1: `W`, `D×5` ile (2,−1)'de dur, CLONE. Tur 2: klon ışını keser, cyan kapı açılır. Oyuncu plakaya çıkar, mor kapı açılır. Plakadan indiği an mor kapı kapanır. Mor kapı plakaya 5 adım uzaktadır.
   - **Görülen:** Mor kapı oyuncunun arkasından kayarak kapanır. Klon ışında durur, kutu yerinde durur. Bu, "kutu da kesebilir" sorusunu doğurur.
   - Oyuncu tur 2'de kutuyu da ışına iterse, ışında iki kesici olur ama plaka yine boştur.
2. **Işından kapıya koşmak (tek başına):** Oyuncu (2,−1)'e basar, kapı açılır. `A` ile indiği an kapı kapanır. Kapıya en az 5 adım vardır. **Kapanma, ikinci adımdan önce olur.** Bu fark zamanlamaya değil kurala bağlıdır.
   - **Görülen:** Işın uzar, alıcının mercek ışığı yanar, kapı kapanır.
3. **Kutuyu yanlış itmek:**
   - Kuzeye (1,−1): ışına girmez. `D` ile (0,−1)'den yeniden itilebilir.
   - Güneye (1,−3): `D` ile (0,−3)'ten itilebilir.
   - Batıya: (−1,−2) ve ötesi. Köşeye (−3,y) itilirse kurtarılamaz. **Sıfırla** düğmesi bölümü yeniden başlatır **[kod: LevelResetManager.RestartLevel]**.
   - Kutu kapının önüne (−2,−1) itilirse yoldan doğu ya da batı yönünde itilerek çekilebilir.
4. **Kısayol kontrolü:**
   - **"Kutuyu ışına it, tek başına geç":** Cyan kapıdan geçer (bu bilerek böyle), ama mor kapı için plakada bir aktör gerekir. Tek turda çözülmez.
   - **Kutu plakaya:** Kutu üst bölgeye ancak cyan kapıdan geçerek gider. Plakaya varsa bile basmaz **[kod]**.
   - **Klonu izlemek:** Klon plakada biter, oyuncu izlerse plakada durur. İzleyerek çıkışa gidilmez.
   - **Kapıda bekleme:** Cyan kapı hücresinde duran oyuncu kapıyı açık tutar, ama mor kapıyı açmaz.
   - **Plaka–kapı komşuluğu:** Yok (5 adım). Işın–kapı komşuluğu: yok.
5. **Yarış riski:** Oyuncu tur 2'de tur 1'i aynı hızla tekrarlarsa iki itme ≤ 0,125 sn arayla gelebilir. İkinci itme reddedilir. Klonun itişi reddedilirse klon (0,−2)'de kalır ve plakaya çıkmaz. **Görülen:** klonun engel halkası. Test dizisi bu yoldan uzak durur (tur 2 oyuncusu kutuya dokunmaz).

## Kabul ölçütleri

- Menüde `LevelButton_22` → indeks 23. L21 → L22 → L23 zinciri çalışır.
- Klavye ve dokunmatik ile tam çözüm `Level_23`'e geçer.
- 1. yanlış denemede oyuncu (0,3)'te kalır, mor kapı collider'ı açıktır, cyan kapı açıktır.
- 2. yanlış denemede oyuncu (−2,−1)'de kalır. Kapı, ışından iniş adımının kabulünden ≤ 2 kare sonra kapalıdır.
- Kutu ışındayken oyuncu uzaklaşsa da cyan kapı açık kalır (3 sn yoklama).
- Portre 1080×2340 ve yatay 1280×720'de iki direk, ışın, kutu, iki kapı, plaka ve çıkış güvenli alanda görünür. Dünya kadrajı ~9,9 birimdir.
- Gri tonlamada ışının sağlam ya da kesik olduğu uzunluk ve kıvılcımdan okunur. Işın kapısı üst kenar çubuğuyla plaka kapısından ayrılır.

### Test listesi (`LevelTwentyTwoTests`)

1. `MenuSelectionLoadsLevelTwentyTwo`: oyuncu (−3,−2).
2. `KeyboardBoxHoldsTheBeam` ve `TouchBoxHoldsTheBeam`: yukarıdaki dizi, sonunda `Level_23`.
3. `CloneOnTheBeamLeavesThePlateEmpty`: yanlış deneme 1. Tur 2: `W`, `D`, açılış, `W×3` → (−2,2), `A` → (−3,2), `W` → (−3,3), `D×3` → (0,3), `D`. Beklenen: oyuncu (0,3), mor kapı kapalı.
4. `SteppingOffTheBeamClosesTheDoorAtOnce`: yanlış deneme 2. Tur 1: `W`, `D×5`, `A×4` → (−2,−1), `W`. Beklenen: oyuncu (−2,−1), kapı kapalı.
5. `LevelTwentyOneTests` çözümü: sonda `Level_22`.
- Mekanik testleri `LaserGateTests` bu sahneyi kullanır (bkz. mekanik notu).

## Uygulama notları

- `Assets/Scenes/Level_22.unity`, Level_19'dan (6×7, plaka ve kapı) türetilir. Kutu Level_7'nin ahşap kutusudur.
- `CyanDoor` (−2,0) z ekseni boyunca geçilecek şekilde döner. `MagentaDoor` (1,3) x ekseni boyunca geçilir.
- Üst bölgenin doğusu (x 0…2, z 1…2) L13 boşluk görünümünde tek bir blok olabilir (batch bütçesi ≤ 120).

## Riskler ve açık sorular

1. Plaka eski bir mekaniktir. Kural gereği "bir yeni fikir" korunur, ama oyuncu ilk denemede klonu ışına koyabilir. Bu bilerek 1. yanlış denemedir. Görülen geri bildirim (mor kapının kapanması) yeterli olmalı. Cihazda doğrulanmadı.
2. Tur 1'de kapı ilk kez kutuyla açılır. Oyuncu kutuyu hiç denemezse "ışına bas, kapıya koş" ile takılabilir. İpucu metni bunu karşılar: "Anything in a beam cuts it — even a box."
