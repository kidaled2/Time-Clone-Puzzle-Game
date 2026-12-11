# Yol haritası: Bölüm 16–30

Durum: **onaylandı** (10 Aralık 2026). Mekanikler M1–M3 bu belgedeki gibi; ışınlayıcı rengi menekşe (violet); otonom mod: her blok QA sonrası commit + push.

Bu plan oyuna üç yeni mekanik ve 15 yeni bölüm ekler.
- **16–23:** Her mekanik önce kendi başına tanıtılır.
- **24–30:** Mekanikler birbiriyle ve mevcut mekaniklerle birleşir. Zorluk her bölümde artar.

Bütün bölümlerde [AGENTS.md](../../AGENTS.md) kuralları geçerlidir:
- Numara işareti ve sarı kutu hedef çerçevesi kullanılmaz.
- Mevcut mekanik renkleri korunur.
- Kamera 45°/−45°/0'dır; dar ekranlara ortografik kadrajla sığdırılır.
- Tahta en fazla yaklaşık 8×8 olur ve portreye uygun kalır.

## Mevcut temel (bölüm 1–15)
- **Mekanikler:**
  - plaka ve kapı (cyan/magenta/amber)
  - itilebilir kutu
  - rampa ve üst kat
  - kutu köprüsü (L7)
  - rezonans kilidi (L11)
  - çöken karo (L13–15)
- **Kurallar:**
  - Önü kesilen adım atlanır. Klon, tekrarın geri kalanında bekler.
  - Kutular plakaya basamaz.
  - Klonlar kaydedilen yönleri yeniden simüle eder. Bu yüzden yeni her kural oyuncu ve klon için aynı adım kodundan geçmeli ve deterministik olmalıdır.
- **Akış:** Bölüm başında planlama fazı vardır. Süre bitince "TIME'S UP" kartı çıkar.

## Üç yeni mekanik

### M1 · Zamanlı anahtar (Timed Switch)
- **Kural:** Bir aktör (oyuncu ya da klon) anahtara bastığında bağlı kapı açılır. Geri sayım **basış anında** başlar: kapı N saniye açık kalır, sonra kapanır (ayrılış anından saymak, anahtarın üstünde biten bir klonu kalıcı plakaya çevirirdi; bkz. `MECHANIC_TIMED_SWITCH.md`). Varsayılan N = 3,0 sn, bölüm başına ayarlanır.
- **Yeniden basma:** Süreyi baştan başlatır.
- **Kapı kapanırken:** Kapının hücresinde biri varsa kapı onun çıkmasını bekler. Kimse ezilmez.
- **Farkı:** Plaka "bastığın sürece" açık tutar. Anahtar ise klonun basış anına bağlı bir **zaman penceresi** açar. Oyuncu kendi geçişini o pencereye göre ayarlar.
- **Görünüm:** Kapı ve anahtar, mevcut renk ailesinden birini kullanır. Anahtarın üstünde azalan dilimli bir halka, kapı çerçevesinde aynı geri sayım şeridi olur. Renk dışında bekleme, açık ve kapanmak üzere durumları şekil ve hareketle de okunur.
- **Tur başı:** Sıfırlanır.

### M2 · Işınlayıcı çifti (Teleporter Pair)
- **Kural:** A pedine adım atan aktör aynı adımda B pedine çıkar; tersi de geçerli. Varış yerinde bekler. Pedden ayrılmadan tekrar ışınlanmaz.
- **Engelleme:** B doluysa (aktör ya da kutu) A'ya atılan adım engellenir. Bu, mevcut engelleme kuralıyla aynıdır ve klon bekler. Oyuncu B'yi tutarak bir klonu bilerek durdurabilir.
- **Kutu:** A'ya itilen kutu B boşsa B'ye geçer. Kutuyu uzak bir yere taşımanın tek yoludur.
- **Görünüm:** Çiftler **şekille** eşleşir (daire–daire, kare–kare), numara kullanılmaz. Renk için plaka/kapı renkleriyle karışmasın diye HUD'daki menekşe (violet) önerilir. **Bunun için onay gerekiyor.**
- **Tur başı:** Durumsuzdur, sıfırlanacak bir şey yoktur.

### M3 · Işın hattı (Laser Gate)
- **Kural:** Yayıcıdan çıkan düz bir ışın, bir sıra boyunca alıcıya gider. Işın hattında herhangi bir şey (aktör ya da **kutu**) durduğu sürece ışın kesilir ve bağlı kapı açıktır. Işın serbest kalınca kapı kapanır.
- **Farkı:** Plakanın bir "hat" sürümüdür. Ama plakadan farklı olarak **kutu da sayılır**. Kutuya ilk kez kalıcı bir anahtar rolü verir; kutu ile klon arasında "ışını kim tutacak" ikilemi doğar.
- **Görünüm:** Işın ve kapı mevcut renk ailesindendir. Kesilen ışın kısalır ve uçta bir kıvılcım çıkar.
- **Tur başı:** Sıfırlanır.

**Neden bu üçü:** Üçü de klonla yeni bir soru sordurur.
- **M1:** zaman penceresi
- **M2:** konum ve bilerek engelleme
- **M3:** kutu ile klon arasında iş bölümü

Üçü de mevcut adım ve engelleme koduna eklenebilir. Yeni bir klon kuralı getirmezler ve tekrar vaadini bozmazlar.

## Bölüm planı

| # | Ad (çalışma) | Mekanik | Klon / tur | Tahta | Zorluk | Öğrettiği fikir |
|---|---|---|---|---|---|---|
| 16 | Pencere Açık | M1 | 1 / 2 | 6×6 | Kolay | Klon anahtara basar, kapı N sn açık kalır. O pencere kapanmadan geç. |
| 17 | Geç Kalma | M1 | 1 / 2 | 7×7 | Kolay-orta | Pencere kısa. Klonun basış zamanını ayarlamak için 1. turda bilerek beklemek gerekir. |
| 18 | Röle | M1 | 2 / 3 | 7×7 | Orta | İki anahtar, iki kapı arka arkaya. Klonların pencereleri üst üste binmeli. |
| 19 | Öte Yaka | M2 | 1 / 2 | 6×7 | Kolay | Işınlayıcıyla ulaşılamayan adaya geç. Klon ve oyuncu aynı pedi sırayla kullanır. |
| 20 | Kapıyı Tut | M2 | 1 / 2 | 7×7 | Orta | Oyuncu B pedinde durarak klonun ışınlanmasını engeller ve klonu doğru anda bekletir. |
| 21 | Kargo | M2 | 2 / 3 | 7×7 | Orta | Kutuyu ışınlayıcıyla üst kattaki köprü boşluğuna taşı. Ped boş olmalı. |
| 22 | Kesik Işın | M3 | 1 / 2 | 6×7 | Kolay-orta | Işını klon ya da kutu keser, kapı açılır. Kutu kalıcı bir tutucudur. |
| 23 | Kimin İşi | M3 | 2 / 3 | 7×7 | Orta | İki ışın, bir kutu. Kutu birini, klon diğerini tutar. Yanlış eşleşme kilitlenir. |
| 24 | Son Saniye | M1 + çöken karo | 1 / 2 | 7×7 | Orta | Anahtar penceresi açılırken klonun yıktığı köprü kapanıyor. İki saati birlikte oku. |
| 25 | Ayna Hat | M2 + M3 | 2 / 3 | 7×7 | Orta-zor | Kutuyu ışınlayarak uzak bir ışın hattına koy. Klon ışınlanırken ışını keser. |
| 26 | Düşen Tutucu | M3 + çöken karo + kutu | 2 / 3 | 7×8 | Orta-zor | Işını tutan kutu çöken karoda durursa düşer ve ışın geri gelir. Kutunun yerini doğru seç. |
| 27 | Zaman Kapısı | M1 + M2 | 2 / 3 | 8×8 | Zor | Işınlanan klon anahtara geç varır. Pencereyi pede ulaşma süresiyle hizala. |
| 28 | Yıkık Köprü | M2 + çöken karo + rampa | 2 / 3 | 8×8 | Zor | Çöken yol tek yön. Dönüş yolu ışınlayıcı; bloklanırsa klon mahsur kalır. |
| 29 | Üçlü | M1 + M2 + M3 | 3 / 4 | 8×8 | Zor | Üç klon üç mekaniği paylaşır. Kayıt sırası tek bir doğru diziye zorlanır. |
| 30 | Final: Yankı | Hepsi + rezonans kilidi | 3 / 4 | 8×8 | Çok zor | Tüm mekanikler. Final için rezonans kilidi (L11) son kapıda. |

**Zorluk eğrisi:** Klon sayısı 1 → 3'e, tur sayısı 2 → 4'e çıkar. Tahta 6×6'dan 8×8'e büyür. Zamanlama payı ~1 sn'den ~0,4 sn'ye iner. Her bloğun ilk bölümünde tek bir yeni fikir vardır. Birleşim bölümlerinde her seferinde en fazla bir yeni etkileşim eklenir.

## Önce yapılması gerekenler
1. **Bölüm seçim menüsü sayfalama:** Menü 3 sütun × 5 satırla doldu (1–15). 30 bölüm için 2 sayfa ve ileri/geri okları gerekir. Dokunmatikte kaydırma da düşünülebilir. Mevcut `LevelButton_N` → build indeks eşlemesi korunur.
2. **Bölüm zinciri:** L15 → L16 → … → L30 → menü. Build indeksleri 17–31 olur (Tutorial 13'te, L13 14'te kalır).
3. **Test süresi:** Tam paket şu an ~10 dk. 15 bölümle ~20 dk olur. Tam paket 5 güncellemede bir koşulur; arada hedefli testler çalışır.

## İş akışı (her mekanik bloğu için)
1. **level-designer:** mekanik kural notu ve bloğun bölüm notları (`docs/MECHANIC_<ad>.md`, `docs/LEVEL_<N>.md`). Çözüm adım adım ve zamanlamalı yazılır.
2. **gameplay-engineer:** mekanik bileşeni ve odaklı testleri. Kapsanacak durumlar: klon tetikler, adım engellenir, tur başında sıfırlanır.
3. **visual-artist:** durum görselleri (bekleme, aktif, kapanmak üzere/engelli) ve gerekiyorsa VFX.
4. **gameplay-engineer:** bölümleri kurar; zincir, menü ve her bölümün çözüm ve yanlış deneme testleri.
5. **qa-verifier:** fark incelemesi, kurallar, testler, yatay/portre görüntüler ve batch ölçümü.
6. **Commit:** blok başına bir commit, sonra görev panosu güncellenir.

Unity kullanan ajanlar sırayla çalışır. level-designer bir sonraki bloğun notlarını paralel yazabilir. "All Levels" builder'ları birer birer ve yalnız yeni sahnelerde çalıştırılır.

**Sıra:**
- P0: menü sayfalama
- M1 bloğu (16–18)
- M2 bloğu (19–21)
- M3 bloğu (22–23)
- birleşimler (24–26)
- birleşimler (27–30)

Toplam 6 commit grubu.

## Kullanıcı kararı gereken noktalar
1. Üç mekanik bu üçü mü olsun? Alternatifler: tek yönlü karo, konveyör, sıralı kilit.
2. Işınlayıcı rengi menekşe olabilir mi? Çiftler şekille eşleşir.
3. Otomatik çalışırken onay kapıları: tasarımlar ve commit/push için her blokta durulsun mu, yoksa kesintisiz mi devam edilsin?
