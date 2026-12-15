# Geliştirme planı

| Faz | Kapsam | Durum |
|---|---|---|
| 1 | Solution, tema, ana pencere, navigasyon, SQLite, EF Core | Tamam |
| 2 | Modbus TCP sürücüsü, blok okuma, veri dönüşümü, bağlantı durumu, canlı veri, işaretli simülatör, marka ayarları | Yazıldı, gerçek PLC testi bekliyor |
| 3 | Makine, PLC, tag, enerji eşleştirme düzenleme ekranları | Tamam |
| 4 | Ekran tasarımcısı | Sırada |
| 5 | Ana sayfa grafikleri, KPI düzeni | |
| 6 | Dinamik makine ekranları | |
| 7 | Olay geçmişi ekranı (önce: ayar değişince bütün PLC okumaları yeniden başlıyor ve fazladan "bağlandı" olayı yazılıyor, yalnızca değişen PLC yeniden başlatılmalı), örnekleme, özetler, taşma ve eksik veri yönetimi, ham örnekler için saklama süresi (SQLite dosyası sınırsız büyümemeli) | |
| 8 | Excel, PDF, yazdırma, şablonlar | |
| 9 | Alarm, duruş, ton başına enerji, maliyet, vardiya, kullanıcılar (marka ayarı yalnızca yöneticiye açılacak) | |
| 10 | Uzun süreli test, yedekleme, kurulum paketi | |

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
