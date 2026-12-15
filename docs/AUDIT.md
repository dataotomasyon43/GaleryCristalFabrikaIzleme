# Kod haritası ve kurallar (görev yapan ajanlar için)

Depoyu tarama; bu sayfa ve görev dosyası yeterlidir.

## Yapı (`src/FactoryMonitor.*`)
- **Core**: entity (`Entities/`), enum, arayüz, model. `Time/FactoryCalendar.Istanbul` saat/gün/hafta/ay sınırlarını UTC `Period` olarak verir.
- **Application**: iş kuralları. `Services/DashboardService`, `MetricCatalog`, `ConfigurationService`; `Screens/` ekran tasarımcısı. DI: `ApplicationServices.cs`.
- **Infrastructure**: EF Core + SQLite. `Repositories/*Store.cs`, `Database/Configurations`, `Database/Migrations`. DI: `InfrastructureServices.cs`.
- **Background**: toplayıcı süreç. Worker örneği: `HeartbeatWorker.cs`; kayıt `Program.cs`. PLC ile yalnızca bu süreç konuşur.
- **App**: WPF. `ViewModels/`, `Views/`, `Themes/`. DI: `App.xaml.cs`. Sayfa kaydı: ana menü `ViewModels/MainViewModel.cs` + `Views/MainWindow.xaml` DataTemplate; ayar sayfası `ViewModels/SettingsViewModels.cs` + `Views/SettingsView.xaml` DataTemplate.
- **Designer**: `WidgetPainter.cs` (gösterge çizimi), `Palette.cs`.
- Geçmiş tabloları hazır ama boş: `Core/Entities/HistoryEntities.cs`, `AggregateEntities.cs`, `SystemEntities.cs`.

## Örnek alınacak dosyalar
- Form + liste ayar sayfası: `MachineSettingsViewModel.cs` + `MachineSettingsView.xaml`. Ortak taban `EditorViewModel` (`GuardAsync`, `Show`, `TryNumber`).
- Store: `ScreenStore.cs` (kısa ömürlü DbContext, `AsNoTracking`, async + `ct`).
- Testler: `tests/FactoryMonitor.UnitTests/ScreenTests.cs`, `tests/FactoryMonitor.IntegrationTests/ScreenStoreTests.cs`.

## Kurallar
- PLC'ye yazılmaz. Register adresi uydurulmaz.
- Simülasyon verisi (`IsSimulated`) gerçek veriyle toplanmaz, ekranda işaretlenir. Geçersiz değer ekranda güncel gibi gösterilmez ("–" yazılır).
- Zaman veritabanında UTC, ekranda `FactoryCalendar.Istanbul`. Enum metin olarak saklanır.
- Arayüz metni Türkçe, kısa, cümle düzeninde. Renk kodu yazılmaz, `Themes/Colors.xaml` fırçaları kullanılır. XAML'de kullanılan her StaticResource var olmalı (derleyici yakalamaz, `grep x:Key` ile bak).
- Arayüzde veritabanı çağrısı `Task.Run` içinde. `async void` yalnızca olay işleyicide.
- Paket sürümü `Directory.Packages.props` içinde. Yeni paket ancak görev söylüyorsa.
- Migration elle yazılmaz: `dotnet tool install dotnet-ef --tool-path .tools --version 10.0.*` sonra `.tools\dotnet-ef migrations add Ad -p src/FactoryMonitor.Infrastructure -s src/FactoryMonitor.Infrastructure -o Database/Migrations`. `.tools/` commitlenmez.
- Yorum az ve nedeni anlatır. Derleme 0 uyarı.
- Depo herkese açık: şifre, müşteri bilgisi yazılmaz. `SettingsPassword` koduna dokunulmaz.
- Doğrulama: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`

## Yol haritası
`tasks/T01` ... sırayla. Sonuçlar `tasks/done/`.

## Kullanıcıya kalanlar
- Gerçek PLC denemesi, adreslerin girilmesi, push ve sürüm yayını
- Üretim tonajının hangi adresten okunacağı
