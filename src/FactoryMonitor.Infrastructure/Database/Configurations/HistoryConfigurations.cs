using FactoryMonitor.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FactoryMonitor.Infrastructure.Database.Configurations;

/// <summary>
/// Örnek tabloları (kaynak, zaman) birincil anahtarı kullanır: hem grafik sorgusunu karşılar,
/// hem de TimescaleDB hypertable'a dönüştürmeye uygundur.
/// </summary>
internal sealed class HistoryConfigurations :
    IEntityTypeConfiguration<LiveValue>, IEntityTypeConfiguration<TagSample>, IEntityTypeConfiguration<EnergySample>,
    IEntityTypeConfiguration<GasSample>, IEntityTypeConfiguration<ProductionSample>,
    IEntityTypeConfiguration<MachineEvent>, IEntityTypeConfiguration<AlarmEvent>,
    IEntityTypeConfiguration<CommunicationEvent>, IEntityTypeConfiguration<AuditLog>,
    IEntityTypeConfiguration<CollectorStatus>, IEntityTypeConfiguration<DataQualityEvent>
{
    public void Configure(EntityTypeBuilder<LiveValue> b)
    {
        b.HasKey(x => x.TagId);
        b.Property(x => x.TagId).ValueGeneratedNever();
        b.HasOne(x => x.Tag).WithOne().HasForeignKey<LiveValue>(x => x.TagId);
    }

    public void Configure(EntityTypeBuilder<TagSample> b)
    {
        b.HasKey(x => new { x.TagId, x.TimestampUtc });
        b.HasIndex(x => x.TimestampUtc).HasMethod("brin");
    }

    public void Configure(EntityTypeBuilder<EnergySample> b) => b.HasKey(x => new { x.MachineId, x.TimestampUtc });

    public void Configure(EntityTypeBuilder<GasSample> b) => b.HasKey(x => new { x.MachineId, x.TimestampUtc });

    public void Configure(EntityTypeBuilder<ProductionSample> b) => b.HasKey(x => new { x.MachineId, x.TimestampUtc });

    public void Configure(EntityTypeBuilder<MachineEvent> b) => b.HasIndex(x => new { x.MachineId, x.TimestampUtc });

    public void Configure(EntityTypeBuilder<AlarmEvent> b)
    {
        b.HasIndex(x => x.RaisedAtUtc);
        b.HasIndex(x => new { x.MachineId, x.RaisedAtUtc });
    }

    public void Configure(EntityTypeBuilder<CommunicationEvent> b)
    {
        b.HasIndex(x => new { x.ConnectionId, x.TimestampUtc });
        b.Property(x => x.Detail).HasMaxLength(2000);
    }

    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.HasIndex(x => x.TimestampUtc);
        b.Property(x => x.DetailJson).HasColumnType("jsonb").HasMaxLength(-1);
    }

    public void Configure(EntityTypeBuilder<CollectorStatus> b) => b.HasKey(x => x.ServiceName);

    public void Configure(EntityTypeBuilder<DataQualityEvent> b) => b.HasIndex(x => new { x.TagId, x.TimestampUtc });
}

internal abstract class AggregateConfiguration<T> : IEntityTypeConfiguration<T> where T : AggregateBase
{
    public void Configure(EntityTypeBuilder<T> b) =>
        b.HasIndex(x => new { x.MachineId, x.Metric, x.Source, x.PeriodStartUtc }).IsUnique();
}

internal sealed class HourlyConfiguration : AggregateConfiguration<HourlyAggregate>;
internal sealed class DailyConfiguration : AggregateConfiguration<DailyAggregate>;
internal sealed class WeeklyConfiguration : AggregateConfiguration<WeeklyAggregate>;
internal sealed class MonthlyConfiguration : AggregateConfiguration<MonthlyAggregate>;
internal sealed class ShiftConfiguration : AggregateConfiguration<ShiftAggregate>;
