# Mimari

```
Makine PLC'leri ─┐
                 ├─ FactoryMonitor.Background (toplayıcı süreci) ── SQLite dosyası ── FactoryMonitor.App (WPF)
Enerji PLC (AS) ─┘        Communication + Historian                              yalnızca okur
```

Arayüz PLC'ye hiç bağlanmaz. Servis, uygulama kapalıyken de veri toplar.

| Proje | Sorumluluk | Bağımlılık |
|---|---|---|
| Core | Entity, enum, arayüzler, veri kalitesi ve fabrika takvimi | yok |
| Application | Dashboard servisi, doğrulama kuralları | Core |
| Infrastructure | EF Core, SQLite, kurulum kipi, log | Application |
| Communication | PLC sürücüleri, polling (Faz 2) | Core |
| Historian | Örnekleme, özetleme (Faz 7) | Core |
| Reporting | Excel, PDF (Faz 8) | Core |
| Designer | Gösterge çizimi, ekran görünümü ve tasarım yüzeyi | Core, Application |
| Background | Veri toplayıcı (servis veya arka plan süreci) | Communication, Historian, Infrastructure |
| App | WPF arayüzü | Application, Infrastructure |

## Kararlar

**.NET 10 LTS.** .NET 11 çıktı, ancak 7/24 çalışan sistem için uzun destekli sürüm seçildi. Paketler 10.x serisinde tutulur.

**Canlı veri `live_values` tablosu üzerinden akar.** Servis tag başına tek satır günceller, arayüz 2 saniyede bir okur.
Ayrı mesajlaşma altyapısı gerektirmez.

**Veri kalitesi değerle birlikte taşınır** (`Reading`). `IsValid` yalnızca kalite iyiyse ve değer 15 saniyeden yeniyse doğrudur.
Bütün ekranlar ölçümü `ReadingDisplay` kontrolüyle gösterir; eski değer soluk ve saat simgeli görünür.

**Simülasyon verisi satır düzeyinde işaretlidir** (`is_simulated`). Tek bir simüle değer bile varsa ekranın üstünde uyarı çıkar.

**Zaman UTC saklanır**, saat/gün/hafta/ay sınırları Europe/Istanbul'a göre `FactoryCalendar` ile hesaplanır. Hafta pazartesi başlar.

**Tanımlar veritabanındadır.** `Seed/initial-config.json` yalnızca boş veritabanına bir kez yüklenir.

**Makine silinmez.** Geçmişi olan makinenin silinmesini yabancı anahtarlar engeller; pasife alınır.

**Veritabanı SQLite'tır.** Programın kurulacağı fabrika PC'sinde program kurma kısıtlı olduğu için PostgreSQL yerine seçildi.
Tek dosyadır, sunucu gerektirmez. WAL kipi sayesinde toplayıcı yazarken arayüz okur; elektrik kesintisinde dosya bozulmaz.
Bedeli: veriye yalnızca bu bilgisayardan erişilir ve dosya ağ klasöründe duramaz. Başka PC'lerden izleme gerekirse
toplayıcıya salt okunur bir web arayüzü eklemek, veritabanını paylaşmaktan doğru olur.

**Üç kurulum kipi vardır** (`Installation`, `mode.txt`): `service` (yönetici, Windows servisi), `user` (yetkisiz, oturum açılınca
başlar), `portable` (zip). Servis dışındaki kiplerde arayüz, toplayıcı çalışmıyorsa onu başlatır. `collector.lock` dosyası
ikinci toplayıcının çalışmasını engeller.

**Tablo adları snake_case** (`plc_tags`). SQL araçlarında tırnak gerektirmez.

Zamanlar UTC, 1970'ten beri milisaniye olarak tamsayı saklanır.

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

**Marka veritabanındadır.** `branding.json` yerel kopyası veritabanı kapalıyken kullanılır.

**Güncellemeyi toplayıcı yapar.** Servis kipinde LocalSystem olarak, kullanıcı kipinde kendi klasörüne kurduğu için yönetici onayı gerekmez. Paket GitHub Releases'ten iner, SHA-256 özeti
doğrulanır ve normal kullanıcının yazamadığı program klasöründe tutulur. Arayüz ile servis veri klasöründeki `update`
dosyalarıyla haberleşir; oradan adres veya dosya yolu okunmaz.

**Enerji eşleştirmesi adresle yapılır.** Kullanıcı her ölçüm için PLC, adres, veri tipi ve ölçek seçer; tag kendiliğinden oluşur.
Kaynak PLC değişse de aynı tag kullanılır, geçmiş kopmaz. Kaldırılan ölçümün tag'i silinmez, yalnızca okunmaz.

**Makinenin kendi çalışma biti önceliklidir** (`machine_tag_mappings`). Tanımlı değilse veya okunamıyorsa akımdan türetilen bit kullanılır.

**Geçmişi olan tag ve PLC silinemez**, okunması kapatılır.

**Siemens S7** kendi sürücüsüyle okunur (`S7Reader`, yalnızca Read Var). Snap7 sunucusuyla karşılaştırılarak denendi, gerçek CPU'da denenmedi.

**Makine ekranları** `WidgetCatalog`'daki türlerden oluşur. Düzenleme mantığı (`ScreenEditor`) arayüzden bağımsızdır; her adım
değişmez bir liste üretir, geri alma eski listeye döner. Çizim tek yerdedir (`WidgetPainter`), tasarımcı ve makine sayfası aynı çizimi kullanır.
Ekran 1600x900 birimdir, monitöre orantılı sığar. Yayınlanan her tasarım yeni sürümdür, son 20 eski sürüm saklanır.

**Yeni gösterge türü eklemek:** `WidgetCatalog.Definitions` içine bir satır, `WidgetPainter` içine bir çizim. Veritabanı değişmez.

**Reddedilen blok bölünür.** PLC bir blok isteğini reddederse tag'ler tek tek okunur; yalnızca hatalı adres "okunamadı" olur.

**Ayar değişince yalnızca ilgili PLC'nin** okuması yeniden başlar.

## Tema

`Themes/Colors.xaml` tek renk kaynağıdır. Sözlükler `App.xaml` içinde sırayla yüklenir; iç içe birleştirme
WPF'te şablon içindeki `StaticResource` aramalarını bozduğu için kullanılmaz.
