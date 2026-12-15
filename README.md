# MYG Factory Monitor

Fabrikadaki makinelerin çalışma durumunu, elektrik ve gaz tüketimini izleyen WPF uygulaması ve veri toplama servisi.

**Durum:** Faz 1 ve 2 tamam. PLC haberleşmesi sahte Modbus sunucusuyla test edildi, gerçek PLC'de henüz denenmedi.

## Kurulum

1. [PostgreSQL](https://www.postgresql.org/download/windows/) 15 veya üzerini kurun, parolayı not edin.
2. Releases sayfasından `FactoryMonitor-Setup-x.y.z.exe` dosyasını indirip çalıştırın. Program ve veri toplama
   servisi birlikte kurulur; servis Windows ile otomatik başlar.
3. Programı açın, **Veritabanı ayarları** ekranından parolayı girip kaydedin.

Yeni sürüm çıkınca program üstte haber verir, **Güncelle ve yeniden başlat** ile kurulur. Her gece belirlenen saatte
kendiliğinden kurulması **Ayarlar > Güncelleme** ekranından açılabilir. Ayarlar ve veriler korunur.

## Geliştirme ortamında çalıştırma

Gerekenler: .NET 10 SDK, PostgreSQL 15 veya üzeri.

```powershell
dotnet run --project src\FactoryMonitor.App
```

İlk açılışta **Veritabanı ayarları** ekranından PostgreSQL parolasını girip kaydedin. Veritabanı, tablolar,
7 makine ve 181 tag otomatik oluşturulur. Veri toplama servisi ayrı çalışır:

```powershell
dotnet run --project src\FactoryMonitor.Background
```

İkisi de açıkken **Ayarlar > PLC bağlantıları** ekranından IP girilir, "Oku" ile tek adres denenir, sonra
"Bu PLC'den veri oku" işaretlenip kaydedilir. PLC yoksa aynı ekrandan simülasyon modu açılabilir.

Program adı, müşteri logosu ve firma logosu: **Ayarlar > Marka ve görünüm**.

Ayar ve loglar: `C:\ProgramData\MYG\FactoryMonitor`

## Test

```powershell
dotnet run --project tests\FactoryMonitor.UnitTests
$env:FACTORYMONITOR_TEST_PG = "localhost;5432;postgres;PAROLA"
dotnet run --project tests\FactoryMonitor.IntegrationTests
```

Entegrasyon testleri geçici veritabanı oluşturup siler. Değişken tanımlı değilse atlanır.

## Dokümanlar

- [Mimari](docs/MIMARI.md)
- [Register haritası ve saha soruları](docs/REGISTER_HARITASI.md)
- [Geliştirme planı](docs/CLAUDE_DEVELOPMENT_PLAN.md)
