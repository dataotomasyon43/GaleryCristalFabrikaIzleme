# Galery Cristal Fabrika İzleme

Fabrikadaki makinelerin çalışma durumunu, elektrik ve gaz tüketimini izleyen WPF uygulaması ve veri toplama servisi.

**Durum:** Faz 1 ve 2 tamam. PLC haberleşmesi sahte Modbus sunucusuyla test edildi, gerçek PLC'de henüz denenmedi.

## Sayfalar

- **Ayarlar > Veri saklama:** her gün 03:00'ten sonra otomatik yedek, son yedeklerin listesi, "Şimdi yedekle" ve "Klasörü aç". Geri yükleme otomatik değil. Donanımda doğrulanmadı.

## Kurulum

Veritabanı programın içindedir (SQLite), ayrıca bir şey kurulmaz. Releases sayfasından:

| Dosya | Ne zaman |
|---|---|
| `GaleryCristalFabrikaIzleme-win-Setup.exe` | Normal kurulum. Yönetici yetkisi istemez, kullanıcının klasörüne kurulur, masaüstü ve başlat menüsü kısayolu açar |
| `GaleryCristalFabrikaIzleme-win-Portable.zip` | Kurulum tamamen engelliyse. Klasöre çıkarılıp `GaleryCristalFabrikaIzleme.exe` çalıştırılır |

Veri toplayıcı program açılınca arka planda başlar ve program kapansa da çalışmaya devam eder.

Güncelleme kendiliğinden yapılmaz: **Ayarlar > Güncelleme > Güncellemeleri denetle**. Yeni sürüm varsa indirilir,
**Güncelle ve yeniden başlat** ile kurulur. İnternetsiz PC'de yeni Setup dosyası eskisinin üzerine çalıştırılır.
Ayarlar ve veriler korunur. Yedek: **Ayarlar > Veri saklama > Yedek al**.

## Yeni makine ekleme

1. **Ayarlar > Makine yönetimi > Makine ekle**: ad ve simge
2. Aynı sayfada **PLC ekle**: PLC modeli, IP, port. "Oku" ile deneyin
3. PLC satırındaki **Adresler**: okunacak adresleri ekleyin
4. **Enerji kaynakları** ve **Gaz sayaçları**: her ölçümün PLC'sini, adresini, veri tipini ve ölçeğini seçin
5. Makinenin kendi çalışma biti varsa **Makine yönetimi > Çalışıyor bilgisi** alanından seçin

## Makine ekranı tasarlama

1. **Ayarlar > Ekran tasarımcısı > Tasarla**
2. **Hazır ekran oluştur** ile başlayın veya soldan gösterge sürükleyin
3. Göstergeye tıklayıp sağdan tag, başlık, renk ve alarm sınırlarını seçin
4. **Önizleme** ile bakın, **Yayınla** ile makine sayfasına alın. Yayınlanana kadar makine ekranı değişmez

Benzer makinelerde **Başka makineden kopyala** ekranı alır ve bağlantıları o makinenin adreslerine çevirir.

## Desteklenen PLC'ler

| Model | Haberleşme | Adres örneği |
|---|---|---|
| Siemens S7-1200, 1500, 300 | S7, port 102 | DB10.DBD4, DB10.DBX0.0, MW20, I0.0 |
| Delta AS | Modbus TCP, port 502 | D21000, M0, X0.4 |
| Delta DVP | Modbus TCP, port 502 | D500, M100, X10 |
| Diğer Modbus TCP cihazları (enerji analizörü vb.) | Modbus TCP | HR100, IR100, C10, DI10 |

Siemens S7-1200/1500 için TIA Portal'da iki ayar gerekir:

- CPU özellikleri > Protection & Security > Connection mechanisms > **Permit access with PUT/GET communication** açık
- Okunacak DB'nin özelliklerinde **Optimized block access** kapalı (M, I, Q adresleri için gerekmez)

Bu ayarlar PLC'ye yeniden yükleme ister; DB ayarı değişince o DB'nin anlık değerleri başlangıç değerine dönebilir.

Ayarlar bölümü kullanıcı adı ve şifreyle açılır. Kullanıcılar **Ayarlar > Kullanıcılar** ekranından yönetilir (yalnız Yönetici). Operatör, Marka ve Kullanıcılar sayfalarını görmez. Hiç kullanıcı tanımlı değilken ayarlar açıktır; eski ayar şifresi varsa ilk açılışta "yonetici" kullanıcısına dönüştürülür.

## Geliştirme ortamında çalıştırma

Gereken: .NET 10 SDK. Arayüz ve veri toplayıcı ayrı süreçlerdir:

```powershell
dotnet run --project src\FactoryMonitor.App
dotnet run --project src\FactoryMonitor.Background
```

İkisi de açıkken **Ayarlar > PLC bağlantıları** ekranından IP girilir, "Oku" ile tek adres denenir, sonra
"Bu PLC'den veri oku" işaretlenip kaydedilir. PLC yoksa aynı ekrandan simülasyon modu açılabilir.

Program adı, müşteri logosu ve firma logosu: **Ayarlar > Marka ve görünüm**.

Veritabanı ve loglar: `%LocalAppData%\MYG\FactoryMonitor`, servis kurulumunda `%ProgramData%\MYG\FactoryMonitor`.

## Test

```powershell
dotnet run --project tests\FactoryMonitor.UnitTests
dotnet run --project tests\FactoryMonitor.IntegrationTests
```

Entegrasyon testleri geçici bir SQLite dosyası oluşturup siler.

## Dokümanlar

- [Mimari](docs/MIMARI.md)
- [Register haritası ve saha soruları](docs/REGISTER_HARITASI.md)
- [Geliştirme planı](docs/CLAUDE_DEVELOPMENT_PLAN.md)
- [Mobil takip: kararlar ve görüşme özeti](docs/MOBIL.md)
