# Mimari

```
Makine PLC'leri ─┐
                 ├─ FactoryMonitor.Background (Windows servisi) ── PostgreSQL ── FactoryMonitor.App (WPF)
Enerji PLC (AS) ─┘        Communication + Historian                              yalnızca okur
```

Arayüz PLC'ye hiç bağlanmaz. Servis, uygulama kapalıyken de veri toplar.

| Proje | Sorumluluk | Bağımlılık |
|---|---|---|
| Core | Entity, enum, arayüzler, veri kalitesi ve fabrika takvimi | yok |
| Application | Dashboard servisi, doğrulama kuralları | Core |
| Infrastructure | EF Core, PostgreSQL, ayar saklama, log | Application |
| Communication | PLC sürücüleri, polling (Faz 2) | Core |
| Historian | Örnekleme, özetleme (Faz 7) | Core |
| Reporting | Excel, PDF (Faz 8) | Core |
| Designer | Ekran tasarımcısı (Faz 4) | Core |
| Background | Windows servisi | Communication, Historian, Infrastructure |
| App | WPF arayüzü | Application, Infrastructure |

## Kararlar

**.NET 10 LTS.** .NET 11 çıktı, ancak 7/24 çalışan sistem için uzun destekli sürüm seçildi. Paketler 10.x serisinde tutulur.

**Canlı veri `live_values` tablosu üzerinden akar.** Servis tag başına tek satır günceller, arayüz 2 saniyede bir okur.
Ayrı mesajlaşma altyapısı gerektirmez, birden fazla izleme PC'si aynı anda bağlanabilir.

**Veri kalitesi değerle birlikte taşınır** (`Reading`). `IsValid` yalnızca kalite iyiyse ve değer 15 saniyeden yeniyse doğrudur.
Bütün ekranlar ölçümü `ReadingDisplay` kontrolüyle gösterir; eski değer soluk ve saat simgeli görünür.

**Simülasyon verisi satır düzeyinde işaretlidir** (`is_simulated`). Tek bir simüle değer bile varsa ekranın üstünde uyarı çıkar.

**Zaman UTC saklanır**, saat/gün/hafta/ay sınırları Europe/Istanbul'a göre `FactoryCalendar` ile hesaplanır. Hafta pazartesi başlar.

**Tanımlar veritabanındadır.** `Seed/initial-config.json` yalnızca boş veritabanına bir kez yüklenir.

**Makine silinmez.** Geçmişi olan makinenin silinmesini yabancı anahtarlar engeller; pasife alınır.

**Parola** DPAPI ile makine kapsamında şifrelenir. Bu bilgisayarda oturum açabilen bir kullanıcı çözebilir;
uygulama için yetkisi sınırlı ayrı bir PostgreSQL kullanıcısı önerilir.

**Tablo adları snake_case** (`plc_tags`). psql ve Grafana'da tırnak gerektirmez.

Örnek tablolarının anahtarı (kaynak, zaman) olduğundan ileride TimescaleDB'ye geçiş şema değişikliği istemez.

**Modbus istemcisi salt okunurdur.** `IPlcReader` yalnızca FC 01-04 içerir; projede yazma kodu yoktur.

**Her PLC'nin kendi döngüsü vardır** (`PlcPoller`). Kopan PLC diğerlerini durdurmaz. "Bağlandı" ancak PLC ilk yanıtı
verdikten sonra yazılır. PLC bir adresi reddederse yalnızca o bloktaki tag'ler "geçersiz" olur.

**Yakın adresler tek istekte okunur**: 16 register'a kadar boşluk birleştirilir, istek başına en çok 100 register.

| Grup | Periyot |
|---|---|
| Dijital durum | 1 sn |
| Analog | 2 sn |
| Enerji | 3 sn |
| Gaz | 5 sn |
| Yavaş (eşikler) | 10 sn |

**Bağlantı testi servis üzerinden yapılır.** Arayüz isteği `collector_commands` tablosuna yazar, servis okuyup yanıtlar.
Ayar değişiklikleri 5 saniye içinde, servis yeniden başlatılmadan uygulanır.

**Marka veritabanındadır**, bütün izleme PC'lerinde aynıdır. `branding.json` yerel kopyası veritabanı kapalıyken kullanılır.

**Güncellemeyi servis yapar** (LocalSystem), bu yüzden yönetici onayı gerekmez. Paket GitHub Releases'ten iner, SHA-256 özeti
doğrulanır ve normal kullanıcının yazamadığı program klasöründe tutulur. Arayüz ile servis `ProgramData\MYG\FactoryMonitor\update`
dosyalarıyla haberleşir; oradan adres veya dosya yolu okunmaz.

**Aynı veritabanında tek toplayıcı çalışır.** İkinci PC'ye kurulan servis PostgreSQL kilidini bekler, PLC iki kez okunmaz.

## Tema

`Themes/Colors.xaml` tek renk kaynağıdır. Sözlükler `App.xaml` içinde sırayla yüklenir; iç içe birleştirme
WPF'te şablon içindeki `StaticResource` aramalarını bozduğu için kullanılmaz.
