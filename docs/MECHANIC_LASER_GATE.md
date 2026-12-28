# Mekanik M3 — Işın hattı (Laser Gate)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T14). Bölümler: [LEVEL_22](LEVEL_22.md), [LEVEL_23](LEVEL_23.md). İşaretler: **[kod]** = depoda doğrulandı (10 Aralık 2026, `6920816` + çalışma ağacı), **[niyet]** = tasarım kararı, uygulanınca doğrulanacak.

## Özet

Bir yayıcıdan çıkan düz ışın, bir sıra ya da sütun boyunca alıcıya gider. Işın hattındaki hücrelerden birinde **herhangi bir şey** (oyuncu, klon ya da **kutu**) durduğu sürece ışın kesiktir ve bağlı kapı açıktır. Işın yeniden tamamlanınca kapı **hemen** kapanır. Kapı hücresinde biri ya da bir kutu varsa kapı bekler, kimse ezilmez.

Plakadan farkı: kutu da sayılır. Bu yüzden kutu, oyuncunun bir klon harcamadan bıraktığı kalıcı bir tutucu olur. Ama kutu katıdır ve yolu tıkar, klon ise tıkamaz. "Işını kim tutacak" sorusu buradan doğar.

## Kural [niyet]

1. **Parçalar:** `LaserGate` bileşeni yayıcı direğin üstündedir. `receiver` alanı alıcı direği gösterir. İki direk de Wall katmanında katı hücrelerdir. Işın hücreleri, yayıcı ile alıcı **arasındaki** hücrelerdir (iki uç hariç). Awake'te hesaplanır, `x` ya da `z` eşit değilse `Debug.LogError` verilir. En fazla 8 hücre olur. Direkler tahtanın içinde ya da kenar sırasında (rim) durabilir.
2. **Işın yolu sabittir:** Işın hücrelerinde duvar, kapı, rampa, plaka, anahtar, ped ya da çıkış olmaz. Bu, tasarım kuralıdır ve Awake'te uyarıyla denetlenir. Dinamik engel yoktur. Kapı açılıp kapanınca ışın yolu değişmez. Çöken karo ışın hücresinde olabilir (L26). Karo çökünce ışın boşluğun üstünden geçmeye devam eder.
3. **Aktör kesmesi mantıksaldır:** `LaserGate.NotifyActorStep(actor, from, to)`, `TimedSwitch.NotifyActorStep` çağrısının hemen yanına eklenir:
   - `PlayerMovementController.HandleMoveInput`, `OnMoveConfirmed`'dan önce **[kod: :274–276]**.
   - `CloneController.ReplayCoroutine`, adım kabulünde **[kod: :258–259]**.
   - Önce giriş, sonra çıkış işlenir (`CollapsingTile` sırası **[kod]**). Hat üstünde hücreden hücreye yürüyen aktör hiç "boş" an üretmez.
   - Yalnız zemin katı sayılır (`y < 1,2`, `CollapsingTile.GroundFloorMaxY` **[kod]**). Kutunun üstünde duran aktör sayılmaz, kutunun kendisi zaten keser.
   - Reddedilen adım (duvar, kapalı kapı, itilemeyen kutu) bildirilmez **[kod: iki yol da `NotifyActorStep`'ten önce döner]**. Oyuncunun reddedilen adımı kayda da girmez **[kod]**.
   - Kesme, adımın **kabul edildiği** anda başlar, aktörün görüntüsü hücreye varmadan 0,125 sn önce. Bu, kutunun `LogicalPosition` kuralıyla aynıdır **[kod: PushableBox.TryPush]**.
4. **Kutu kesmesi:** Her karede ışın hücreleri için `PushableBox.IsBoxAt(x, z, 1.2f)` sorulur **[kod: var, ayırmasız, düşmüş kutuyu saymaz]**. En fazla 8 hücre × birkaç kutu, ayırma yoktur.
   - Kutu, itme kabul edildiği karede keser (`logicalPosition` hedeftir **[kod]**).
   - Kutu hat boyunca itilirse kesme sürer.
   - **Düşen kutu keser mi:** Hayır. `HasFallen` olan kutu `IsBoxAt`'te sayılmaz **[kod]**. Düşüş anında ışın geri gelir.
   - Işınlanan kutu (M2) varış hücresinde sayılır, çünkü `logicalPosition = B` olur **[niyet: MECHANIC_TELEPORTER]**.
5. **Çoklu kesici:** Işın, hattaki aktör sayısı > 0 **ya da** hatta en az bir kutu varken kesiktir. Biri ayrılınca diğeri tutmaya devam eder.
6. **Kapı açılışı:** `LaserGate.Update` içinde `kesik && !kapıAçık` ise `pairedDoor.Open()` çağrılır. Bir karelik gecikme vardır. Testler açılıştan sonra 0,15 sn bekler (L14 deseni **[kod]**).
7. **Kapı kapanışı (karar: gecikmesiz):** `Update`'te şu koşulların hepsi sağlanınca `pairedDoor.Close()` çağrılır:
   - ışın kesik değil
   - kapı hücresinde mantıksal aktör yok (aynı `NotifyActorStep` ile tutulur, `TimedSwitch` deseni **[kod]**)
   - kapı hücresinde kutu yok (`IsBoxAt`)
   - son aktörün kapı hücresinden çıkış adımının kabulünden bu yana en az **0,15 sn** geçmiş (çarpıştırıcı aktörün üstünde açılmasın diye, `TimedSwitch.DoorClearDelay` **[kod]**)

   **Neden ışın tamamlanınca beklemeden:** `TimedSwitch` gibi 0,15 sn'lik "ışın boş" gecikmesi olsaydı, ışından inip iki adımda kapıya koşan oyuncu kapıyı yakalayabilirdi (ikinci adım ~0,13 sn'de kabul edilir). Gecikmesiz kapanışta oyuncu ışından indiği an kapı kapanır. Plaka da aynı biçimde hemen kapanır **[kod: PressurePlate.EvaluateState]**.
8. **Komşuluk kuralı (tasarım):** Kapı hücresi, hiçbir ışın hücresine 4-komşu olamaz. Komşu olursa aktör ışından kapıya tek adımda geçer. Adım kabul anında kapı açıktır, kapı hücresinde doluluk başlar ve kapı onu bekler. Böylece tek başına geçiş açılır. Çapraz komşuluk serbesttir.
9. **Klonla etkileşim:** Klon kayıttaki adımı kayıttaki zamanda atar **[kod]**. Bu yüzden kesme zamanı her turda aynıdır (±1 kare).
   - Tekrarını ışın hattında bitiren klon ışını tur boyunca keser. Bu, plakada biten klonla aynıdır.
   - Hattan geçen klon ışını yalnız geçerken keser.
   - Bloklanan klon adımı kesmez (3. madde).
   - Klon kutu iterse kutu her turda aynı anda aynı yere gider (kutular tur başında sıfırlanır **[kod: ResetBox]**).
10. **Renk ve eşleme:** `gateId` sonekinden renk alınır (`_1` cyan, `_2` magenta, `_3` amber; `MechanicColorPalette.InferFromId` **[kod]**). Awake'te `pairedDoor.SetVariant(colorVariant)` çağrılır (`PressurePlate` deseni **[kod]**). Bir ışın tek kapı açar. Bir bölümde en fazla 2 ışın olur. Işınlar kesişmez (L29 için açık soru).
11. **Tur başı:** `LaserGate.ResetAll()`, `LevelResetManager.ResetAndStartNextTurn` içinde `TimedSwitch.ResetAll()` satırının yanına eklenir **[kod: :266]**. Kutular daha önce `ResetBox` ile başlangıca döner, klonlar yok edilir, oyuncu ışınlanır **[kod]**. Sonuç: aktör ve kapı doluluğu boş, `State = Intact`, kapı `ResetDoor`. Sonraki ilk `Update` kutuları yeniden değerlendirir. Tasarım kuralı: hiçbir kutu ve başlangıç noktası ışın hattında başlamaz. TIME'S UP sahneyi yeniden yükler **[kod]**.

## Bileşen sözleşmesi [niyet]

`Assets/Scripts/Mechanics/LaserGate.cs` (global namespace, `TimedSwitch` gibi):

```
[SerializeField] string gateId = "Gate_1";
[SerializeField] MechanicColorVariant colorVariant; [SerializeField] bool deriveVariantFromId = true;
[SerializeField] Transform receiver;          // yayıcı = bu nesne
[SerializeField] SlidingDoor pairedDoor;
const float DoorClearDelay = 0.15f, GroundFloorMaxY = 1.2f; const int MaxBeamCells = 8;

public enum GateState { Intact, Cut, Holding }   // Holding = ışın tam, kapı hücresi dolu ya da 0,15 sn bekleniyor
public GateState State; public bool IsCut; public int BeamCellCount; public Vector2Int GetBeamCell(int i);
public int FirstCutIndex;      // yayıcıya en yakın dolu hücre, yoksa −1 (görsel için)
public int ActorCutterCount; public Vector2Int DoorCell; public int DoorOccupantCount;
public static void NotifyActorStep(UnityEngine.Object actor, Vector3 from, Vector3 to);
public static void ResetAll(); public void ResetGate();
public event System.Action<LaserGate> StateChanged;   // görsel için, karede en fazla bir kez
```

- Statik `List<LaserGate> ActiveGates` (kapasite 8). Hücreler `Vector2Int[MaxBeamCells]` olarak tutulur. Aktör doluluğu iki paralel dizide tutulur: aktör anahtarı ve hücre indeksi (en fazla 4 aktör). `FirstCutIndex`, aktör hücreleri ve kutu sorgusundan karede bir kez hesaplanır. Adım başına ayırma ya da sahne araması yapılmaz.
- Kapı, mevcut `SlidingDoor`'dur (Wall katmanı, kapalıyken collider açık **[kod]**). Testler kapıyı `GetComponent<Collider>().enabled` ile okur.
- Teleporter (M2) yolu eklenirse `to` olarak varış konumu (`finalPos`) verilir. M2 notundaki çağrı sırası korunur.

## Görsel durumlar [niyet] (visual-artist: `Assets/Editor/LaserGateArtBuilder.cs` + `LaserGateVisual.cs`)

Renk mevcut aileden gelir (cyan/magenta/amber), yeni renk yok. Her durum **uzunluk, şekil ve hareketle** de okunur:

| Durum | Yayıcı | Işın | Alıcı | Kapı |
|---|---|---|---|---|
| **Intact** | Alçak direk (~0,5 × 0,8), önünde yuvarlak mercek, sabit ışık. | Merceğin yüksekliğinde (~0,35) ince parlak çekirdek (≥ 0,08 birim) ve yumuşak hale. Çekirdekte yayıcıdan alıcıya kayan kısa çizgiler yönü gösterir. | Mercek ışını alır ve sabit yanar. Tepesindeki 4 dişli taç **boş** (sönük çerçeve). | Kapalı panel **[kod]**. Kapının üst kenarında yatay ince bir "ışın çubuğu" kabartması durur: ucunda nokta olan çizgi. Bu, ışın kapısını plaka kapısından **şekliyle** ayırır. |
| **Cut** | Aynı. | Işın, yayıcıya en yakın kesicinin hücresinin yayıcı tarafındaki kenarında biter (`FirstCutIndex`). O noktada sürekli küçük bir **kıvılcım** saçılır. Kalan kısım çizilmez. | Mercek **söner**. Taçtaki 4 diş yanar ve yavaşça yukarı aşağı nabız atar ("tetiklendi"). | Açılır **[kod]**. Üst kenar çubuğu kapının iki yanına ayrılmış iki parça olarak yanar. |
| **Holding** | Aynı. | Işın tam. | Mercek yanar, taç dişleri yanıp söner. | Açık kalır. Çerçeve yavaş nabız atar ("içeride biri var"). 0,15 sn sonra normal kapanma **[kod: slideDuration 0,4]**. |
| **Geçiş** | — | Kesilince ışın 0,05 sn'de kısalır, tamamlanınca 0,1 sn'de uzar. | Taç 0,15 sn'de yükselir ya da iner. | Mevcut ses ve VFX (`PlayDoorOpen` **[kod]**). |

- Renksiz okuma: kısa ışın + kıvılcım = kesik. Uzun ışın + yanan mercek = sağlam. Kapı ile eşleme, kesildiği karede birlikte hareket etmeleriyle ve üst kenar çubuğunun şekliyle görülür.
- Kutu ve aktör ışını görsel olarak da keser: ışın kutunun ya da aktörün yayıcı tarafındaki yüzeyinde biter.
- Telefon: 1080×2340 portrede `minimumWidth` ~10 birimde birim başına ~108 px düşer. 0,08 birimlik çekirdek ~8,6 px olur (≥ 6 px hedefi, QA ölçer). Kare başına ayırma yapılmaz. Işın tek bir ölçeklenen quad ya da `LineRenderer`'dır, `MaterialPropertyBlock` ile sürülür.
- Numara işareti ve sarı hedef çerçevesi kullanılmaz. Ses gerekmez.
- **Kısa ipucu (İngilizce):** "Anything in a beam cuts it — even a box. A cut beam opens its door."

## Testler: `LaserGateTests` (Level_22 ve Level_23, `CampaignInputTestFixture`) [niyet]

L22 koordinatları ([LEVEL_22](LEVEL_22.md)): S (−3,−2), kutu K (1,−2), cyan ışın hücreleri (2,−2), (2,−1), `CyanDoor` (−2,0). Durum reflection ile okunur: `IsCut`, `State`, `FirstCutIndex`. Kapı: collider. Yardımcılar `LaserGateTestUtil` içindedir. `WaitUntilOpen`, `TimedSwitchTestUtil`'den kullanılır **[kod]**.

| # | Test | Adımlar | Beklenen |
|---|---|---|---|
| 1 | `PlayerOnBeamCutsIt` | L22 tur 1: `W`, `D×5` → (2,−1) | `IsCut`, `FirstCutIndex` = (2,−1) hücresi, kapı collider'ı kapalı (≤ 2 kare). |
| 2 | `DoorClosesAtOnceWhenClear` | 1'in devamı: `A` → (1,−1) | Adım kabulünden ≤ 2 kare sonra `IsCut == false`, collider açık. |
| 3 | `CloneCutsLikeThePlayer` | Tur 1: `W`, `D×5`. CLONE. Tur 2'de bekle. | Kapı klonun hatta girdiği kabulde (~5Δ ≈ 1,35 sn ±1 kare) açılır, 5 sn boyunca açık kalır. |
| 4 | `BoxCutsAndHoldsPermanently` | Tur 1: `D×3`, `D` (iter) | Kutunun `LogicalPosition`'ı (2,−2). Kapı ≤ 2 karede açılır. Oyuncu `W`, `A×3` ile uzaklaşır, 3 sn sonra kapı hâlâ açık. |
| 5 | `SecondCutterKeepsItCut` | 4'ün devamı: `D×3` → (1,−1), `D` → (2,−1), `A` | Her karede yoklanır, kapı hiç kapanmaz. `FirstCutIndex` kutunun hücresidir. |
| 6 | `FallenBoxStopsCutting` | 4'ün devamı: reflection ile `PushableBox.DropBoxesAt(2, −2, 1.2f)` **[kod: public static]** | `HasFallen`, ≤ 2 karede `IsCut == false`, collider açık. Kalıcı çöken karo örneği L26'da gelir. |
| 7 | `DoorWaitsForOccupant` | Tur 1: `W`, `D×5`, 2,5 sn bekle, `A`. CLONE. Tur 2: `W`, `D` → (−2,−1), açılışı bekle, +0,15 sn, `W` → kapı (−2,0). Klonun inişini bekle (~4,1 sn). | Işın tam, ama `State == Holding`, collider kapalı, 1 sn sonra da öyle. `W` ile çık: 0,05 sn'de hâlâ açık, 0,4 sn'de kapalı. |
| 8 | `TurnResetClearsTheGate` | Tur 1: `D×3`, `D` (iter), hemen CLONE | Tur 2 başında `IsCut == false`, kutu (1,−2)'de, collider açık. Klonun itişinde (~0,81 sn) açılır. |
| 9 | `BeamAndBlockedPushAreIndependent` | L23 yanlış deneme 1 (tıkaç) | Kutu (−1,0)'da, cyan kapı açık, amber kapı kapalı. Oyuncunun `W` itişi reddedilir, kayda girmez. İki ışın birbirini etkilemez. |

## Paylaşılan kod değişiklikleri (V3 gerektirir)

- `PlayerMovementController`, `CloneController`: birer satır `LaserGate.NotifyActorStep(...)`.
- `LevelResetManager`: `LaserGate.ResetAll()`.
- `PushableBox`: değişiklik yok, `IsBoxAt` ve `DropBoxesAt` zaten var **[kod]**.
- `LevelTwentyOneTests.Solve`: beklenen sahne `MainMenu` yerine `Level_22`.

## Riskler

1. **Kutu itme yarışı:** Son turda oyuncu, klonun kayıtlı kutu itişini aynı anda (≤ 0,125 sn) tekrarlarsa kutu hâlâ kayarken ikinci itme reddedilir (`isMoving` **[kod]**). Klon bloklanırsa tekrarın geri kalanında bekler. Bu mevcut bir kuraldır (L7'den beri). Bölüm notları çözüm yolunu bu yarıştan uzak tutar. Oyuncu klonun engel halkasını görür.
2. **Kapı komşuluğu** (8. madde) bir tasarım kuralıdır, kodda denetlenmez. Builder ya da `OnValidate` uyarısı önerilir.
3. **Kesme görüntüden önce:** Mantıksal kesme, aktör görüntüsünden 0,125 sn önce başlar. Işın görseli istenirse aktörün gerçek konumuna göre kısaltılabilir. Mantık değişmez.
4. **Aktörler birbirini engellemez:** Engel sorgusu yalnız Wall katmanıdır **[kod: IsBlocked, IsTargetBlocked]**. Aktör prefab'larının Wall katmanında olmadığı varsayılmıştır. L23'teki "klon yolu tıkamaz, kutu tıkar" farkı buna dayanır.
