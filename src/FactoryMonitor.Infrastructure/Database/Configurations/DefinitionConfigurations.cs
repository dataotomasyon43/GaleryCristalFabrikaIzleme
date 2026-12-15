using FactoryMonitor.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FactoryMonitor.Infrastructure.Database.Configurations;

internal sealed class DefinitionConfigurations :
    IEntityTypeConfiguration<Machine>, IEntityTypeConfiguration<PlcConnection>, IEntityTypeConfiguration<PlcTag>,
    IEntityTypeConfiguration<EnergyTagMapping>, IEntityTypeConfiguration<GasTagMapping>,
    IEntityTypeConfiguration<ScreenLayout>, IEntityTypeConfiguration<WidgetProperty>, IEntityTypeConfiguration<ScreenImage>,
    IEntityTypeConfiguration<ReportTemplate>, IEntityTypeConfiguration<User>, IEntityTypeConfiguration<Role>,
    IEntityTypeConfiguration<SystemSetting>, IEntityTypeConfiguration<MachineTagMapping>, IEntityTypeConfiguration<BrandAsset>, IEntityTypeConfiguration<CollectorCommand>
{
    public void Configure(EntityTypeBuilder<Machine> b) => b.HasIndex(x => x.Code).IsUnique();

    public void Configure(EntityTypeBuilder<PlcConnection> b)
    {
        b.HasIndex(x => x.Name).IsUnique();
        b.ToTable(t => t.HasCheckConstraint("ck_plc_connections_enabled_ip", "not is_enabled or ip_address is not null"));
    }

    public void Configure(EntityTypeBuilder<PlcTag> b)
    {
        b.HasIndex(x => new { x.ConnectionId, x.Name }).IsUnique();
        b.Ignore(x => x.RegisterCount);
    }

    public void Configure(EntityTypeBuilder<EnergyTagMapping> b)
    {
        b.HasIndex(x => new { x.MachineId, x.Metric }).IsUnique();
        // SQLite boş makineleri birbirinden farklı sayar; fabrika toplamı için ayrı kural gerekir.
        b.HasIndex(x => x.Metric).IsUnique().HasFilter("machine_id is null");
    }

    public void Configure(EntityTypeBuilder<GasTagMapping> b)
    {
        b.HasIndex(x => new { x.MachineId, x.Metric }).IsUnique();
        // SQLite boş makineleri birbirinden farklı sayar; fabrika toplamı için ayrı kural gerekir.
        b.HasIndex(x => x.Metric).IsUnique().HasFilter("machine_id is null");
    }

    public void Configure(EntityTypeBuilder<MachineTagMapping> b) => b.HasIndex(x => new { x.MachineId, x.Role }).IsUnique();

    public void Configure(EntityTypeBuilder<ScreenLayout> b)
    {
        b.HasIndex(x => new { x.MachineId, x.Version }).IsUnique();
        b.HasIndex(x => x.MachineId).IsUnique().HasFilter("status = 'Published'")
            .HasDatabaseName("ux_screen_layouts_published");
    }

    public void Configure(EntityTypeBuilder<ScreenImage> b) => b.HasIndex(x => x.Hash).IsUnique();

    public void Configure(EntityTypeBuilder<WidgetProperty> b)
    {
        b.HasIndex(x => new { x.WidgetId, x.Key }).IsUnique();
        b.Property(x => x.Value).HasMaxLength(4000);
    }

    public void Configure(EntityTypeBuilder<ReportTemplate> b)
    {
        b.HasIndex(x => x.Name).IsUnique();
        b.Property(x => x.DefinitionJson).HasMaxLength(-1);
    }

    public void Configure(EntityTypeBuilder<User> b) => b.HasIndex(x => x.UserName).IsUnique();

    public void Configure(EntityTypeBuilder<Role> b) => b.HasIndex(x => x.Name).IsUnique();

    public void Configure(EntityTypeBuilder<BrandAsset> b) => b.HasKey(x => x.Key);

    public void Configure(EntityTypeBuilder<CollectorCommand> b)
    {
        b.Property(x => x.RequestJson).HasMaxLength(2000);
        b.Property(x => x.ResultJson).HasMaxLength(4000);
    }

    public void Configure(EntityTypeBuilder<SystemSetting> b)
    {
        b.HasKey(x => x.Key);
        b.Property(x => x.Value).HasMaxLength(4000);
    }
}
