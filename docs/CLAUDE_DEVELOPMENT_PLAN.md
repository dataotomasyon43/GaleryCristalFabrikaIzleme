# Geliştirme planı

| Faz | Kapsam | Durum |
|---|---|---|
| 1 | Solution, tema, ana pencere, navigasyon, SQLite, EF Core | Tamam |
| 2 | Modbus TCP sürücüsü, blok okuma, veri dönüşümü, bağlantı durumu, canlı veri, işaretli simülatör, marka ayarları | Yazıldı, gerçek PLC testi bekliyor |
| 3 | Makine, PLC, tag, enerji eşleştirme düzenleme ekranları | Tamam |
| 4 | Ekran tasarımcısı, yayınlanan ekranın makine sayfasında gösterilmesi | Tamam |
| 5 | Ana sayfa grafikleri, KPI düzeni | Tamam: derleme ve testler geçti (18.12.2026), ekranda görsel kontrol bekliyor |
| 6 | Makine ekranlarının kalanı: çalışma ve duruş süreleri, üretim göstergeleri, vana, silo, konveyör simgeleri | Tamam: derleme ve testler geçti (18.12.2026), ekranda görsel kontrol bekliyor |
| 7 | Olay geçmişi ekranı, örnekleme, özetler, trend göstergesinin kalıcı geçmişi (şimdi bellekte, program kapanınca silinir), taşma ve eksik veri yönetimi, ham örnekler için saklama süresi (SQLite dosyası sınırsız büyümemeli) | Tamam: derleme ve testler geçti (18.12.2026), ekranda görsel kontrol bekliyor |
| 8 | Excel, PDF, yazdırma, şablonlar | Tamam: derleme ve testler geçti (18.12.2026), ekranda görsel kontrol bekliyor |
| 9 | Alarm, duruş, ton başına enerji, maliyet, vardiya, kullanıcılar (marka ayarı yalnızca yöneticiye açılacak) | Tamam: derleme ve testler geçti (18.12.2026), ekranda görsel kontrol bekliyor |
| 10 | Uzun süreli test, yedekleme, kurulum paketi | Kısmen: yedekleme (T14) ve Velopack kurulum/elle güncelleme tamam. Uzun süreli test açık |
| 11 | Mobil takip: toplayıcıdan Firebase'e yayın, Ayarlar > Mobil, telefon uygulaması (PWA) | Planlandı: T22-T26 (`tasks/`), kararlar ve saha testi (T27) [MOBIL.md](MOBIL.md) |

Not: Faz 5-9 görevlerinin dosyalarında "BLOCKED" yazıyor çünkü ajanlar build.ps1 çalıştıramadı. 18.12.2026 tarihinde build.ps1 elle çalıştırıldı, derleme ve tüm testler geçti.

## Kalanlar

T17 PDF dışa aktarım, T18 maliyet, T19 üretim analizi (üretim sayacı tag'i Ayarlar'dan seçilir, adres uydurulmaz), T20 kullanıcılar ve roller, T21 ana sayfa KPI düzeni bitti; 18.12.2026 build.ps1 ile derleme ve tüm testler geçti. Ekranda görsel kontrol bekliyor.

- T28 hazır rapor şablonları ve T29 ana sayfa tasarımcısı bitti; 30.12.2026 derleme ve testler geçti, ekranda görsel kontrol bekliyor
- Gerçek PLC ile saha testi (Faz 2)
- Uzun süreli test (Faz 10)
- Mobil takip (Faz 11): sırayla T22, T23, T24, T25, T26; ardından elle T27 saha testi. Önce [MOBIL.md](MOBIL.md) okunur

## Faz 2 saha testi

1. Ayarlar > PLC bağlantıları: merkezi PLC'nin IP'sini gir
2. `D21000` oku, HMI'daki Feldspat Toplam kWh ile karşılaştır. Eşleşen satır word sırasını ve ölçeği kesinleştirir
3. `D20000` (gaz), `D1000` (akım), `D2000` (gerilim), `M0` (çalışıyor) için tekrarla
4. "Bu PLC'den veri oku"yu aç, ana sayfayı HMI ile karşılaştır
5. PLC'nin ağ kablosunu çek, 15 saniye içinde değerlerin "eski" olduğunu ve kablo takılınca düzeldiğini gör

## Kurallar

- Register adresi uydurulmaz; kaynağı olmayan tag eklenmez
- PLC programı değiştirilmez, PLC'ye yazılmaz
- Her fazda build 0 uyarı, bütün testler yeşil
