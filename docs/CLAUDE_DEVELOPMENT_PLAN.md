# Geliştirme planı

| Faz | Kapsam | Durum |
|---|---|---|
| 1 | Solution, tema, ana pencere, navigasyon, SQLite, EF Core | Tamam |
| 2 | Modbus TCP sürücüsü, blok okuma, veri dönüşümü, bağlantı durumu, canlı veri, işaretli simülatör, marka ayarları | Yazıldı, gerçek PLC testi bekliyor |
| 3 | Makine, PLC, tag, enerji eşleştirme düzenleme ekranları | Tamam |
| 4 | Ekran tasarımcısı, yayınlanan ekranın makine sayfasında gösterilmesi | Tamam |
| 5 | Ana sayfa grafikleri, KPI düzeni | Kod var, doğrulanmadı (T09 Result yok) |
| 6 | Makine ekranlarının kalanı: çalışma ve duruş süreleri, üretim göstergeleri, vana, silo, konveyör simgeleri | Kod var, doğrulanmadı (T01 Result yok) |
| 7 | Olay geçmişi ekranı, örnekleme, özetler, trend göstergesinin kalıcı geçmişi (şimdi bellekte, program kapanınca silinir), taşma ve eksik veri yönetimi, ham örnekler için saklama süresi (SQLite dosyası sınırsız büyümemeli) | Kod var, doğrulanmadı (T02-T06 Result yok) |
| 8 | Excel, PDF, yazdırma, şablonlar | Kod var, doğrulanmadı (T10-T11 Result yok) |
| 9 | Alarm, duruş, ton başına enerji, maliyet, vardiya, kullanıcılar (marka ayarı yalnızca yöneticiye açılacak) | Kod var, doğrulanmadı (T08, T12, T13, T15 Result yok) |
| 10 | Uzun süreli test, yedekleme, kurulum paketi | Kısmen: yedekleme tamam (T14 Result). Uzun süreli test ve kurulum paketi açık |

Not: Faz 5-9'daki işler `tasks/done/` içinde ama Result bloğu yok; blokları "BLOCKED" olarak kalmış. Derleme ve testleri doğrulanmış sayılmaz.

## Kalanlar

- Üretim tonajı ve ton başına enerji: PLC register adresi gerekli. Kaynağı yok, adres uydurulmaz (Faz 9)
- Maliyet hesabı (Faz 9)
- Kullanıcılar ve roller (Faz 9)
- Ana sayfa düzen editörü (Faz 5 KPI düzeni)
- Uzun süreli test (Faz 10)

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
