---
model: sonnet
max_turns: 40
---
# Faz 9: Energy cost

## Files
- Settings view models (SettingsViewModels.cs, GeneralSettingsViewModel.cs as pattern), configuration/settings store
- Application consumption service used by EnergyAnalysisViewModel, Reporting ReportService/ReportCatalog

## Do
1. Settings "Maliyet" section (under Genel or its own settings page): electricity unit price (TL/kWh), gas unit price (TL/m³), currency text default "TL". Stored with the existing settings mechanism. Empty/0 means cost is not shown.
2. Energy Analysis page: when a price is set, add "Maliyet" columns (electricity, gas, total) to the grid and a total cost line in the summary. Formula: consumption × unit price; no price history (one current price), say so in a small hint text: "Güncel birim fiyatla hesaplanır."
3. Reports: add cost columns to the consumption reports when a price is set (Excel and PDF use the same ReportModel).
4. Unit tests for the cost calculation (null consumption → null cost, price 0 → no cost column).

## Build
Do NOT run build.ps1, dotnet build or dotnet test yourself (the sandbox refuses it). The runner builds and tests right after you. Read the code carefully instead, keep changes compiling, and finish with STATUS: SUCCESS when the code is written.
Rules: no invented PLC register addresses; PLCs are read-only; simulated data stays separate from real data; definitions are managed from Settings, never hard-coded; UI text in Turkish.


## Result (2026-12-18 14:36, sonnet)
Local build: build.ps1 ok

Maliyet özelliğini yazdım; derleme ve test çalıştırmadım (görev gereği), bu yüzden kodun derlendiği doğrulanmadı.
- **Ayarlar:** Fiyatlar Genel ayarlar sayfasında yeni bir "Maliyet" bölümünde: elektrik TL/kWh, gaz TL/m³, para birimi (varsayılan "TL"). Virgül ve nokta kabul edilir. Boş ya da 0 fiyat, o enerji türü için maliyet gösterilmez demek. Fiyatlar mevcut `SystemSettings` tablosunda saklanıyor, yeni migration yok.
- **Enerji Analizi:** Fiyat girilmişse tabloya "Elektrik maliyeti", "Gaz maliyeti" ve "Toplam maliyet" sütunları eklenir. Üstte toplam maliyet satırı ve "Güncel birim fiyatla hesaplanır." notu çıkar. Seçili olmayan enerji türünün maliyeti için ayrıca o türün tüketimi okunur; yalnızca fiyatı tanımlı tür sorgulanır. Fiyatı olmayan tür "–" görünür.
- **Raporlar:** Elektrik ve Gaz raporlarına, o türün fiyatı varsa "Maliyet (TL)" sütunu ve toplam satırında maliyet eklenir. Excel ve PDF aynı `ReportModel`'i kullandığı için ikisi de değişir. Fiyat okunamazsa rapor maliyetsiz üretilir. Çalışma süresi raporu değişmedi.
- **Testler:** `EnergyCostTests.cs` içinde tüketim yoksa maliyet yok, fiyat boş/0/negatif/NaN ise maliyet yok, tüketim × fiyat, toplam ve "fiyat yoksa maliyet gösterilmez" durumları var.
- **Bilinen eksikler:** Raporlardaki maliyet sütununa "Güncel birim fiyatla hesaplanır" notunu koymadım. Rapor tarafı için ayrı test yazmadım; yalnızca maliyet hesabı test edildi.
STATUS: SUCCESS
Files changed: Core/Models/EnergyPrices.cs (yeni), Core/Interfaces/IEnergyPriceStore.cs (yeni), Infrastructure/Repositories/EnergyPriceStore.cs (yeni), Infrastructure/InfrastructureServices.cs, App/ViewModels/GeneralSettingsViewModel.cs, App/Views/GeneralSettingsView.xaml, App/ViewModels/EnergyAnalysisViewModel.cs, App/Views/EnergyAnalysisView.xaml, App/Views/EnergyAnalysisView.xaml.cs, Reporting/ReportService.cs, tests/FactoryMonitor.UnitTests/EnergyCostTests.cs (yeni)
Build/Test: çalıştırılmadı (görev gereği build/test runner'a bırakıldı); kod okuyarak derlenir tutuldu
Remaining: derleme ve testler runner'da doğrulanacak; arayüz görünümü (sütun gizleme/gösterme, özet satırı) çalışan uygulamada denenmedi; raporlarda "güncel birim fiyat" notu yok
