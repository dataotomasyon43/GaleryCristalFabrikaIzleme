namespace FactoryMonitor.Core.Enums;

public enum DataQuality
{
    /// <summary>Bu ölçüm için tag veya bağlantı tanımlı değil.</summary>
    NotConfigured,
    /// <summary>Tanımlı ama henüz hiç okuma yapılmadı.</summary>
    NoData,
    Good,
    /// <summary>Son okuma, izin verilen yaştan eski.</summary>
    Stale,
    /// <summary>Okuma yapıldı ama değer geçersiz.</summary>
    Bad,
    Disconnected,
}

public enum EnergyMetric
{
    RunningByCurrent, ActivePower,
    CurrentL1, CurrentL2, CurrentL3, CurrentAverage, RunThresholdCurrent,
    VoltageL1, VoltageL2, VoltageL3,
    Total, CurrentHour, PreviousHour, Today, PreviousDay,
    CurrentWeek, PreviousWeek, CurrentMonth, PreviousMonth,
    SinceLastStart, PreviousRun,
}

public enum GasMetric
{
    Total, CurrentHour, PreviousHour, Today, PreviousDay,
    CurrentWeek, PreviousWeek, CurrentMonth, PreviousMonth,
    SinceLastStart, PreviousRun,
}

/// <summary>Running: çalışıyor biti. ProductionCounter: kümülatif üretim sayacı (ton).</summary>
public enum MachineTagRole { Running, ProductionCounter }

public enum AggregateMetric { ElectricityKwh, GasM3, ProductionTon, RunSeconds }

/// <summary>Özetin kaynağı: PLC'nin hazır değeri mi, PC'nin sayaç farkından hesabı mı.</summary>
public enum AggregateSource { PlcRegister, PcComputed }

public enum MachineRunState { Unknown, Running, Stopped }
