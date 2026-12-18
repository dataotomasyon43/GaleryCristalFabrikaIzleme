---
model: sonnet
max_turns: 40
---
# Faz 5: Home page KPI layout editor

## Files
- DashboardViewModel (PageViewModels.cs), home page view (KPI cards), Settings (ScreenSettingsViewModel as pattern), settings store

## Do
1. Settings "Ana sayfa düzeni": list of the existing home KPI cards with a visible checkbox and up/down buttons for order. Stored with the existing settings mechanism; default = current layout.
2. Home page builds its KPI cards from this list (hidden cards not created, order respected). Changes apply when returning to the home page, no restart.
3. Tests: default layout equals the current card list; order/visibility round-trip.

## Build
Do NOT run build.ps1, dotnet build or dotnet test yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish.


## Result (2026-12-18 14:45, sonnet)
Local build: build.ps1 ok

Ana sayfa düzeni ayarı ve ana sayfanın bu listeden kart üretmesi yazıldı. Sandbox izin vermediği için build ve testleri çalıştırmadım. Kodu okuyarak kontrol ettim ama derlendiğini doğrulamadım.
- **Ayar sayfası:** Ayarlar'daki "Ana sayfa düzeni" artık eskiden "Faz 5" yer tutucusuydu. Altı kartın her biri için görünürlük onay kutusu ile Yukarı/Aşağı düğmeleri var. "Kaydet" ve "Varsayılana dön" düğmeleri de ekledim.
- **Saklama:** Düzen mevcut ayar tablosunda (`SystemSettings`) `home.layout` anahtarında duruyor. Kayıt yoksa varsayılan düzen, yani şimdiki altı kart ve sıra, kullanılıyor.
- **Ana sayfa:** Kartlar kayıtlı düzenden oluşturuluyor. Gizli kartlar hiç oluşturulmuyor, sıra korunuyor. Ana sayfaya her dönüşte düzen yeniden okunuyor, bu yüzden yeniden başlatma gerekmiyor. Düzen okunamazsa varsayılan düzen kullanılıyor.
- **Eski kayıt uyumu:** Bilinmeyen veya tekrarlayan kart kimlikleri düşüyor. Listede olmayan kartlar sona görünür olarak ekleniyor.
- **Kart tanımları:** Altı kartın kimlikleri ve başlıkları `HomeLayout.cs` içindeki sabit katalogda duruyor. Yeni kart eklemek kod değişikliği gerektirir. Bu, kuraldaki "tanımlar Ayarlar'dan yönetilir" ifadesiyle uyuşmayabilir. Görev yalnızca mevcut kartların seçimi ve sırasını istediği için böyle bıraktım.
- **Testler:** Birim testleri varsayılanın mevcut altı kartla aynı olduğunu ve sıra/görünürlüğün gidiş-dönüşünü kontrol ediyor. Entegrasyon testi gerçek SQLite dosyasıyla kayıt yokken varsayılanı ve kaydet/oku gidiş-dönüşünü kontrol ediyor.
PLC'ye dokunulmadı, adres de eklenmedi.
STATUS: SUCCESS
Files changed: src/FactoryMonitor.Core/Models/HomeLayout.cs (yeni), src/FactoryMonitor.Core/Interfaces/IHomeLayoutStore.cs (yeni), src/FactoryMonitor.Infrastructure/Repositories/HomeLayoutStore.cs (yeni), src/FactoryMonitor.Infrastructure/InfrastructureServices.cs, src/FactoryMonitor.App/ViewModels/PageViewModels.cs, src/FactoryMonitor.App/ViewModels/MainViewModel.cs, src/FactoryMonitor.App/ViewModels/HomeLayoutSettingsViewModel.cs (yeni), src/FactoryMonitor.App/ViewModels/SettingsViewModels.cs, src/FactoryMonitor.App/Views/DashboardView.xaml, src/FactoryMonitor.App/Views/HomeLayoutSettingsView.xaml (+ .xaml.cs, yeni), src/FactoryMonitor.App/Views/SettingsView.xaml, src/FactoryMonitor.App/App.xaml.cs, tests/FactoryMonitor.UnitTests/HomeLayoutTests.cs (yeni), tests/FactoryMonitor.IntegrationTests/HomeLayoutStoreTests.cs (yeni)
Build/Test: çalıştırılmadı (görev gereği runner çalıştıracak); kod okunarak kontrol edildi, projeler SDK-style olduğu için csproj değişikliği gerekmedi
Remaining: derleme ve test sonucu runner'da doğrulanacak; arayüz elle denenmedi (WPF ekranı çalıştırılmadı)
