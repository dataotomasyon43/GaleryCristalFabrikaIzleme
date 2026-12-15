using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Application.Alarms;

/// <summary>Alarm kararı için gereken okuma bilgisi.</summary>
public readonly record struct AlarmReading(double? Value, DataQuality Quality, DateTime? ReadAtUtc);

/// <summary>Alarm başına durum. <paramref name="PendingSinceUtc"/> koşulun gecikme için beklemeye başladığı an.</summary>
public readonly record struct AlarmState(bool Active, DateTime? PendingSinceUtc = null);

public enum AlarmAction { None, Raise, Clear }

public readonly record struct AlarmDecision(AlarmAction Action, AlarmState State);

/// <summary>
/// Saf alarm kararı. Gecikme yalnızca alarmı kaldırmak için uygulanır; temizleme, histerezis aşılınca hemen olur.
/// Geçersiz veya eski okuma ne kaldırır ne temizler (bekleyen gecikme sayacı sıfırlanır).
/// </summary>
public static class AlarmEvaluator
{
    private const double Epsilon = 1e-9;
    public static readonly TimeSpan MaxReadingAge = TimeSpan.FromSeconds(15);

    public static bool IsUsable(AlarmReading r, DateTime nowUtc) =>
        r.Quality == DataQuality.Good && r.Value is { } v && double.IsFinite(v)
        && r.ReadAtUtc is { } at && nowUtc - at <= MaxReadingAge;

    public static AlarmDecision Evaluate(AlarmDefinition def, AlarmReading reading, DateTime nowUtc, AlarmState state)
    {
        if (!IsUsable(reading, nowUtc)) return new(AlarmAction.None, state with { PendingSinceUtc = null });
        var v = reading.Value!.Value;
        var hyst = Math.Abs(def.Hysteresis);

        if (state.Active)
            return IsCleared(def.Condition, v, def.Threshold, hyst)
                ? new(AlarmAction.Clear, new(false))
                : new(AlarmAction.None, state);

        if (!IsTripped(def.Condition, v, def.Threshold))
            return new(AlarmAction.None, new(false));

        var since = state.PendingSinceUtc ?? nowUtc;
        return nowUtc - since >= TimeSpan.FromSeconds(Math.Max(0, def.DelaySeconds))
            ? new(AlarmAction.Raise, new(true))
            : new(AlarmAction.None, new(false, since));
    }

    private static bool IsTripped(AlarmCondition c, double v, double t) => c switch
    {
        AlarmCondition.GreaterThan => v > t,
        AlarmCondition.LessThan => v < t,
        AlarmCondition.Equal => Math.Abs(v - t) <= Epsilon,
        _ => Math.Abs(v - t) > Epsilon,
    };

    private static bool IsCleared(AlarmCondition c, double v, double t, double h) => c switch
    {
        AlarmCondition.GreaterThan => v <= t - h,
        AlarmCondition.LessThan => v >= t + h,
        AlarmCondition.Equal => Math.Abs(v - t) > h + Epsilon,
        _ => Math.Abs(v - t) <= h + Epsilon,
    };
}
