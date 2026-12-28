# Mekanik M1 — Zamanlı anahtar (Timed Switch)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T12). Bölümler: [LEVEL_16](LEVEL_16.md), [LEVEL_17](LEVEL_17.md), [LEVEL_18](LEVEL_18.md). İşaretler: **[kod]** = depoda doğrulandı (10 Aralık 2026, `ff97bea`), **[niyet]** = tasarım kararı, uygulanınca doğrulanacak.

## Özet

Bir aktör (oyuncu ya da klon) anahtara **adım attığı anda** bağlı kapı açılır ve **N saniyelik pencere** başlar. Pencere bitince kapı kapanır. Kapı hücresinde biri varsa kapı bekler, kimse ezilmez. Plaka "bastığın sürece" açar; anahtar "bastığın andan itibaren N sn" açar.

## Kural [niyet]

1. **Tetik:** Kabul edilmiş bir zemin adımının hedef hücresi anahtar hücresiyse ve çıkış hücresi anahtar değilse, bu bir **basıştır**. Oyuncu ve klon aynı yoldan bildirir: `TimedSwitch.NotifyActorStep(actor, from, to)`. Çağrı, `CollapsingTile.NotifyActorStep` çağrısının hemen yanına eklenir:
   - `PlayerMovementController.HandleMoveInput`, `OnMoveConfirmed`'dan önce **[kod: satır 274]**.
   - `CloneController.ReplayCoroutine`, adım kabulünde **[kod: satır 258]**.
   - Reddedilen adım (kapalı kapı, duvar, boşluk) bildirilmez. Oyuncunun reddedilen adımı kayda da girmez **[kod]**.
2. **Süre:** `openDuration` (N), anahtar bileşeninde serileştirilmiş bir alandır. Varsayılan **3,0 sn**, sahnede anahtar başına değiştirilir (L16: 2,0; L17: 1,5; L18: 1,0). Saat `Time.time`'dır. Klon tekrarı ve kayıt da aynı saati kullanır **[kod]**. Duraklatma (`timeScale = 0`) pencereyi de dondurur **[kod: PauseMenuManager]**.
3. **Sayım basışta başlar**, ayrılınca değil. `closeTime = sonBasış + N`. Anahtarın üstünde durmak süreyi uzatmaz.
4. **Yeniden basma:** Her yeni basış (aynı ya da başka aktör, inip yeniden çıkarak) `sonBasış = şimdi` yapar. Zaman tekdüze arttığı için yeniden basma pencereyi yalnız uzatır, hiçbir zaman kısaltmaz.
5. **Kapı kapanışı:** `TimedSwitch.Update`'te şu koşulların hepsi sağlanınca `pairedDoor.Close()` çağrılır:
   - `Time.time ≥ sonBasış + N`
   - kapı hücresinde mantıksal aktör yok
   - kapı hücresinde kutu yok
   - son aktörün kapı hücresinden çıkış adımının kabulünden bu yana en az **0,15 sn** geçmiş
   Bu 0,15 sn, aktörün 0,125 sn'lik adım animasyonu bitmeden çarpıştırıcının açılmasını önler. Sabit bir gecikmedir, deterministiktir.
6. **Kapı doluluğu mantıksaldır:** Anahtar, bağlı kapının hücresini (`pairedDoor.transform.position` yuvarlanır) bilir. Aynı `NotifyActorStep` çağrısıyla giren aktörü ekler, çıkanı siler. Önce giriş işlenir, sonra çıkış (`CollapsingTile` ile aynı sıra **[kod]**). Fizik tetikleyicisi kullanılmaz. Böylece klon tekrarı kayıttaki sonucu verir.
7. **Kutular:** Kutu anahtara **basmaz**. Bu kural plakalarla ve çöken karoyla aynıdır **[kod: CLAUDE.md §2, CollapsingTile]**. Kutu adımı `NotifyActorStep` çağırmaz. Kutunun mantıksal hücresi kapı hücresiyse kapı kapanmaz. Bunun için `PushableBox`'a `static bool IsBoxAt(int x, int z, float maxY)` eklenir. Bu sorgu `ActiveBoxes` üzerinde döner, düşmüş kutuyu saymaz, ayırma yapmaz. `LogicalPosition` ve `ActiveBoxes` zaten var **[kod]**. L16–18'de kutu yoktur. Kural L24+ için şimdiden tanımlanır.
8. **Kat:** Yalnız zemin katı (`y < 1,2`, `CollapsingTile` ile aynı eşik **[kod]**). Üst kattaki anahtar bu sürümde desteklenmez.
9. **Tur başı:** `LevelResetManager.ResetAndStartNextTurn` içinde, karoların sıfırlandığı noktada (klonlar yok edilip oyuncu ışınlandıktan sonraki `yield return null` arkası **[kod: satır 255–264]**) `TimedSwitch.ResetAll()` çağrılır. Sonuç: durum `Idle`, `sonBasış = −1`, doluluk boş. Kapıları `ResetDoor` zaten kapatır **[kod]**. Klonlar tur başında başlangıç noktasında doğar, ışınlanma adım değildir **[kod]**. Bu yüzden tur başında hiçbir anahtar basılı başlamaz. Süre bitince (TIME'S UP) sahne yeniden yüklenir **[kod]**, ek bir iş gerekmez.
10. **Klonla etkileşim:** Klon kayıttaki adımı kayıttaki zamanda atar **[kod]**. Bu yüzden basış zamanı her turda aynıdır (±1 kare). Kapalı zamanlı kapıya giden klon adımı atlanır. `IsOneStepAway` yüzünden klon tekrarın geri kalanında kapının önünde bekler **[kod]**.
    - **Önemli sonuç:** Pencere yalnız uzayabildiği için, kayıtta geçilen bir zamanlı kapı tekrarda da açıktır. Klon ancak kare titreşimi yüzünden bloklanabilir. Bunun için de tasarım payı ≥ 0,4 sn'dir.
    - **Kare sırası:** Bir klonun basışı ile başka bir klonun kapıya adımı aynı kareye düşerse sıra garanti değildir. Testlerde kapı açıldıktan sonra **0,15 sn** beklenip öyle adım atılır (L14 deseni **[kod]**). İnsan tepkisi zaten bundan yavaştır.
11. **Kapıda bekleyen klon:** Kapı hücresinde tekrarı biten klon kapıyı süresiz açık tutar ("kapı takozu"). Bu kural tutarlıdır ve bilerek kullanılabilir. L16–18'de bir kısayol açmadığı ilgili notlarda kontrol edildi. L24+ tasarımlarında hesaba katılmalı.

### Neden "basışta başlar"? (yol haritasından sapma)

Yol haritası "aktör ayrıldıktan sonra N sn" diyor. Bu notta **basış anı** seçildi:

- **Plaka gibi davranmaz:** Ayrılınca sayan bir anahtarda, tekrarını anahtarın üstünde bitiren klon kapıyı süresiz açık tutar. Bu durumda anahtar plakadan farksız olur ve her bölüm bu kısayolu ayrıca kapatmak zorunda kalır. Basışta sayan anahtarda bu durum hiç oluşmaz.
- **Okunurluk:** Halka basıldığı anda boşalmaya başlar. "Bu bir sayaç" bilgisi ilk denemede görülür. Ayrılınca sayan anahtarda, üstünde duran aktörün altındaki halka dolu kalır ve plakayla karışır.
- **Determinizm:** İkisi de adım kabulüne bağlı olduğu için deterministiktir. Basışta saymak tek bir zaman damgasıyla çalışır, anahtar için doluluk listesi gerekmez.
- **CollapsingTile ile tutarlılık:** Karo bir ağırlık mekaniğidir ("üstündeyken tutar"). Anahtar ise bir düğmedir. Farklı fiiller farklı saat başlangıcı taşır. Kapının "doluyken kapanmaz" kuralı ise karonun "doluyken düşmez" kuralıyla aynı ruhtadır.
- **L17 dersi:** Bu seçim L17'de öğretilir. "Anahtarın üstünde beklemek klonu geciktirmez" yanlış denemesi bu seçime dayanır.

**Kullanıcıya bildirilecek:** Onaylı metinden küçük bir sapmadır. Mevcut bölümleri etkilemez.

## Bileşen sözleşmesi [niyet]

`Assets/Scripts/Mechanics/TimedSwitch.cs` (global namespace, `CollapsingTile` gibi):

```
[SerializeField] string switchId = "Switch_1";            // renk InferFromId ile (_1 cyan, _2 magenta, _3 amber) [kod]
[SerializeField] MechanicColorVariant colorVariant; [SerializeField] bool deriveVariantFromId = true;
[SerializeField, Min(0.1f)] float openDuration = 3f;
[SerializeField] SlidingDoor pairedDoor;                  // Awake: pairedDoor.SetVariant(colorVariant) [kod: PressurePlate deseni]
const float DoorClearDelay = 0.15f, GroundFloorMaxY = 1.2f, WarningSeconds = 1f;

public enum SwitchState { Idle, Open, Holding }           // Holding = süre bitti, kapı hücresi dolu ya da 0,15 sn bekleniyor
public SwitchState State; public float OpenDuration; public float Remaining; public float RemainingNormalized;
public bool IsWarning;                                    // Open ve Remaining ≤ min(1,0; N/2)
public Vector2Int Cell; public Vector2Int DoorCell; public int DoorOccupantCount;
public static void NotifyActorStep(UnityEngine.Object actor, Vector3 from, Vector3 to);
public static void ResetAll();  public void ResetSwitch();
```

- Statik `List<TimedSwitch> ActiveSwitches`, kapasite 8. Adım başına ayırma yapılmaz, sahne araması da yapılmaz (`CollapsingTile` deseni **[kod]**).
- Basış anında: `Idle` durumdaysa `pairedDoor.Open()` çağrılır. Her basışta `VFXManager.PlayPressurePlateActivate(pos, accent)` oynatılır (mevcut efekt **[kod]**).
- Kapı, mevcut `SlidingDoor` olarak kalır **[kod]**: Wall katmanı, kapalıyken collider açık, açıkken kapalı. Yeni kapı sınıfı yoktur. Testler kapı durumunu `GetComponent<Collider>().enabled` ile okur (L15 deseni **[kod]**).

## Görsel durumlar [niyet] (visual-artist, `Assets/Editor/TimedSwitchBuilder.cs` + `TimedSwitchVisual.cs`)

Renk ailesi: cyan, magenta, amber **[kod: MechanicColorVariant]**. Yeni renk yok. Her durum renk dışında **şekil ve hareketle** de okunur:

| Durum | Anahtar | Kapı |
|---|---|---|
| **Idle** | Kare taban üstünde **yuvarlak, yükseltilmiş düğme**. Kare, gömülen plakadan şekliyle ayrılır. Düğmenin çevresinde 8 dilimli halka **içi boş** çizgilerle durur. Düğme üstünde tek bir saat ibresi kazıması "12"yi gösterir. | Kapalı panel, mevcut görünüm **[kod]**. Kapının üst kenarında 8 çentikli **boş sayaç şeridi** durur. Bu şerit, zamanlı kapıyı plaka kapısından şekliyle ayırır. |
| **Open** | Düğme gömülür (`pressDepth` benzeri). 8 dilimin hepsi dolar. Dilimler saat yönünde birer birer söner (N/8 sn'de bir). İbre bir tur döner. | Paneller açılır **[kod]**. Üst kenar şeridi doluyla başlar ve anahtarla aynı anda, aynı çentiklerle kısalır. Hareket, anahtarla kapıyı renksiz de eşler. |
| **Uyarı** (son 1,0 sn; N < 2 ise son N/2 sn) | Kalan dilimler 4 Hz yanıp söner. Halka %6 nabız atar. | Şerit yanıp söner. Paneller uyarının başında bir kez kısa bir titreme yapar (≤ 0,03 birim). |
| **Holding** | Halka boş. Düğme gömülü kalır. | Şerit boş. Çerçeve yavaş nabız atar: "içeride biri var". Hücre boşalınca 0,15 sn sonra normal kapanma kayması **[kod: slideDuration 0,4]**. |
| **Kapanma** | Düğme yükselir (0,2 sn). | Paneller kayarak kapanır. Mevcut ses ve VFX kullanılır. |

- Ses gerekmez, her bilgi görüntüde. Numara işareti ve sarı hedef çerçevesi kullanılmaz.
- Telefonda okunurluk için düğme çapı ~0,6 birim, halka dış çapı ~0,9 birim. Dilimler 1080×2340 portrede ≥ 6 px kalınlıkta olmalı (QA ölçer).
- Kare başına ayırma yapılmaz: dilim ve şerit görünürlüğü `MaterialPropertyBlock` ya da önceden kurulmuş renderer'larla sürülür (`PressurePlate` deseni **[kod]**).
- **Kısa ipucu (oyun içi, İngilizce):** "A switch holds its door open for a few seconds." Bölüme özel ipucu altyapısı hâlâ doğrulanmadı (L13–14 açık sorusu).

## Testler: `TimedSwitchTests` (Level_16 üzerinde, `CampaignInputTestFixture`) [niyet]

Level_16 koordinatları için bkz. [LEVEL_16](LEVEL_16.md): S (0,−2), T (−3,2), kapı `CyanDoor` (2,−2), N = 2,0. `RecordToSwitch()` = `A×3 W×2 D×6 W×2 A×6`. Durum okuma reflection ile yapılır (`State`, `Remaining`).

| # | Test | Adımlar | Beklenen |
|---|---|---|---|
| 1 | `CloneStepOnSwitchOpensTheDoor` | `RecordToSwitch`, CLONE. Klon T'ye varana kadar yokla (≤ 7 sn). | Basış karesinde `State == Open`. Kapı collider'ı kapalı, açılış klonun basışıyla ±1 kare. |
| 2 | `DoorClosesAfterTheWindow` | 1'in devamı. Açılıştan 1,6 sn sonra, sonra 2,4 sn sonra yokla. | 1,6 sn'de kapı açık, 2,4 sn'de kapalı ve `Idle`. |
| 3 | `StandingOnTheSwitchDoesNotExtendIt` | Tur 1: T'ye bas, üstünde 3 sn dur. | Basıştan 2,4 sn sonra kapı kapalı (basışta sayar), oyuncu hâlâ T'de. |
| 4 | `RePressRestartsTheWindow` | Tur 1: T'ye bas, `D` ile in, 1,0 sn bekle, `A` ile yeniden bas. | İlk basıştan 2,6 sn sonra kapı hâlâ açık. İkinci basıştan 2,4 sn sonra kapalı. |
| 5 | `OccupiedDoorStaysOpenUntilClear` | Tur 2: `D` (1,−2), açılışı bekle, `D` ile kapı hücresine (2,−2) gir, 3 sn dur. | Süre bittiği hâlde `State == Holding`, collider kapalı. `A` ile çık: 0,1 sn'de hâlâ açık, 0,4 sn'de kapalı. |
| 6 | `TurnResetClearsTheSwitch` | Tur 1: T'ye bas, hemen CLONE (pencere içinde). | Tur 2 başında `State == Idle`, `Remaining == N`, kapı collider'ı açık. Klon basana kadar öyle kalır. |
| 7 | `BumpAtClosedDoorIsNotRecorded` | Tur 1: `D` ×2 (ikincisi kapalı kapıya çarpar), sonra `RecordToSwitch` yolunu (1,−2)'den yürü (`A×4 W×2 …`). CLONE. | Tur 2'de klon (1,−2)'den sonra kapıya girmez, kaydın geri kalanını T'ye kadar izler. Kayıtta çarpma adımı yoktur. |
| 8 | `CloneStepIntoClosedTimedDoorIsSkipped` | Level_18'de: tur 1 ve tur 2 çözümdeki gibi. Tur 3'ten önce reflection ile `CyanSwitch.openDuration = 0,05`. | Klon 2, A'ya adımda bloklanır ve tur boyunca (0,−1)'de kalır. Klon 1 etkilenmez. |
| 9 | `SoloRaceIsTooSlow` (L16 testinde de var) | Tur 1: T'ye bas, 0,15 sn aralıkla geri koş. | (1,−2)'de çarpar, kapı kapalı. |

- Kutu durumları ("kutu basmaz", "kapı hücresindeki kutu kapıyı tutar") kutulu ilk M1 bölümünde (L24+) bu sınıfa eklenir.
- Hızlı koşu için fikstüre `protected IEnumerator MoveAt(Key key, int count, float interval)` eklenir. `Press` bugün `private` **[kod]**. Aralık ≥ 0,13 sn olmalı: hareket sürerken gelen girdi düşer (`isMoving` kontrolü, girdi tekrarı yok **[kod]**).

## Paylaşılan kod değişiklikleri (V3 gerektirir)

- `PlayerMovementController`, `CloneController`: birer satır `TimedSwitch.NotifyActorStep(...)`.
- `LevelResetManager`: `TimedSwitch.ResetAll()`, karo sıfırlamasının yanına.
- `PushableBox`: `IsBoxAt`, salt okunur.
- `CampaignInputTestFixture`: `MoveAt`.
- `LevelFifteenTests.Solve`: beklenen sahne `MainMenu` → `Level_16`.

## Riskler

1. **Yol haritası sapması** (basışta sayım): yukarıda gerekçelendirildi. Kullanıcı reddederse L17'nin 2. yanlış denemesi değişir ve L16–18'de "klon anahtarda biter" kısayolu kapatılmalıdır. L16'da T bir çıkmazdır, klon orada biter.
2. **Kapanışta fizik çakışması:** 0,15 sn gecikme oyuncu Rigidbody'si kinematik değilse de yeterli olmalı. Uygulamada doğrulanmalı.
3. **Hız ile kapatılan kısayollar:** Tek başına yarış, adım süresine (0,125 sn **[kod: movementSpeed 8]**) dayanır. `movementSpeed` değişirse L16–18 payları yeniden hesaplanmalı.
