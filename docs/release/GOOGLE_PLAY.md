# Google Play yayın rehberi

Mağaza metinleri `STORE_LISTING.md`, görseller `store/`, web sitesi dosyaları `site/` içinde. Kurallar 29 Aralık 2026'da Google'ın sayfalarından kontrol edildi.

## 1. İmza anahtarı (bir kez, siz yaparsınız)

1. Unity: Edit > Project Settings > Player > Android > Publishing Settings > Keystore Manager > Keystore > Create New > Anywhere.
2. Dosyayı proje klasörünün **dışına** kaydedin, örneğin `E:/Unity Keys/kidaled-upload.keystore`. Git'e asla girmemeli.
3. Güçlü bir şifre belirleyin. Alias: `temporalecho`, Validity: 50, ad: Kidaled.
4. Dosyayı iki ayrı yere yedekleyin (örneğin USB bellek ve bulut). Şifreyi bir parola yöneticisine yazın.
5. Play Console'da **Play App Signing** açık kalsın. Yükleme anahtarı kaybolursa Google sıfırlayabilir.

Unity şifreleri kapanınca unutur; sürüm almadan önce Publishing Settings'te yeniden girilir.

## 2. Sürüm alma

| Menü (Temporal Echo > Release) | Ne için | Bölümler | Reklam |
|---|---|---|---|
| **Build Test Version (phone, all levels open)** | Kendi telefonunuz | Hepsi açık | Deneme |
| **Build Release (closed test, test ads)** | Google Play kapalı test | Sırayla açılır | Deneme |
| **Build Release (live ads)** | Google Play yayın | Sırayla açılır | Gerçek |

Test sürümü şifre istemez, telefonda "Temporal Echo TEST" adıyla yayın sürümünün yanında durur (`com.kidaled.temporalecho.test`) ve `Builds/Test/TemporalEcho-test.apk` dosyasına yazılır. Google Play'e yüklenmez.

Yayın paketleri `Builds/GooglePlay/` içine yazılır. Her başarılı derlemeden sonra sürüm kodu bir artar. Gerçek reklamlı sürüm, kimlikler ve gizlilik adresi `Assets/Scripts/Ads/AdIds.cs` içine yazılmadan alınamaz. Bunların dışındaki bütün derlemeler Google'ın test reklamlarını kullanır.

## 3. Web sitesi

Gerekli, çünkü mağaza gizlilik politikası adresi, AdMob da `app-ads.txt` ister.

1. GitHub'da `<kullanıcı adı>.github.io` adlı **herkese açık** bir depo açın. `app-ads.txt` alan adının kökünde durmalı, bu yüzden depo adı tam olarak bu olmalı.
2. `site/privacy.html` ve `site/app-ads.txt` dosyalarını köke koyun.
3. `privacy.html` içinde `[DATE]` ve `[CONTACT EMAIL]` yerlerini doldurun. E-posta herkese görünür; oyun için ayrı bir adres kullanın.
4. `app-ads.txt` içindeki `pub-XXXXXXXXXXXXXXXX` yerine AdMob yayıncı numaranızı yazın.
5. Site adresini Play Console'da mağaza iletişim bilgilerine girin.

## 4. AdMob

1. admob.google.com hesabı açın, Temporal Echo'yu Android uygulaması olarak ekleyin.
2. Bir **Interstitial** reklam birimi oluşturun.
3. Uygulama kimliğini (`~` içerir) ve reklam birimi kimliğini (`/` içerir) `AdIds.cs` içindeki `LiveApp` ve `LiveInterstitial` alanlarına yazın.
4. Privacy & messaging > European regulations: mesajı oluşturup **yayınlayın**. Yayınlanmadan oyunda izin penceresi çıkmaz.
5. Yayındaki oyunda kendi reklamlarınıza dokunmayın.

Oyundaki kural: Bölüm 1–3'te ve eğitimde reklam yok; sonra en az 3 bölüm ve 150 saniye arayla, sonuç ekranında bir tuşa basınca. Başarısız denemeler sayacı ilerletmez, ama süresi gelmiş reklam o ekrandan sonra da çıkabilir. Değerler `InterstitialSchedule.cs` içinde.

## 5. Play Console beyanları

Görseller: `feature_graphic_1024x500.png`, `icon_512.png`, ekran görüntüleri `screenshot_1`–`8` numara sırasıyla.

| Form | Yanıt |
|---|---|
| Uygulama türü | Oyun, Bulmaca, ücretsiz |
| Reklam içeriyor mu | Evet |
| Giriş gerekiyor mu | Hayır, bütün özellikler açık |
| Hedef yaş | 13–15, 16–17, 18+. 13 yaş altını seçmeyin; çocuk kuralları (Families) devreye girer |
| Reklam kimliği | Evet, amaç: reklam. İzin AdMob eklentisiyle geliyor |
| İçerik derecelendirmesi (IARC) | Şiddet, korku, cinsellik, kumar, küfür, uyuşturucu, kullanıcı iletişimi: yok |
| Haber, sağlık, finans, resmî kurum | Hayır |

**Veri Güvenliği** (Google Mobile Ads SDK 25.6.0'ın kendi bildirimine göre):

| Veri | Toplanır | Paylaşılır | Amaç |
|---|---|---|---|
| Yaklaşık konum (IP'den) | Evet | Evet | Reklam, analiz, sahtecilik önleme |
| Uygulama etkileşimleri | Evet | Evet | Reklam, analiz, sahtecilik önleme |
| Çökme kayıtları, tanılama | Evet | Evet | Reklam, analiz, sahtecilik önleme |
| Cihaz veya diğer kimlikler | Evet | Evet | Reklam, analiz, sahtecilik önleme |

Aktarımda şifreleniyor: evet. Hesap oluşturma: yok. Oyun ilerlemesi yalnızca cihazda durduğu için "toplanan veri" sayılmaz. Eklenti güncellenirse bu tabloyu yeniden kontrol edin.

## 6. Kapalı test

13 Kasım 2023'ten sonra açılan bireysel hesaplarda **en az 12 testçi, kesintisiz 14 gün** katılmış olmalı. Ayrılıp dönen testçinin süresi baştan başlar.

- [ ] 16–20 kişi bulun. Hepsinin Android telefonu ve Google hesabı olmalı.
- [ ] Google Groups'ta bir grup açın, testçi listesine bu grubu ekleyin.
- [ ] Test reklamlı AAB'yi Closed testing'e yükleyin, katılım bağlantısını gönderin.
- [ ] 1. gün: herkesin katıldığını Play Console'dan doğrulayın. Sayaç 12 kişiyle başlar.
- [ ] 3. gün: ilk izlenimleri sorun.
- [ ] 5–7. gün: gelen sorunları düzelten 1. güncelleme.
- [ ] 10–12. gün: 2. güncelleme.
- [ ] 14. gün: Android vitals'ta çökme ve donma oranlarını kontrol edin.

**Testçi mesajı:**

> Merhaba! Temporal Echo adlı bulmaca oyunumu test ediyorum. Bağlantıdan katılıp oyunu Play Store'dan indirir misin? Google'ın kuralı gereği 14 gün testten çıkmaman gerekiyor. İki üç günde bir birkaç bölüm oynaman yeterli. Reklamlar deneme reklamı.

**Testçilere sorular:**

1. Hangi bölümde takıldın? Çözünce adil geldi mi?
2. CLONE düğmesinin ne yaptığını eğitimden anladın mı?
3. Süre seni sıkıştırdı mı?
4. Kaydırma istediğin yöne gitti mi?
5. Takılma, ısınma veya kapanma oldu mu? Telefon modelin ne?
6. Reklamların sıklığı rahatsız etti mi?

## 7. Üretim başvurusu

Google üç başlıkta soru sorar. Test sırasında şunları not edin:

- **Kapalı test:** testçileri nasıl bulduğunuz, hangi bölümlere kadar oynadıkları, geri bildirimi nasıl topladığınız ve özeti.
- **Oyun:** hedef kitle (13 yaş üstü bulmaca oyuncuları), farkı (oyuncu geçmiş turlarıyla birlikte çalışır), ilk yıl beklenen indirme aralığı.
- **Hazırlık:** testten sonra neleri değiştirdiğiniz ve hazır olduğuna nasıl karar verdiğiniz. Sayı verin: düzeltilen sorun, sürüm, çökme oranı.

İnceleme genelde 7 gün veya daha kısa sürer. Onaydan sonra gerçek reklamlı AAB'yi yükleyin ve yayını önce kullanıcıların bir kısmına açın.

## Yayından önce

- [ ] Bütün bölümleri gerçek telefonda bir kez oynayın.
- [ ] `AdIds.cs` dolu, gizlilik adresi açılıyor.
- [ ] İzin penceresi AB test ayarıyla bir kez görüldü.
