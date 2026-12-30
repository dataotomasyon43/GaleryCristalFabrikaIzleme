# Mobil takip: kararlar ve görüşme özeti

Bu dosya 23-24.12.2026 tarihli planlama görüşmesinin özetidir. Yeni bir oturum veya başka bir hesap yalnızca bu dosyayı
ve `tasks/T22..T26` dosyalarını okuyarak devam edebilir. **Repo herkese açıktır:** şifre, kullanıcı e-postası ve müşteri verisi yazılmaz.

**Durum (24.12.2026):** Planlandı, kod yazılmadı.

## Görüşmenin akışı

| Konu | Sonuç |
|---|---|
| Müşteri fabrikayı telefondan izlemek istiyor | Salt okunur mobil web uygulaması (PWA). Ayrı Android/iOS uygulaması yok |
| Sadece fabrika içi mi, dışarıdan da mı? | Firebase üzerinden, dışarıdan da çalışacak. Yerel ağda web sunucusu seçeneği elendi |
| Fabrika PC'sinin ağı | 2 Ethernet: biri makinelere, diğeri fabrika sunucusu üzerinden internete. Firebase erişimi sahada **henüz denenmedi** |
| Yayını hangi süreç yapacak? | Toplayıcı (`FactoryMonitor.Background`). Program penceresi kapalıyken de telefon güncel kalır |
| Hangi veriler gidecek? | Koda gömülmez; Ayarlar > Mobil'de tikle seçilir. Varsayılan liste aşağıda |
| Kim devam edecek? | Görevler repoda; başka hesaptan sürdürülecek |

## Mimari

```
PLC'ler ── FactoryMonitor.Background ── SQLite
                    └─ MobilePublishWorker ── HTTPS (yalnızca dışarı) ── Firebase Realtime Database ── telefon (PWA)
```

- Telefondan PLC'ye veya fabrika PC'sine giden yol yoktur. Komut, ayar, alarm onayı yok.
- Port açılmaz, sabit IP ve VPN gerekmez.
- 10 saniyede bir gönderilir. Kaynak, ana sayfayla aynıdır: `IDashboardService.GetSnapshotAsync`.
- Telefon 30 saniye yeni veri görmezse "Bağlantı yok, son veri HH:mm" yazar; eski değer canlı gibi gösterilmez.
- Simülasyon verisi varsayılan olarak gönderilmez.
- Ham geçmiş PC'de kalır; buluta anlık değer, günlük toplam (son 30 gün) ve aktif alarmlar gider.
- Mobil yayın varsayılan olarak **kapalıdır**.

## Gönderilecek veriler

| Yer | Varsayılan açık | Varsayılan kapalı |
|---|---|---|
| Fabrika geneli | Anlık güç, bugün ve bu ay elektrik/gaz, çalışan makine sayısı | Diğer toplamlar (önceki gün, önceki ay ...) |
| Her makine | Çalışıyor/durdu, anlık güç, ortalama akım, bugün ve bu ay elektrik | Faz akımları, gerilimler, sayaç toplamı, diğerleri |
| Gaz sayacı olan makine | Bugün ve bu ay gaz | Bu saat, önceki gün, diğerleri |
| Makinenin kendi PLC'si | - | Eklenen bütün tag'ler |
| Üretim | - | Ton, kWh/ton, çalışma/duruş süresi (ticari bilgi) |
| Grafik ve alarm | Son 30 gün günlük tüketim, aktif alarmlar | - |

- PLC adresi tanımlı olmayan ölçüm listede gri durur. Adres uydurulmaz.
- Tiki kaldırılan veri buluttan da silinir.
- Kişiye göre farklı veri gösterme ilk sürümde yok.

## Firebase veri yapısı

```
/live                      her gönderimde tamamı yenilenir (PUT)
  schema: 1, sentAt: <sunucu zamanı>, intervalSec: 10
  features: { daily: true, alarms: true }   telefonda hangi sayfaların görüneceği
  factory:  { values: [ { key, title, value, unit, decimals, quality } ] }
  machines: { "<id>": { name, icon, sort, state: running|stopped|unknown, values: [ ... ] } }
/daily/<yyyy-MM-dd>/<makineId>   { kwh, gas, coverage }   Europe/Istanbul günü, son 30 gün
/alarms/<olayId>           { machine, severity, message, raisedAt }   yalnızca aktif olanlar
/viewers/<uid>: true       izleyebilenler, yalnızca Firebase konsolundan eklenir
/publishers/<uid>: true    yazabilen toplayıcı hesabı, yalnızca konsoldan eklenir
```

Telefon `values` listesini geldiği gibi çizer; yeni veri açılınca mobil uygulama değişmez.

## Güvenlik

- Okuma yalnızca `/viewers`, yazma yalnızca `/publishers` listesindeki hesaplara açıktır. Giriş yapmış olmak tek başına yetmez.
- Toplayıcı kısıtlı bir e-posta/şifre hesabıyla girer. Servis hesabı anahtarı (JSON) **kullanılmaz**: bütün projeye yetki verir.
- Şifre SQLite'ta Windows DPAPI (LocalMachine) ile şifreli saklanır. Başka PC'ye taşınan yedekte yeniden girilir.
- Kimlik belirteci URL'de taşındığı için istek adresleri loga yazılmaz.

## Elle yapılacaklar (kod değil)

1. Data Otomasyon hesabında Firebase projesi aç, Realtime Database'i `europe-west1` bölgesinde, kilitli kipte oluştur.
2. Authentication > Email/Password aç; kullanıcıların kendi hesabını açmasını (sign-up) kapat.
3. Bir yayıncı hesabı ve izleyici hesapları oluştur; UID'lerini `/publishers` ve `/viewers` altına `true` olarak ekle.
4. T22'deki kuralları yayınla.
5. Müşteriden verinin buluta çıkması için yazılı onay al.

Müşteriye sorulacak: Telefondan kimler bakacak? Üretim tonajı görünsün mü? Makine PLC'lerinden mutlaka istenen değer var mı?
Cevaplar kodlamayı bekletmez, yalnızca tikleri değiştirir.

## Fabrika PC'sinde ağ kontrolü

- Makine kartı: sabit IP, ağ geçidi ve DNS **boş**. İnternet kartının ayarı değişmez.
- İki ağ aynı IP bloğundaysa Windows PLC'yi yanlış kartta arayabilir; blok değiştirilir veya PLC'lere rota eklenir.
- Ağ köprüsü ve İnternet bağlantı paylaşımı kapalı olmalı.
- 443 çıkış izni: `*.googleapis.com`, `*.firebasedatabase.app`, `*.firebaseio.com`.

```powershell
Get-NetIPConfiguration
netsh winhttp show proxy
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
'https://identitytoolkit.googleapis.com','https://securetoken.googleapis.com','https://test.europe-west1.firebasedatabase.app/.json' | ForEach-Object { $u=$_; try { $r=Invoke-WebRequest $u -UseBasicParsing -TimeoutSec 10; "$u -> $($r.StatusCode)" } catch { if ($_.Exception.Response) { "$u -> $([int]$_.Exception.Response.StatusCode)" } else { "$u -> ULASILAMADI: $($_.Exception.Message)" } } }
```

404 veya 200: büyük ihtimalle yol açık. 403 veya 407: muhtemelen filtre ya da proxy engelliyor.

## T27: saha testi (elle, T22-T26 bittikten sonra)

- [ ] Program penceresi kapalıyken telefondaki değerler güncelleniyor
- [ ] Telefondaki değerler ana sayfayla aynı
- [ ] İnternet kablosu çekilince 30 saniye içinde "Bağlantı yok" çıkıyor, PLC okuma etkilenmiyor
- [ ] Kablo takılınca kendiliğinden düzeliyor
- [ ] PC yeniden başlayınca yayın kendiliğinden başlıyor
- [ ] `/viewers` listesinde olmayan hesap hiçbir veri göremiyor; izleyici hesabı yazamıyor
- [ ] Tiki kaldırılan veri telefondan ve veritabanından kalkıyor

## Sonraki aşama

Alarm ve duruş bildirimi (push). Sunucu tarafı ve muhtemelen ücretli Firebase planı gerektirir; ayrıca planlanacak.
