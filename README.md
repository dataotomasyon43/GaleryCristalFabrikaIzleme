# MYG Factory Monitor

Fabrikadaki makinelerin çalışma durumunu, elektrik ve gaz tüketimini izleyen WPF uygulaması ve veri toplama servisi.

**Durum:** Faz 1 ve 2 tamam. PLC haberleşmesi sahte Modbus sunucusuyla test edildi, gerçek PLC'de henüz denenmedi.

## Kurulum

Veritabanı programın içindedir (SQLite), ayrıca bir şey kurulmaz. Releases sayfasından:

| Dosya | Ne zaman |
|---|---|
| `FactoryMonitor-Setup-x.y.z.exe`, "yalnızca benim için" | Yönetici yetkisi yoksa. Veri toplama, kullanıcı oturum açınca başlar |
| Aynı dosya, "tüm kullanıcılar için" | Yönetici yetkisi varsa. Veri toplama Windows servisi olur, oturum açılmadan da çalışır |
| `FactoryMonitor-Tasinabilir-x.y.z.zip` | Kurulum tamamen engelliyse. Klasöre çıkarılıp çalıştırılır |

İnternet varsa yeni sürüm programın içinden kurulur. İnternetsiz PC'de yeni Setup dosyası eskisinin üzerine çalıştırılır.
Ayarlar ve veriler korunur. Yedek: **Ayarlar > Veri saklama > Yedek al**.

## Yeni makine ekleme

1. **Ayarlar > Makine yönetimi > Makine ekle**: ad ve simge
2. **PLC bağlantıları > Makine PLC'si ekle**: makine, PLC modeli, IP. "Oku" ile deneyin
3. **Tag yönetimi**: o PLC'yi seçip okunacak adresleri ekleyin
4. **Enerji kaynakları** ve **Gaz sayaçları**: merkezi PLC'deki adresleri yazın
5. Makinenin kendi çalışma biti varsa **Makine yönetimi > Çalışıyor bilgisi** alanından seçin

Ayarlar bölümü şifreyle açılır ve **Ayarlar > Ayar şifresi** ekranından değiştirilir.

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
