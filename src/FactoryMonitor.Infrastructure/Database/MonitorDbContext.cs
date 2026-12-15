using FactoryMonitor.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FactoryMonitor.Infrastructure.Database;

public sealed class UtcMillisecondsConverter() : ValueConverter<DateTime, long>(
    t => ToMilliseconds(t), ms => DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime)
{
    public static long ToMilliseconds(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
}

public class MonitorDbContext(DbContextOptions<MonitorDbContext> options) : DbContext(options)
{
    // Tanımlar
    public DbSet<Machine> Machines => Set<Machine>();
    public DbSet<PlcConnection> PlcConnections => Set<PlcConnection>();
    public DbSet<PlcTag> PlcTags => Set<PlcTag>();
    public DbSet<EnergyTagMapping> EnergyTagMappings => Set<EnergyTagMapping>();
    public DbSet<GasTagMapping> GasTagMappings => Set<GasTagMapping>();
    public DbSet<MachineTagMapping> MachineTagMappings => Set<MachineTagMapping>();
    public DbSet<ScreenLayout> ScreenLayouts => Set<ScreenLayout>();
    public DbSet<ScreenWidget> ScreenWidgets => Set<ScreenWidget>();
    public DbSet<WidgetProperty> WidgetProperties => Set<WidgetProperty>();
    public DbSet<WidgetGroup> WidgetGroups => Set<WidgetGroup>();
    public DbSet<ScreenImage> ScreenImages => Set<ScreenImage>();
    public DbSet<ReportTemplate> ReportTemplates => Set<ReportTemplate>();
    public DbSet<AlarmDefinition> AlarmDefinitions => Set<AlarmDefinition>();
    public DbSet<ShiftDefinition> ShiftDefinitions => Set<ShiftDefinition>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    public DbSet<BrandAsset> BrandAssets => Set<BrandAsset>();
    public DbSet<CollectorCommand> CollectorCommands => Set<CollectorCommand>();

    // Canlı ve tarihsel
    public DbSet<LiveValue> LiveValues => Set<LiveValue>();
    public DbSet<TagSample> TagSamples => Set<TagSample>();
    public DbSet<EnergySample> EnergySamples => Set<EnergySample>();
    public DbSet<GasSample> GasSamples => Set<GasSample>();
    public DbSet<ProductionSample> ProductionSamples => Set<ProductionSample>();
    public DbSet<MachineEvent> MachineEvents => Set<MachineEvent>();
    public DbSet<AlarmEvent> AlarmEvents => Set<AlarmEvent>();
    public DbSet<CommunicationEvent> CommunicationEvents => Set<CommunicationEvent>();

    // Özetler
    public DbSet<HourlyAggregate> HourlyAggregates => Set<HourlyAggregate>();
    public DbSet<DailyAggregate> DailyAggregates => Set<DailyAggregate>();
    public DbSet<WeeklyAggregate> WeeklyAggregates => Set<WeeklyAggregate>();
    public DbSet<MonthlyAggregate> MonthlyAggregates => Set<MonthlyAggregate>();
    public DbSet<ShiftAggregate> ShiftAggregates => Set<ShiftAggregate>();

    // Sistem
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BackupHistory> BackupHistory => Set<BackupHistory>();
    public DbSet<CollectorStatus> CollectorStatus => Set<CollectorStatus>();
    public DbSet<DataQualityEvent> DataQualityEvents => Set<DataQualityEvent>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Zaman UTC, 1970'ten beri milisaniye olarak saklanır: küçük yer kaplar, hızlı sıralanır.
        b.Properties<DateTime>().HaveConversion<UtcMillisecondsConverter>();
        // Enum'lar metin saklanır: veritabanı araçlarında okunur, sıra değişikliğinden etkilenmez.
        b.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
        b.Properties<string>().HaveMaxLength(500);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.ApplyConfigurationsFromAssembly(typeof(MonitorDbContext).Assembly);

        // Tanım silinirken geçmiş verinin zincirleme silinmesi engellenir; ekran içeriği istisnadır.
        var cascade = new[] { typeof(ScreenWidget), typeof(WidgetProperty), typeof(WidgetGroup) };
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            if (fk.DeleteBehavior == DeleteBehavior.Cascade && !cascade.Contains(fk.DeclaringEntityType.ClrType))
                fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
