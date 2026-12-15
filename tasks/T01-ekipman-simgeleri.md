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
