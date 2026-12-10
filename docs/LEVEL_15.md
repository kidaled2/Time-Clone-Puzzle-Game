# Bölüm 15 — Pencere (tasarım taslağı, yeniden)

Durum: **onaylandı ve kuruldu** (10 Aralık 2026; tam paket 66/66). Eski "Takoz" tasarımı reddedildi, çünkü çözümü kutunun çatlak karoyu tutmasına dayanıyordu. Kullanıcının kararı: "Tile yıkılıyorsa kutu üstünde duramamalı ve aşağı düşmeli." Mevcut `Level_15.unity` bu nota göre yeniden kurulacak. İşaretler: **[kod]** = depodaki kodda doğrulandı (10 Aralık 2026, `6add062` + çalışma kopyası), **[niyet]** = tasarım kararı ya da gameplay-engineer'ın paralel olarak yaptığı kural değişikliği, uygulanınca doğrulanacak.

## Amaç

13–15 çöken karo dizisinin kapanışı, orta-zor. Bir klon. Yeni mekanik yok, yalnız kutu–karo kuralı değişiyor (aşağıda).

- **Yeni okuma:** Çatlak karo kutuyu taşımaz. Kutu üstündeyken karo çökerse kutu çukura düşer ve tur boyunca oyundan çıkar.
- **Ders:** Klonun geçtiği karo, kutunun da tek yoludur. Kutu karoyu klondan **önce** geçemez: kapı kapalıdır ve klon yolundaki kutuyu önüne katar. Kutu karoyu klondan **çok sonra** da geçemez: karo düşer, kutu ya düşer ya da çukura itilemez. Kutu, klon karodan çıktıktan sonraki **1 sn'lik pencerede** karşıya geçmelidir. Karşıda kutu, üst yoldaki boşluğa köprü olur (Bölüm 7).
- **Birleşen bilgiler:** Klon kayıtlı yolundaki kutuyu iter (5–7). Kutu plakaya basmaz. Çatlak karo son aktör çıktıktan 1 sn sonra düşer (13–14). L14'teki "kapı açılınca giderim" alışkanlığı yalnız hızlı davranılırsa işe yarar.

Ön koşullar: 5/7 (kutu, rampa, köprü), 13–14 (çöken karo, klonla zamanlama).

## Kural (bu bölümün dayandığı hâli)

Var olan **[kod]** (`CollapsingTile.cs`, `PlayerMovementController.cs`, `CloneController.cs`, `PushableBox.cs`):

- Kabul edilen aktör adımı karoyu çatlatır (`NotifyActorStep`, adım kabulünde). Son aktör çıkınca `collapseDelay = 1,0 sn` sonra karo çöker. Üzerinde aktör olan karo düşmez, yeniden giriş sayımı iptal eder. Üst kattaki adımlar (y ≥ 1,2) sayılmaz.
- Çöken karo Wall katmanında engelleyici açar. Oyuncu çarpar ve adım kayda girmez. Klon adımı atlanır, `IsOneStepAway` yüzünden klon turun geri kalanında kenarda bekler.
- Klon kayıtlı adımında hedefte kutu varsa onu iter (`TryPush`). İtme başarısızsa adım atlanır, klon bekler. Kutu kayarken (`isMoving`, 0,125 sn) `TryPush` false döner.
- `PushableBox.IsBlocked` yalnız Wall katmanına bakar. Aktörler Wall değildir; kapalı kapı, sabit boşluk, kenar duvarı ve çukur engelleyicisi Wall'dur. Kutu çukura, kapalı kapıya ve tahta dışına itilemez (kenar duvarı varsa).
- `PressurePlate` yalnız `IActorTag` sayar; kutu plakaya basmaz. Kapı açılınca collider hemen kapanır (`SlidingDoor`).

Değişen **[niyet]** (gameplay-engineer, paralel):

- Kutu karoyu çatlatmaz ve **artık ayakta tutmaz** (`HasBoxOnTile` ile sayım yenileme kalkar).
- Karo kutu üstündeyken çökerse kutu çukura düşer, tur boyunca oyun dışıdır. Çukur çukur kalır, köprü olmaz. Kutu tur başında yerine döner.

## Düzen (5×7; üst kat yalnız z = 3'te)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z). Tahta x = −3…1, z = −3…3.

```
 z\x  -3   -2   -1    0    1
  3    ~    ~    E^   b    U       ← üst kat (y 1,6); b = köprü boşluğu (zemin hücresi)
  2    ~    ~    ~    .    R↑
  1    ~    ~    ~   [c]   ~
  0    .    .    .    X    p
 -1    .    ~    ~    K    ~
 -2    .    ~    ~    .    ~
 -3    .    .    .    S    ~
```

- `S` başlangıç (0,-3). `K` kutu (0,-1). `X` çöken karo (0,0), tek çöken karo, iki yolun kesiştiği yer.
- `p` turkuaz plaka (1,0): `X`'in doğusunda çıkmaz hücre. `[c]` turkuaz kapı (0,1): `X`'in kuzeyi. Plaka ve kapı yan yana, renkleri eşleşir.
- Kutu sütunu x = 0: (0,-2) bekleme yeri, `K`, `X`, `[c]`, (0,2), `b` (0,3). İki yanı boşluktur; kutu yalnız kuzey–güney itilir.
- Klon (ve tur 1) yolu, batı döngüsü: (-1,-3) → (-3,-3) → (-3,0) → (-1,0) → `X` → `p`.
- `R↑` rampa (1,2), W (+Z) yönünde (1,3)'e çıkar. `U` üst döşeme (1,3). `E^` çıkış (-1,3), üst katta, yeşil. `U` ve `E^` altında destek duvarı. `b` (0,3) üst döşemesiz zemin hücresi; kutu buraya itilince üstü yürünür (L7'deki (2,1)).
- `~` sabit boşluk (Wall engelleyicisi). Her boşluk ve tahta kenarı hücresinde `InvisibleWall` (L13–15 kalıbı). **(2,0) ve (0,4) kenar duvarları şart**: biri kutuyu plakada durdurur (erken itme), öbürü `b`'deki kutuyu tahtada tutar.
- Kısayol yok: `p` yalnız `X`'ten, kuzey bölge yalnız `[c]`'den girilir ((±1,1), (-1,2) boşluk). Kutunun karşıya tek yolu `X`'tir.

## Ayarlar

- `LevelConfig_15`: `levelIndex: 15`, `maxTurns: 2` (1 klon), `nextSceneName: MainMenu` **[kod, mevcut asset]**. `LevelConfig_14.nextSceneName: Level_15`, `nextSceneIndex: 16` **[kod]**.
- `turnDuration: 75` (bölüm geneli, yalnız 1. turda sıfırlanır). Çözüm ~8 sn oynanış; 3–5 deneme payı.
- Par rehberi ~12 sn **[niyet]**. Kodda par yok.
- İkinci klon yok: kapıyı tek plaka açar, kutuyu son tur iter. İkinci kayıt yalnız kutuyu yanlış zamanda iten bir klon ekleyebilir.
- Kamera 45°/−45°/0. 5×7 tahta: köşegen (5+7)/√2 ≈ 8,5 + 0,7 pay → `minimumWidth` ≈ 9,2; üst sıra yüksekliği için portrede üst kenar kontrol edilmeli. Kadraj merkezi (−1, 0) **[niyet]**.

## Çözüm

1. **Tur 1:** `A×3 W×3 D×4`. Batı döngüsünden `X`'i geç (arkanda çöker), plakada dur. Kapı açılır. CLONE.
2. **Tur 2:** `W` ile (0,-2)'ye, kutunun arkasına geç. Klon `X`'ten plakaya adım atınca `W` (kutu `X`'e), kapı açıkken hemen `W` (kutu kapıya, sen `X`'e, karo seninle ayakta). Sonra `W×2`: kutu (0,2) ve `b`'ye, sen (0,2)'ye. `D` rampa, `W` üst kat, `A×2` kutunun üstünden çıkışa.

Test (`LevelFifteenTests` biçimi; nesne adları sahneye göre **[niyet]**):

```csharp
// Tur 1
yield return Move(Key.A, 3);
yield return Move(Key.W, 3);
yield return Move(Key.D, 4);
AssertCell(player, 1, 0);
Assert.That(cyanDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 2
yield return Move(Key.W);
AssertCell(player, 0, -2);
float deadline = Time.realtimeSinceStartup + 5f;            // klon plakada (~2,64 sn)
while (!At(GameObject.Find("Clone_1"), 1, 0) && Time.realtimeSinceStartup < deadline)
    yield return null;
Assert.That(cyanDoor.enabled, Is.False);
yield return Move(Key.W);                                   // kutu X'te (çatlak, sayım sürüyor)
AssertCell(box, 0, 0);
yield return Move(Key.W);                                   // kutu kapıda, oyuncu X'te
AssertCell(box, 0, 1);
AssertCell(player, 0, 0);
yield return Move(Key.W, 2);
AssertCell(box, 0, 3);
AssertCell(player, 0, 2);
yield return Move(Key.D);
yield return Move(Key.W);
AssertCell(player, 1, 3);
yield return Move(Key.A, 2);
// Level_15 → MainMenu
```

Yoklama yerine sabit bekleme: ilk `Move(W)`'den sonra `WaitForSeconds(2.5f)`, sonra `Move(W, 2)`.

### Elle zamanlama

Δ ≈ 0,255–0,27 sn (test adımı 0,24 + 2 kare). Klonun k. adımı (k−1)Δ'da. Klonun ilk 10 adımı eski L15'teki klon yoluyla birebir aynıdır; ölçüm sütunu oradan alınmıştır (Editor, saat `StartCloneTurn` dönüşünde).

| Olay | Hesap (Δ 0,27) | Eski ölçüm | Yeni sahne ölçümü |
|---|---|---|---|
| Klon `X`'e girer (adım 9) | 2,16 | 2,25 | 2,13 (tween sonu) |
| Klon `X`'ten plakaya çıkar (adım 10), sayım başlar | 2,43 | 2,51 | — |
| Plaka tetiklenir, kapı açılır (adım başı + ~0,06) | ~2,49 | ~2,57 | 2,35 |
| Klon tween'i biter, test `At(1,0)` görür | 2,56 | ~2,64 | 2,38 |
| Boş `X` çöker (sınır) | 3,43 | 3,51 | 3,29 |

- **1. itiş** (kutu `X`'e): Klonun `X` adımı kabul edildikten sonra olmalı. Daha önce olursa klon kutuyu iter (aşağıda). Üst sınır ≈ çökme − Δ (ikinci itişe yer kalsın).
- **2. itiş** (kutu kapıya, oyuncu `X`'e): Kapı açıkken ve çökmeden önce. Kapı açılmadan basılırsa yalnız çarpma olur, kayda girmez; tekrar basılabilir. Oyuncu `X`'e girince karo onunla ayakta kalır.
- **Test payı:** 1. itiş ~2,66, 2. itiş ~2,93, çökme 3,51 → ~0,58 sn. Yeni sahnede (Editor, 10 Aralık 2026, `TmpMeasureTimings` geçici testi): kapı 2,35, `At(1,0)` 2,38, çökme 3,29 → 1. itiş ~2,63, 2. itiş ~2,88, pay ~0,4 sn; testte sabit bekleme gerekmedi, yoklama yeterli. İnsan için pencere ~[2,25; 3,5], yaklaşık 1 sn.
- **Sonrası:** 3. itişte oyuncu `X`'ten (0,1)'e çıkar, `X` ~1 sn sonra düşer (zararsız, oyuncu kuzeyde). Kutu `b`'de ~3,5, rampa ~3,7, (1,3) ~4,0, kutu üstü (0,3) y 1,5 ~4,3, çıkış ~4,5. Kutu üstünden yürüme L7 yoluyla aynı **[kod: `CanWalkAcrossBox`, `GetFloorYAtTarget`, kutu `StandingY` = y + 1,0]**.

## Neden çözülebilir, yanlış denemeler neden başarısız

Kutu `X`'i ancak [klon `X`'e girdi, klon çıktıktan 1 sn sonra] aralığında geçebilir. Önce: kapı kapalı, kutu klonun yolunda. Sonra: karo çöker. Bu tek çözüm ailesidir.

- **Eski alışkanlık: kutuyu hemen it (erken).** Kutu sağlam `X`'e girer (kutu çatlatmaz). Kapı kapalı olduğu için ikinci itiş çarpar. Klon 2,16'da `X`'e adım atarken kutuyu doğuya, plakaya iter. 2,43'te kutuyu (2,0)'a itmeye çalışır; kenar duvarı yüzünden adım atlanır. Klon `X`'te engelli halkasıyla bekler. **Kutu plakada ama plaka yanmaz** (kutu basmaz), kapı kapalı kalır **[kod: `TryPush`, `IActorTag`]**. Gördüğü: "Kutum klonun yolundaydı."
  - Kutu tam klonun adımı sırasında kayıyorsa `TryPush` false döner, klon (-1,0)'da takılır. Sonuç yine kapalı kapı.
- **"Kutuyu karoya koyup kapıyı beklerim" (eski Takoz).** Kutu çatlak `X`'te durur, karo onu tutmaz. Klon çıktıktan 1 sn sonra karo çöker, **kutu çukura düşer** ve tur boyunca yoktur. Oyuncu (0,-1)'de çukura çarpar **[niyet: yeni kural]**. Kullanıcının istediği okuma tam olarak budur.
- **Geç: karo düştükten sonra it.** Kutu çukura itilemez, oyuncu (0,-2)'de çarpar, kutu (0,-1)'de kalır **[kod]**.
- **L13/L14 alışkanlığı: klonu izle ya da karoda bekle.** Oyuncu döngüden klonun arkasında `X`'e gelir, kapıdan geçer. Kutu güneyde kalır (oyuncu kutunun kuzeyindedir, onu yalnız güneye itebilir). Üst yolda `b` boştur: oyuncu (0,3)'te zemine düşer, çıkışa tırmanamaz **[kod: `GetFloorYAtTarget`]**. `X`'te durmak da işe yaramaz: oyuncu karodayken kutu karoya giremez, kutuyu itmek için güneye dönerse karo düşer (döngü ≥ 9 adım).
- **Tur 1'de kutuyu kaydetmek.** Kapı kapalı, kutu en fazla `X`'e gider. Oyuncu döngüden `X`'e adım atınca kutuyu plakaya iter, (2,0) duvarı yüzünden plakaya geçemez. Kayıt plakada bitmez, klon kapıyı açamaz.
- **Yanlış kayıt zamanı.** Tur 1 yavaş ya da beklemeli kaydedilirse pencere yalnız kayar; ders değişmez. Tur 1 kaydı `X`'ten plakaya gidip geri dönerse klon `X`'te biter, kapı kapanır.
- **Kısayol yok:** Bkz. düzen. Kutu `X`'i doğu–batı geçemez (sütun iki yandan boşluk). Klon kutuyu karşıya taşıyamaz (kayıtlı yolu doğuya döner, plaka çıkmazdır).
- **Geçerli varyant:** 1. itiş klon `X`'in üstündeyken (2,16–2,43) yapılır. Kutu ve klon kısa süre aynı hücrede görünür (aktörler Wall değil). Doğrudur ama fizik çakışması sahnede kontrol edilmeli (açık soru 3).

## Kenar durumları

- Oyuncu `X`'teyken klon `X`'e girer ya da çıkar: doluluk listesi ikisini ayrı sayar; karo son çıkandan 1 sn sonra düşer **[kod]**.
- Kutu kapı hücresindeyken kapı kapanmaz (klon plakada kalır).
- 2. itiş kapı açılmadan: çarpma, kayıt yok, oyuncu (0,-1)'de kalır; karo sayımı sürer. Yeniden basmak yeter.
- Oyuncu `b`'ye kutudan önce zeminden girer: çıkmaz hücre, geri döner. `b`'deki kutuyu kuzeye itmek (0,4) duvarına çarpar.
- Kutu düştükten sonra sayaç ya da Sıfırla ile yeni tur: kutu (0,-1)'e, `X` sağlam hâle, kapı kapalıya döner **[niyet: kutu için; karo/kapı [kod]]**.
- Soft-lock: çukur karşısında, `b`'de ya da kutusuz kuzeyde kalan oyuncu Sıfırla ile döner.

## Kabul ölçütleri

- Menüde 15. düğme Level_15'i açar. 14 → 15 → menü akışı çalışır.
- Klavye ve dokunmatik (kaydırma + ekrandaki CLONE) ile tam çözüm menüye döner.
- Erken itmede 4 sn sonra `Clone_1` (0,0), kutu (1,0), kapı kapalı, plaka sönük.
- Kutuyu `X`'e koyup beklemede kutu düşer, `X` çöker, oyuncu (0,-1)'de çarpar.
- Kutu çatlak karonun üstündeyken karo titrer ve geri sayar (kutu sayımı durdurmaz).
- Kamera 45°/−45°/0. 9:19,5 portrede ve 16:9 yatayda beş sütun, üst sıradaki çıkış ve rampa, plaka, kapı ve kutu güvenli alanda (~9,2–9,6 birim genişlik) **[niyet]**.
- Gri tonlamada: kutu, çatlak karo (çizgi + titreme), köprü boşluğu, rampa yönü şekilden okunur; düşen kutu animasyonla görülür, renk ya da sese dayanmaz.

### Test listesi (`LevelFifteenTests`, yeniden yazılır)

1. `MenuSelectionLoadsLevelFifteen`: `SelectFromMenu(15)`, oyuncu (0,-3), kutu (0,-1).
2. `KeyboardPushThroughTheWindow` / `TouchPushThroughTheWindow`: yukarıdaki dizi, sonunda `MainMenu`.
3. `PushingTheBoxEarlyLetsTheCloneShoveIt`: Tur 2 `W×3` hemen (ikinci ve üçüncü kapıya çarpar) → 4 sn sonra `Clone_1` (0,0), kutu (1,0), `cyanDoor.enabled` true.
4. `ACrackedTileDropsTheBox`: Tur 2 `W`, klon plakaya varınca `W` (kutu `X`'te), 1,2 sn bekle → `X` `Collapsed`, kutu oyun dışı (API gameplay-engineer'dan **[niyet]**), `W` → oyuncu (0,-1).
5. `PushingAfterTheTileFallsBumps`: Tur 2 `W`, 4 sn bekle, `W` → oyuncu (0,-2), kutu (0,-1).
6. `RecordingTheBoxFirstNeverReachesThePlate`: Tur 1 `W×2 S×2 A×3 W×3 D×4` → oyuncu (0,0), kutu (1,0), kapı kapalı.
7. Kutu–karo kuralının birim testleri (`CollapsingTileTests`) gameplay-engineer'ındır: kutu çatlatmaz, tutmaz, düşer, çukura itilemez, tur başında döner.

## Uygulama notları

**gameplay-engineer**
- `Assets/Scenes/Level_15.unity` bu düzene göre yeniden kurulur (eski 7×7 doğu kolu ve (2,-3) plakası kalkar). Parçalar L13 (çöken karo, boşluk/kenar duvarları) ve L7 (rampa, üst döşeme + destek, köprü, üst çıkış). `X` `LevelResetManager.allTiles`'ta, kutu `SyncBoxReferences` listesinde.
- Build: `Level_15` indeks **16** **[kod: `EditorBuildSettings`; MainMenu 0, L1–12, Tutorial 13, L13 14, L14 15]**. `LevelButton_15` → `OnLevelButtonPressed(16)`. Zincir L14 → L15 → MainMenu (configler hazır **[kod]**).
- Kenar duvarları (2,0) ve (0,4) dahil her kenar ve boşluk hücresinde `InvisibleWall`. `PushableBox` zemin kontrolü yapmaz.
- Plaka/kapı kimlikleri turkuaz kalıbıyla (`MechanicColorPalette.InferFromId`). Numara işareti ve sarı hedef çerçevesi yok.

**visual-artist:** Düşen kutu: karo parçalarıyla birlikte 0,25 sn'de aşağı batıp kaybolur; çukur sabit boşluklarla aynı kalır (köprü gibi görünmemeli). Çatlak karo kutunun altından da görünür: kenar çizgileri ve son 0,4 sn titreme kutunun çevresinde okunmalı. Rampa yönü portrede okunmalı.

## Riskler ve açık sorular

1. Zorluk "orta-zor"un alt ucunda olabilir: "kapı açılınca hemen iki kez it" de pencereye düşer. Daha zor istenirse kutu yoluna klonun ikinci kez kestiği bir karo eklenebilir (iki pencere, arada güvenli bekleme hücresi); tahta 6×8'e büyür.
2. Pencere ~1 sn; dokunmatik gecikme cihazda ölçülmedi (T7). İkinci itiş kapı açılmadan basılırsa zararsızdır; bu, telefonda "W'ye art arda bas" oynanışına izin verir.
3. Kutu klon `X`'teyken itilirse ikisi aynı hücrede olur. Fizikte itişme ya da titreme olmamalı; olursa ipucu "klon plakaya basınca it" der ve test zaten o anı kullanır.
4. Düşen kutunun API'si ve görünümü (devre dışı mı, çukur dibinde mi) gameplay-engineer'ın kararı; test 4 ona göre yazılır.
5. Kısa ipucu önerisi: **"Çatlak karo kutuyu taşımaz. Klon plakaya basınca kutuyu hemen karşıya it."**
