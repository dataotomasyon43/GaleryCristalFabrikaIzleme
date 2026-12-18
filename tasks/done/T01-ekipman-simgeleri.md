---
model: haiku
max_turns: 15
---
# Add valve, silo, conveyor and elevator widgets

## Files
- src/FactoryMonitor.Core/Screens/WidgetCatalog.cs
- src/FactoryMonitor.Designer/WidgetPainter.cs (method `Equipment`, switch in `Draw`)
- tests/FactoryMonitor.UnitTests/ScreenTests.cs (`Catalog_is_consistent` expects 20)

## Do
1. Catalog: constants and definitions `valve` "Vana", `silo` "Silo", `conveyor` "Konveyör", `elevator` "Elevatör"; category States, same size and properties as Pump. Defaults for valve: onText "Açık", offText "Kapalı". Icons (Lucide): Waypoints, Cylinder, MoveRight, ArrowUpDown.
2. Painter: route the four types to `Equipment` and draw the inner symbol with StreamGeometry: valve = two triangles touching at the centre (bow tie), silo = rectangle with a cone below, conveyor = horizontal rounded bar with two wheels, elevator = vertical rounded bar with two wheels. Use the existing `brush`, `c`, `r`.
3. Test count becomes 24.

## Accept
- 24 definitions, every type drawn in painter switch.
- Verify once at the end: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`


## BLOCKED (2026-12-15 16:59)
Kod değişiklikleri tamam, ama doğrulama komutu (`build.ps1`) bu oturumda çalıştırılamadı: araç onay istedi ve reddedildi. Kodu derleyip test etmedim; aşağıdakiler yalnızca okuma ile doğrulandı.
**Yapılanlar**
- `WidgetCatalog.cs`: `Valve`, `Silo`, `Conveyor`, `Elevator` sabitleri ve dört tanım eklendi. Kategori States, boyut 160×170, Pump ile aynı özellik seti. Vana için `OnText="Açık"`, `OffText="Kapalı"` varsayılanları verildi. İkonlar: Waypoints, Cylinder, MoveRight, ArrowUpDown.
- `WidgetPainter.cs`: `Draw` switch'inde dört tür `Equipment()`'a yönlendirildi. `Equipment` içindeki eski üçgen mantığı yeni `EquipmentSymbol` metoduna taşındı; Pump varsayılan kolda aynı üçgeni çiziyor. Vana iki üçgen (merkezde değen), silo dikdörtgen+koni tek poligon, konveyör ve elevatör yuvarlak çubuk + iki tekerlek olarak `StreamGeometry` ile çiziliyor. Çizim `brush`, `c`, `r` ile yapılıyor.
- `ScreenTests.cs`: `Catalog_is_consistent` beklenen sayısı 20'den 24'e çıkarıldı.
**Doğrulama**
- `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`: çalıştırılamadı, araç "requires approval" dönüp reddetti. Aynı nedenle `git diff` da çalıştırılamadı.
- Derleme hatası riski: `PackIconLucideKind` içinde Waypoints, Cylinder, MoveRight, ArrowUpDown adlarının varlığı derleme ile doğrulanmalı. Yazılan StreamGeometry kodunun derlenip derlenmediği de bilinmiyor.
Onay verilirse aynı komutu tekrar çalıştırıp sonucu kontrol etmek gerekiyor.
STATUS: BLOCKED
Files changed: src/FactoryMonitor.Core/Screens/WidgetCatalog.cs, src/FactoryMonitor.Designer/WidgetPainter.cs, tests/FactoryMonitor.UnitTests/ScreenTests.cs
Build/Test: `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` — çalıştırılamadı (araç onay gerektirdi, reddedildi). Derleme ve testler doğrulanmadı.
Remaining: build.ps1 çalıştırılıp derleme ve 24 tanımlı test (Catalog_is_consistent) doğrulanmalı; PackIconLucideKind ikon adları ve yeni çizim kodu derlemede kontrol edilmeli. Hardware-dependent sonuç yok.
