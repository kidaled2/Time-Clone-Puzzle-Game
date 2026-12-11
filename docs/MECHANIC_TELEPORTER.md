# Mekanik M2 — Işınlayıcı çifti (Teleporter Pair)

Durum: **tasarım, uygulamaya hazır** (otonom mod, T13). Bölümler: [LEVEL_19](LEVEL_19.md), [LEVEL_20](LEVEL_20.md), [LEVEL_21](LEVEL_21.md). İşaretler: **[kod]** = depoda doğrulandı (10 Aralık 2026, `6920816`), **[niyet]** = tasarım kararı, uygulanınca doğrulanacak.

Kullanıcı kararları: renk **menekşe** (HUD Violet `(0.66, 0.42, 1)` **[kod: HudArtBuilder.cs:39]**). Çiftler **şekille** eşleşir (daire–daire, kare–kare). Numara yoktur. Plaka ve kapı renkleri değişmez.

## Özet

Bir aktör (oyuncu ya da klon) bir pede **kabul edilmiş bir adımla** girerse aynı adımda eş pede çıkar. Eş ped doluysa (aktör ya da kutu) o adım **engellenir**. Bu, kapalı kapıya atılan adımla aynı kuraldır. Pede itilen kutu, eş ped boşsa eş pede geçer. Aksi hâlde itme reddedilir.

## Kural [niyet]

1. **Ped ve çift:** `TeleporterPad` bileşeni bir zemin hücresini kaplar. `partner` alanı eş pedi gösterir. `shape` (Circle/Square) iki pedde aynı olmalıdır. Awake'te doğrulanır, uyumsuzsa `Debug.LogError` verilir. Bir bölümde en fazla 2 çift bulunur. Pedler yan yana konmaz. Ped hücresinde plaka, anahtar, rampa, çöken karo ya da çıkış olmaz.
2. **Tetik:** Kabul edilmiş bir adımın son hücresi **zemin katta** (`to.y < 1,2`, `CollapsingTile.GroundFloorMaxY` ile aynı **[kod]**) bir ped hücresiyse aktör ışınlanır. Adımın nereden geldiği önemsizdir. Üst kattan boşluğa düşüp pede inen aktör de ışınlanır (L21'de görülür). Kutu üstünden yürüyen aktör ise zemin adımı atmaz (`StandingY`), bu yüzden ışınlanmaz.
3. **Varış yeri boş mu:** Eş ped şu üç koşulu sağlıyorsa boştur. Sorgu mantıksaldır, fizik sorgusu yoktur:
   - eşin `OccupantCount == 0` (aşağıda 6. madde)
   - eşin hücresinde mantıksal kutu yok: `PushableBox.IsBoxAt(x, z, 1.2f)`. Bu sorgu T12 notunda tanımlandı. Zaten eklendiyse yeniden kullanılır, yoksa eklenir.
   - hedef pedin **kendi** hücresinde mantıksal kutu yok. Bu, kayma anındaki kutuyu yakalar (9. madde).
4. **Engellenen adım** mevcut kuraldır **[kod]**:
   - Oyuncu: `TryPlayBlockedBump` çalışır, `OnMoveConfirmed` çağrılmaz, adım kayda girmez **[kod: PlayerMovementController.cs:255–276]**.
   - Klon: `MarkStepBlocked` çalışır. Sonraki kayıtlı adımlar eş pedden başladığı için `IsOneStepAway` başarısız olur ve klon tekrarın geri kalanında yerinde bekler **[kod: CloneController.cs:231]**.
   - **Yeniden eşleşme:** `IsOneStepAway` yalnız "şu anki hücre + yön = kayıttaki hedef" diye bakar **[kod]**. Kayıt daha sonra klonun beklediği hücreden geçen bir adım içeriyorsa klon oradan devam eder. Bölüm tasarımı bunu ya bilerek kullanır ya da geometriyle dışlar. L19–21'de dışlandı.
5. **Varışta yeniden ışınlanma yok:** Varış bir adım değildir. Eş pedde duran aktör, oradan çıkan bir adım atana kadar orada kalır. Bir komşu hücreye geçip pede yeniden basarsa tekrar ışınlanır. Bu, kuralın doğal sonucudur, ek bir bayrak gerekmez.
6. **Doluluk:** `TeleporterPad.NotifyActorStep(actor, from, to)`, `CollapsingTile` ile aynı biçimde çalışır **[kod: CollapsingTile.cs NotifyActorStep]**. `to` bir pedse aktör eklenir, `from` bir pedse aktör silinir. Önce giriş, sonra çıkış işlenir. Ped hücresine yalnız ışınlanarak varılabildiği için `to` daima varış pedidir.
7. **Mantık anında, görüntü kısa:**
   - Işınlanma, adımın kabul edildiği karede mantıksal olarak tamamlanır: doluluk, `NotifyActorStep` çağrıları ve eşin "dolu" olması.
   - Görüntü: aktör normal adım süresinde (0,125 sn **[kod: movementSpeed 8]**) A pedine yürür. Adımın sonunda kökü B'ye konur, `Physics.SyncTransforms()` çağrılır ve iz temizlenir (`PlayerMovementTrailController.ClearTrail` **[kod: :253]**; temizlenmezse iz A'dan B'ye çizgi çeker).
   - Görsel çocuk nesnede 0,15 sn'lik bir "belirme" ölçek atımı (0,6 → 1,0) oynar. Bu atım girdiyi kilitlemez.
   - Böylece toplam adım süresi normal adımla aynı kalır ve mevcut zamanlama hesapları (Δ ≈ 0,255–0,27 sn test adımı) değişmez.
8. **Kayıt ve tekrar (determinizm):**
   - Kayda **A hücresi** yazılır: `OnMoveConfirmed(input, A)`. `OnPlayerFirstMove` de aynı olayı kullanır **[kod: LevelResetManager]**.
   - Klon kayıttaki A hedefini alır, `IsOneStepAway` kontrolünü A için yapar, sonra **aynı** `TeleporterPad.Resolve` çağrısıyla B'yi kendisi hesaplar.
   - Işınlanma sonrası kayıtlı adımlar B'den başlar, klon da B'dedir, böylece `IsOneStepAway` geçer.
   - Kayda B yazılsaydı klon "iki hücre atlama" kontrolüne takılırdı. Bu yüzden B yazılmaz.
9. **Kutular:**
   - **İtme:** `PushableBox.TryPush` içinde, `IsHoleAt`/`IsBlocked` kontrolünden sonra **[kod: PushableBox.cs:144]** hedef bir pedse `Resolve` çağrılır. Eş boşsa `logicalPosition = B` olur ve itme kabul edilir. Doluysa `false` döner. İten aktörün adımı da mevcut yoldan reddedilir **[kod]**.
   - **Görüntü:** Kutu 0,125 sn'de A'ya kayar, sonra B'ye konur ve 0,15 sn'de ölçeklenerek belirir. Mantıksal konum kabul anından itibaren B'dir. Bu 0,125 sn içinde A'ya ya da B'ye atılan aktör adımı her iki yoldan da engellenir: A'da fiziksel kutu bulunur (`isMoving` itmeyi reddeder), B'de ise 3. maddenin "kendi hücresinde kutu" kuralı uygulanır. Sonuç her durumda aynıdır.
   - **Pedde duran kutu kilitlidir:** `TryPush`, mantıksal hücresi bir ped olan kutuyu itmez. Zemindeki aktör o pede adım atamaz (itme reddedilir, mevcut çarpma yolu). Üst kattaki aktör kutunun üstünden yürür (L21 köprüsü).
   - Kutu ped, plaka ya da anahtar tetiklemez (mevcut "kutu basmaz" kuralı **[kod]**). Kutu için `NotifyActorStep` çağrılmaz.
10. **Kat:** Pedler yalnız zemin kattadır. Üst katta ped yoktur. Üst kattaki bir boşluğun altındaki zemin hücresine ped konabilir (L21). Bu hücre yalnız ışınlanmayla, kutuyla ya da düşerek dolar.
11. **Aynı karede çakışma:** İki aktör aynı karede aynı eşe gitmeye çalışırsa ilk işlenen kazanır. Sıra, betik ve korutin sırasıdır. Unity içinde sabittir ama tasarım bunu kullanmaz. Bölümler, bir eş üstünde iki aktörün adımları arasında **≥ 0,4 sn** pay bırakır.
12. **Tur başı:** `TeleporterPad.ResetAll()` tüm doluluğu siler ve durumu `Ready` yapar. Çağrı yeri, `LevelResetManager.ResetAndStartNextTurn` içinde karoların sıfırlandığı döngünün yanıdır, klonlar yok edildikten sonra **[kod: LevelResetManager.cs:255–264]**. Kutular `ResetBox` ile başlangıca döner **[kod]**. TIME'S UP sahneyi yeniden yükler **[kod]**.
    - **Yol haritasından küçük sapma:** Roadmap "durumsuz" diyordu. Doluluk bir durumdur ve sıfırlanmalıdır, oyuncuya görünen bir fark yoktur.

## Kod yolu (paylaşılan adım kodu) [niyet]

```
// PlayerMovementController.HandleMoveInput: kutu/duvar kontrollerinden sonra, NotifyActorStep'ten önce
Vector3 finalPos = targetPosition;
if (box == null) {
    var r = TeleporterPad.Resolve(targetPosition, out Vector3 dest);   // None | Teleport | Blocked
    if (r == TeleportResult.Blocked) { TryPlayBlockedBump(worldDirection); return; }
    if (r == TeleportResult.Teleport) finalPos = dest;
}
CollapsingTile.NotifyActorStep(this, currentPosition, finalPos);
TimedSwitch.NotifyActorStep(this, currentPosition, finalPos);       // T12 eklediyse
TeleporterPad.NotifyActorStep(this, currentPosition, finalPos);
OnMoveConfirmed?.Invoke(inputDirection, targetPosition);              // A kaydedilir
StartMovement(targetPosition, worldDirection, finalPos);              // adım sonunda finalPos'a konur
```

- `CloneController.ReplayCoroutine` aynı bloğu `target = frame.worldPosition` için çalıştırır. `Blocked` → `MarkStepBlocked(isoDirection); continue;`. Tween A'ya gider, bitince `transform.position = dest` olur ve iz temizlenir.
- `Resolve`: hedef zemin değilse ya da ped değilse `None` döner. Hedef pedin hücresinde mantıksal kutu varsa ya da eş dolu ise `Blocked`. Diğer durumlarda `Teleport` ve `dest = (eş.x, target.y, eş.z)`.
- Statik `List<TeleporterPad> ActivePads` (kapasite 8). Adım başına ayırma ve sahne araması yapılmaz (`CollapsingTile` deseni **[kod]**).

## Bileşen sözleşmesi [niyet]

`Assets/Scripts/Mechanics/TeleporterPad.cs` (global namespace):

```
public enum PadShape { Circle, Square }
public enum PadState { Ready, Occupied, Closed }   // Closed = eş dolu, bu pede adım engellenir
public enum TeleportResult { None, Teleport, Blocked }
[SerializeField] PadShape shape; [SerializeField] TeleporterPad partner;
public Vector2Int Cell; public int OccupantCount; public PadState State; public TeleporterPad Partner;
public static TeleportResult Resolve(Vector3 target, out Vector3 destination);
public static void NotifyActorStep(UnityEngine.Object actor, Vector3 from, Vector3 to);
public static bool IsPadCell(int x, int z);   // PushableBox kilidi için
public static void ResetAll(); public void ResetPad();
public event System.Action<TeleporterPad> Teleported;   // görsel flaş (ped ve eşinde)
```

- `State` her karede hesaplanmaz. Doluluk ya da kutu değişince güncellenir. Kutu tarafı için `PushableBox`, teleport kabulünde `TeleporterPad.MarkDirty()` çağırır.

## Görsel durumlar [niyet] (visual-artist: `Assets/Editor/TeleporterPadBuilder.cs` + `TeleporterPadVisual.cs`)

Renk tek: menekşe. Bilgi renkte değil, **şekil ve hareketle** taşınır:

| Durum | Görünüm |
|---|---|
| **Ready** | Zemine gömülü yuvarlak taban (~0,85 birim). Üstünde çiftin **şekli** yükseltilmiş çerçeve olarak durur: daire halka ya da kare çerçeve, ~0,55 birim. Çerçevenin içinde yavaş dönen 3 kollu bir **iris** açık durur (≈ 30°/sn). Yukarı süzülen 4–6 parçacık vardır. |
| **Occupied** | Pedde biri duruyor. Iris açık ama dönmez. Taban ışıması %50 söner. Aktör ya da kutu zaten görünür. Kutunun alt kenarında ince menekşe bir halka çıkar: "kilitli kargo". |
| **Closed** (eş dolu) | Iris **kapanır**: üç kol merkezde birleşir ve çerçevenin içinde bir "X" ya da yıldız kapağı oluşur. Dönme ve parçacıklar durur. Bu durum gri tonlamada da şekilden okunur. |
| **Işınlanma** | İki pedde aynı anda 0,2 sn'lik ölçek atımı (1 → 1,15 → 1) olur. Kısa dikey bir ışık sütunu yükselir (`VFXManager`'a `PlayTeleport(pos)`). Varışta aktör 0,15 sn'de belirir. |
| **Engellenen deneme** | Kapalı ped 0,2 sn'de bir kez "nabız" atar ve iris kapağı titrer. Oyuncuda mevcut çarpma görülür. Klonda mevcut engel halkası (`CloneStatusRing` **[kod]**) aynı yöne bakar. |

- **Eşleme:** Ped çiftleri renkle değil, şekille eşleşir. Daire pedler birbirinin, kare pedler birbirinin eşidir. Ekranda numara ya da sarı çerçeve kullanılmaz.
- **Telefon:** 1080×2340 portrede iris kolları ve kare/daire çerçevesi ≥ 6 px kalınlıkta olmalı (QA ölçer). Kare başına ayırma yapılmaz, `MaterialPropertyBlock` kullanılır (`PressurePlate` deseni **[kod]**).
- **Kısa ipucu (İngilizce):** "Step on a pad to appear at its twin. A busy twin can't be reached."

## Testler: `TeleporterTests` [niyet]

`CampaignInputTestFixture` kullanılır. Durum reflection ile okunur (`State`, `OccupantCount`, kutu için `LogicalPosition`). Koordinatlar bölüm notlarından alınır.

| # | Sahne | Test | Adımlar | Beklenen |
|---|---|---|---|---|
| 1 | L19 | `PlayerTeleportsAndRecordsThePadCell` | Tur 1: `W×2 A×2` | Oyuncu B (0,1)'de. B `Occupied`, A `Closed`. Kayıttaki 4. karenin `worldPosition`'ı A (−2,−1). |
| 2 | L19 | `NoReTeleportOnArrival` | 1'in devamı: 1,0 sn bekle. Sonra `W`, ardından `S` ile B'ye geri bas. | Bekleme boyunca oyuncu B'de kalır. `W` → (0,2). `S` → A'ya ışınlanır, (−2,−1). |
| 3 | L19 | `CloneTeleportsLikeThePlayer` | Tur 1 çözüm, CLONE | Klon ~3Δ + 0,2 sn'de B'de olur, sonra P'ye yürür (−3,3). |
| 4 | L19 | `PlayerStepBlockedWhenTwinOccupied` | Tur 1: `W×2 A×2`, B'de dur, CLONE. Tur 2: `W×2 A`, 1,0 sn bekle (klon ~0,8 sn'de B'ye varır), `A`. | Son adım engellenir. Oyuncu (−1,−1)'de kalır. Tur 2 kaydında bu adım yoktur (kare sayısı 3). |
| 5 | L19 | `CloneStepBlockedWhenTwinOccupied` | Tur 1: `W×2 A`, 1,5 sn bekle, `A`, `W×2 A×3`, CLONE. Tur 2: `W×2 A×2` ve B'de 6 sn bekle. | Klon (−1,−1)'de kalır. `IsBlocked` true olur, tekrar bitince `IsFinished`, kapı kapalı kalır. Oyuncu B'den ayrıldıktan sonra da klon yerinde kalır. |
| 6 | L21 | `BoxTeleportsToAFreeTwin` | Tur 1: `D W W` (iter) | Kutunun `LogicalPosition`'ı (0,2). 0,3 sn sonra transform da (0,2)'de. B `Occupied`, A `Closed`. |
| 7 | L21 | `BoxPushRefusedWhenTwinOccupied` | Tur 1: `D×2 W×3 A` (B'de dur), CLONE. Tur 2: 2,0 sn bekle (klon ~1,3'te B'de), `D W W`. | Kutu (1,−1)'de kalır. Oyuncu (1,−2)'de, çarpma kaydedilmez. |
| 8 | L21 | `BoxOnPadLocksItAndBlocksActors` | 6'nın devamı: `D W` → (2,0), `A` | Oyuncu (2,0)'da kalır (A kapalı, eşinde kutu var). |
| 9 | L21 | `DropOntoAPadTeleports` | L21 yanlış deneme 3 (bkz. not) | Oyuncu üst kattan (0,2)'ye düşer ve A'ya (1,0) çıkar. |
| 10 | L19 | `TurnResetClearsOccupancy` | Tur 1: `W×2 A×2`, B'deyken hemen CLONE | Tur 2 başında iki ped `Ready`, `OccupantCount == 0`. |
| 11 | L19 | `TeleportClearsTheTrail` | 1 ile aynı | Varış karesinde iz noktası sayısı 0 ya da 1 (`MovementTrailTests` deseni). |

## Paylaşılan kod değişiklikleri (V3 gerektirir)

- `PlayerMovementController`: `Resolve` bloğu, sonraki konum (`StartMovement`'a eklenen parametre), adım sonunda konma ve iz temizleme.
- `CloneController`: aynı blok, tween sonunda konma ve iz temizleme.
- `PushableBox`: `TryPush` içinde `Resolve` ve ped kilidi, kayıp konma, `IsBoxAt` (yoksa eklenir).
- `LevelResetManager`: `TeleporterPad.ResetAll()`.
- `VFXManager`: `PlayTeleport`.
- `LevelEighteenTests.Solve`: beklenen sahne `MainMenu` yerine `Level_19` olur.

## Riskler

1. **Kayıt hedefi A'dır:** Bu, kaydın "son konum" olarak okunduğu bir yerde (örneğin bir hata ayıklama aracında) şaşırtabilir. Kayıttan konum okuyan başka bir kod yolu bulunmadı **[kod: yalnız CloneController ve LevelResetManager]**.
2. **Rigidbody konması:** Oyuncu `rb.position` ve `transform.position`'ı birlikte ayarlamalıdır. `TeleportTo` deseni kullanılır **[kod]**, ama `StopAllPlayerCoroutines` çağrılmaz. Bunun için ayrı bir `SnapTo` yazılır. `MovePosition` kullanılmaz, çünkü kinematik süpürme yol üstündeki tetikleyicilere değebilir.
3. **Düşerek ışınlanma (2. madde):** Kural tutarlıdır ama ilk görüşte şaşırtabilir. L21'de yanlış denemenin geri bildirimi olarak kullanılır. Kullanıcı istemezse kural "yalnız zeminden zemine adım" yapılır. Bu durumda L21'deki düşüş oyuncuyu ped cebine kapatır ve yalnız Sıfırla ile çıkılır.
4. **Pedde kilitli kutu:** Kutu turun sonuna kadar orada kalır. L21 için doğru davranıştır. İleride "kutuyu geri yolla" bulmacası istenirse ayrı bir kural gerekir.
