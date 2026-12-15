using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Entities;

public class ReportTemplate
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string ReportType { get; set; }
    /// <summary>Filtre, dönem ve sütun seçimleri (jsonb).</summary>
    public required string DefinitionJson { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class AlarmDefinition
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int TagId { get; set; }
    public PlcTag? Tag { get; set; }
    public AlarmCondition Condition { get; set; }
    public double Threshold { get; set; }
    /// <summary>Alarmın temizlenmesi için eşikten geri dönmesi gereken miktar.</summary>
    public double Hysteresis { get; set; }
    public int DelaySeconds { get; set; }
    public Severity Severity { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ShiftDefinition
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public TimeOnly StartTime { get; set; }
    /// <summary>Başlangıçtan küçükse vardiya gece yarısını geçer.</summary>
    public TimeOnly EndTime { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Role
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public List<string> Permissions { get; set; } = [];
}

public class User
{
    public int Id { get; set; }
    public required string UserName { get; set; }
    public required string DisplayName { get; set; }
    public required string PasswordHash { get; set; }
    public int RoleId { get; set; }
    public Role? Role { get; set; }
    public bool IsActive { get; set; } = true;
}

public class SystemSetting
{
    public required string Key { get; set; }
    public required string Value { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
