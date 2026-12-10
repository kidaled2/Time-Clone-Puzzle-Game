# Bölüm 14 — Sıralı Geçit (tasarım taslağı)

Durum: **onaylandı ve kuruldu** (`Assets/Scenes/Level_14.unity`, `LevelConfig_14`, `LevelFourteenTests`). Onayda alınan karar: kavşak `J` (0,-1) **normal zemindir**; yalnız üç köprü karosu `C` çöker. İşaretler: **[kod]** = depodaki kodda doğrulandı (10 Aralık 2026, `6add062`), **[niyet]** = tasarım kararı, uygulanınca doğrulanacak.

## Amaç

Bölüm 13'ün "klonla birlikte geç" fikrini iki klon ve iç içe kapıyla birleştirir. Yeni mekanik yoktur.

- Kayıt sırası zorunludur. Turkuaz plaka (köprünün ötesinde), mor plakaya giden cebin kapısını açar. Önce mor plaka kaydedilemez (Bölüm 3'teki iç içe kapı).
- Kavşak `J` normal zemindir (onay kararı). Tur 2 bu yüzden zamanlamasızdır: oyuncu cebin girişinde turkuaz kapıyı bekleyebilir.
- Son turda çıkış kapısını ikinci klon açar, köprüyü ise yalnız ilk klon geçer. Oyuncu kapıyı açacak klonu değil, köprüyü geçen klonu izlemelidir. "Kapı açılsın, sonra giderim" alışkanlığı tur 3'te cezalandırılır.

Ön koşullar: 1–3 (plaka, kapı, iç içe kapı), 8 (iki klon), 13 (çöken karo). Kutu, rampa ve rezonans kilidi yoktur.

## Kural özeti (Bölüm 13'te kurulan, değişmedi) [kod]

`CollapsingTile.cs`, `CloneController.cs`, `PlayerMovementController.cs`, `LevelResetManager.cs`:

- Kabul edilen adım karoyu **çatlatır**. Doluluk mantıksaldır (`NotifyActorStep`, adım kabulünde çağrılır). Son aktör çıkınca `collapseDelay = 1,0 sn` (`Time.time`) sonra karo çöker. Üzerinde aktör olan karo düşmez. Yeniden giriş sayımı iptal eder.
- Çöken karo Wall katmanında engelleyici açar. Oyuncunun adımı reddedilir ve kayda girmez (`OnMoveConfirmed` çağrılmaz). Klon adımı atlanır, `IsOneStepAway` yüzünden klon turun geri kalanında kenarda bekler.
- Tur başında plakalar, kapılar, kutular ve karolar sıfırlanır. Karolar klonlar yok edilip oyuncu ışınlandıktan sonra sıfırlanır.
- Aktörler birbirini engellemez. Çıkışı yalnız `ActorId == "Player"` tetikler (`LevelExit`).
- Klon adımı 0,125 sn sürer (`moveSpeed 8`). 1. turda kayıt ilk kabul edilen adımda başlar (`t = 0`), sonraki turlarda tur başında başlar.

## Düzen (7×7, yalnız zemin, y = 0,5)

W = +Z, S = −Z, A = −X, D = +X. Hücreler (x, z).

```
 z\x  -3   -2   -1    0    1    2    3
  3    .    .    .    .    .   [m]   E
  2    .    ~    ~    C    ~    ~    ~
  1    .    ~    ~    C    ~    ~    ~
  0    pc   ~    ~    C    ~    ~    ~
 -1    ~    ~    ~    J    .   [c]   pm
 -2    ~    ~    ~    .    ~    ~    ~
 -3    ~    ~    ~    S    ~    ~    ~
```

- `S` başlangıç (0,-3). `E` çıkış (3,3), yeşil.
- `J` (0,-1): normal zemin kavşak. Kuzeye köprü, doğuya cep. `C` (0,0), (0,1), (0,2): çöken köprü (`CollapsingTile` prefab'ı).
- `pc` turkuaz plaka (-3,0): batı kolunun ucu. `[c]` turkuaz kapı (2,-1): cebin girişi.
- `pm` mor plaka (3,-1): cebin ucu. `[m]` mor kapı (2,3): çıkışın tek komşusu.
- `.` zemin: (0,-2); (1,-1); kuzey koridor z=3, x=-3…1; batı kolu x=-3, z=0…2.
- `~` sabit boşluk (L13 ile aynı görünüm, Wall engelleyicisi). Tahta kenarında görünmez duvar.
- Kısayol yok: `pc` yalnız köprü ve kuzey koridordan, `pm` yalnız `J` ve turkuaz kapıdan, `E` yalnız mor kapıdan erişilir.

## Ayarlar

- `LevelConfig_14`: `levelIndex: 14`, `maxTurns: 3` (2 klon), `nextSceneName: Level_15`. `LevelConfig_13.nextSceneName` → `Level_14`. **[niyet]**
- `turnDuration: 75`. Sayaç bölüm genelidir ve yalnız 1. turda sıfırlanır **[kod]** (`StartTurn`). Beklenen çözüm ~12 sn oynanış ve iki geçiş sürer. Üç tur ve birkaç başarısız deneme için pay bırakılır.
- Par rehberi ~15 sn **[niyet]**. Kodda par yok, yalnız en iyi süre var **[kod]**.
- İki klon şarttır (3 rol: turkuaz plaka, mor plaka, çıkan oyuncu). Üçüncü klon verilmez.
- Kamera 45°/−45°/0. `OrthographicBoardFraming.minimumWidth` 10,6, L13 ile aynı tahta boyu **[niyet]**.

## Çözüm

1. **Tur 1:** `W×6 A×3 S×3`. Köprüyü geç, batı kolundan turkuaz plakaya in. Köprü arkanda çöker. CLONE.
2. **Tur 2:** `W×2 D` ile (1,-1)'e git (acele yok, `J` düşmez). Klon 1 plakaya varınca turkuaz kapı açılır. Sonra `D×2` ile mor plakada dur. CLONE.
3. **Tur 3:** Hemen `W×6`. Klon 1'in arkasından köprüyü geç. `D` ile (1,3)'te mor kapıyı bekle. Klon 2 mor plakaya varınca `D×2` ile çık.

Test (`LevelThirteenTests` biçimi; kapı adları sahneye göre **[niyet]**):

```csharp
// Tur 1
yield return Move(Key.W, 6);
yield return Move(Key.A, 3);
yield return Move(Key.S, 3);
AssertCell(player, -3, 0);
Assert.That(cyanDoor.enabled, Is.False);
yield return StartCloneTurn();
// Tur 2
yield return new WaitForSeconds(0.3f);
yield return Move(Key.W, 2);
yield return Move(Key.D);
AssertCell(player, 1, -1);
yield return WaitUntilOpen(cyanDoor, 5f);   // ~3,0 sn
yield return new WaitForSeconds(0.15f);
yield return Move(Key.D, 2);
AssertCell(player, 3, -1);
yield return StartCloneTurn();
// Tur 3
yield return new WaitForSeconds(0.3f);
yield return Move(Key.W, 6);
yield return Move(Key.D);
AssertCell(player, 1, 3);
yield return WaitUntilOpen(magentaDoor, 5f); // ~3,5 sn
yield return Move(Key.D, 2);
// Level_14 → Level_15
```

`WaitUntilOpen`, L13'teki `exitGate.enabled` yoklamasıyla aynı şekilde kapı collider'ı kapanana kadar bekler. Tur 2'de kapı açıldıktan sonra 0,15 sn beklenir; klon 2'nin `D` adımı kapının açılışıyla aynı kareye düşmesin.

### Elle zamanlama

Test adım aralığı Δ = 0,24 sn + 2 kare ≈ 0,245–0,28 sn (hesaplarda 0,27). Tur, R/CLONE'dan ~0,42 sn sonra başlar (0,3 + 1 kare + 0,1). `StartCloneTurn` tur başladıktan ~0,03 sn sonra döner **[kod]**. Ek 0,3 sn ile oyuncunun ilk adımı L ≈ 0,33'te olur. Klon 1'in k. adımı (k−1)Δ'dadır.

- **Klon 1 (tur 2 ve 3):** (0,-2) 0 · `J` 0,27 · (0,0) 0,54 · (0,1) 0,81 · (0,2) 1,08 · (0,3) 1,35 · … · `pc` 2,97 → turkuaz kapı ~3,03.
- **Tur 2 kaydı:** (0,-2) 0,33 · `J` 0,60 · (1,-1) 0,87. `J` normal zemin olduğu için bu adımlar zamanlamasızdır. Kapı ~3,03'te açılır, D ~3,2'de kapı hücresine, D ~3,45'te `pm`'ye.
- **Tur 3:** Klon 2 aynı zamanları tekrarlar, mor kapı ~3,48'de açılır. Oyuncu: `J` 0,60, (0,0) 0,87 (klon 1 0,81'de çıktı), (0,1) 1,14 (1,08), (0,2) 1,41 (1,35). Her karoya klon 1 çıktıktan ~0,06 sn sonra girer (sınır 1,0). (0,3) 1,68, (1,3) 1,95. Mor kapıyı ~1,5 sn bekler, sonra çıkar.
- **Pay:** Takip eden oyuncunun payı her karoda `Δ + 1 − L` kadardır. İnsan için klon 1'den sonra ~1,2 sn içinde iki adım atmak yeter; L13 ile aynı sınırdır.
- **Ölçülen (Editor, test girdisi, tur başından ~0,03 sn sonra başlayan saat):** turkuaz kapı 2,82–2,84; köprünün son karosu (0,2) 2,25'te düşer; mor kapı 3,32; tur 2'de oyuncu plakada 3,50. Hesap Δ'yı biraz büyük almış (ölçülen ≈ 0,255); sıra ve paylar değişmez.

## Neden çözülebilir, yanlış denemeler neden başarısız

- **Önce mor plaka:** Turkuaz kapı kapalıdır. Oyuncu (1,-1)'de çarpar. Ders: önce kapıyı açan plaka.
- **Tur 2'de "kapı açılsın, sonra giderim":** `J` normal zemin olduğundan bu artık geçerli bir oynayıştır (onay kararı).
- **Tur 2'de L13 alışkanlığı, klonla kuzeye gitmek:** Kuzeyde mor kapı kapalıdır, mor plakayı kimse tutmaz. Bu kayıt klonlanırsa 3. turda çıkış açılamaz → Sıfırla.
- **Tur 3'te mor kapıyı beklemek:** Mor kapı ~3,3'te açılır, köprünün son karosu (0,2) ~2,25'te düşer (klon 1 ~1,25'te ayrılır). Oyuncu `J` (0,-1)'de çöken (0,0)'a çarpar ve orada kalır. Bu en olası yanlıştır ve tam olarak öğretilmek istenen andır.
- **Tur 3'te klon 2'yi izleyip cebe girmek:** Klon 2 köprüyü kullanmaz. Oyuncu cepte kalır, kuzeye köprü çökmüş olur.
- **Kısayol yok:** Bkz. düzen. Aktörler birbirini itmez ve taşımaz **[kod]**. İki turla çözüm yoktur: oyuncu aynı anda mor plakada durup çıkamaz.
- **Soft-lock:** Köprü düşünce güneyde ya da cepte kalan oyuncu ekrandaki Sıfırla ile ya da sayaçla döner. L13 ile aynı sınıftır.

## Kabul ölçütleri

- Menüde 14. düğme Level_14'ü açar. 13 → 14 → 15 akışı çalışır.
- Klavye ve dokunmatik (kaydırma + ekrandaki CLONE) ile tam çözüm Level_15'e geçer.
- Önce mor plakayı kaydetmeye çalışan oyuncu (1,-1)'de kalır. Tur 3'te mor kapıyı bekleyen oyuncu (0,-1)'de kalır.
- Kamera 45°/−45°/0. 9:19,5 portrede ve 16:9 yatayda yedi sütun, iki plaka, iki kapı, çıkış ve üç çöken karo güvenli alanda görünür. Dünya kadrajı ~10,6 birim genişlik (7×7 köşegeni 9,9 + 0,7 pay), L13 ile aynıdır **[niyet]**.
- Gri tonlamada iki kapı–plaka çifti renk dışında konumuyla da ayrılır (biri batı kolunda, biri cepte). Çöken karolar şekliyle okunur.

### Test listesi (`LevelFourteenTests`)

1. `MenuSelectionLoadsLevelFourteen` (`SelectFromMenu(14)`, oyuncu (0,-3)).
2. `KeyboardCrossWithTheFirstClone` / `TouchCrossWithTheFirstClone`: yukarıdaki dizi, sonunda `Level_15`.
3. `RecordingThePocketFirstHitsTheCyanDoor`: Tur 1 `W×2 D×3` → oyuncu (1,-1), turkuaz kapı kapalı.
4. `WaitingForTheMagentaDoorLosesTheBridge`: Tur 1–2 doğru. Tur 3'te mor kapıyı yokla, `W×6` → oyuncu (0,-1).
5. `LevelThirteenTests`: L13 sonrası beklenen sahne `MainMenu` yerine `Level_14` olmalı (mevcut test değişir).

## Uygulama notları

**gameplay-engineer**
- Sahne `Assets/Scenes/Level_14.unity`, L13 sahnesinden türetildi. Yeni kod yok. `CollapsingTile` prefab'ı üç köprü hücresinde, hepsi `LevelResetManager.allTiles` listesinde. Kapılar `CyanDoor` (2,-1) ve `MagentaDoor` (2,3), plakalar `CyanPlate` (`Plate_1`) ve `MagentaPlate` (`Plate_2`).
- Plaka kimlikleri renk türetir (`MechanicColorPalette.InferFromId`) **[kod]**. Turkuaz ve mor için mevcut kimlik kalıbı kullanılmalı. Numara işareti ve sarı hedef çerçevesi yok.
- Build: `Level_14` indeks **15** (L13 = 14, Tutorial = 13 **[kod]** `EditorBuildSettings`). `LevelButton_14`, `OnLevelButtonPressed(15)` çağırmalı; menü build indeksiyle yükler **[kod]**.
- Menü: L13 5. satırın ilk düğmesidir (TASKS). 14 ve 15 aynı satırın 2. ve 3. düğmeleri olur **[niyet]**. L13 düğmesi Geri'ye 6 px uzaklıkta; satır genişlerse çakışma kontrol edilmeli.

**visual-artist:** Yeni görsel yok. Kavşak `J` normal zemin karosudur.

## Riskler ve açık sorular

1. Düzen L13'e çok benziyor (aynı dikey köprü). Ayna simetri ve cep yeterli fark mı, yoksa köprü yatay mı çizilsin?
2. Karar verildi: `J` normal zemin; tur 2 düz kapı beklemesidir.
3. Yavaş dokunmatik oyuncu: Tur başından ~1,2 sn içinde iki adım atmak gerekir (L13 ile aynı). Cihazda ölçülmedi (T7).
4. Bölüme özel kısa ipucu altyapısı hâlâ doğrulanmadı (L13 açık sorusu 4). Öneri: **"Köprüyü onu geçen klonla geç, kapıyı karşıda bekle."**
