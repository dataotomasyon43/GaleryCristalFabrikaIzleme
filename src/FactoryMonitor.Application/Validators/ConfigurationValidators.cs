using System.Net;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Models;
using FactoryMonitor.Core.Plc;
using FluentValidation;

namespace FactoryMonitor.Application.Validators;

public sealed class MachineValidator : AbstractValidator<Machine>
{
    public MachineValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName("Makine adı");
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40).Matches("^[A-Z0-9_]+$")
            .WithMessage("Makine kodu yalnızca A-Z, 0-9 ve _ içerebilir.");
    }
}

public sealed class PlcConnectionValidator : AbstractValidator<PlcConnection>
{
    public PlcConnectionValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithName("Bağlantı adı");
        RuleFor(x => x.IpAddress).Must(ip => IPAddress.TryParse(ip, out _))
            .When(x => x.IsEnabled || !string.IsNullOrEmpty(x.IpAddress))
            .WithMessage("Etkin bağlantı için geçerli bir IP adresi gerekir.");
        RuleFor(x => x.Port).InclusiveBetween(1, 65535).WithName("Port");
        RuleFor(x => x.TimeoutMs).InclusiveBetween(100, 60_000).WithName("Timeout");
        RuleFor(x => x.ReconnectDelayMs).InclusiveBetween(500, 600_000).WithName("Yeniden bağlantı süresi");
        RuleFor(x => x.MachineId).NotNull().When(x => x.Role == ConnectionRole.Machine)
            .WithMessage("Makine PLC bağlantısı bir makineye ait olmalıdır.");
    }
}

public sealed class PlcTagValidator : AbstractValidator<PlcTag>
{
    public PlcTagValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120).WithName("Tag adı");
        RuleFor(x => x.Address).NotEmpty().MaximumLength(32).WithName("PLC adresi");
        RuleFor(x => x).Custom((tag, context) =>
        {
            if (tag.Connection is not { } c || string.IsNullOrWhiteSpace(tag.Address)) return;
            if (!ModbusAddress.TryParse(c.Family, tag.Address, out var address))
                context.AddFailure("Address", $"\"{tag.Address}\" bu PLC için geçerli bir adres değil.");
            else if (address.IsBit && tag.DataType != TagDataType.Bool)
                context.AddFailure("DataType", "Bit adresinin veri tipi Bool olmalıdır.");
        });
        RuleFor(x => x.Offset).Must(double.IsFinite).WithName("Offset");
        RuleFor(x => x.Scale).NotEqual(0).Must(double.IsFinite).WithName("Ölçek");
        RuleFor(x => x.Decimals).InclusiveBetween(0, 6).WithName("Ondalık basamak");
    }
}

public sealed class BrandingValidator : AbstractValidator<Branding>
{
    public BrandingValidator()
    {
        RuleFor(x => x.ProgramName).NotEmpty().MaximumLength(40).WithName("Program adı");
        RuleFor(x => x.CompanyText).MaximumLength(60).WithName("Firma yazısı");
        RuleFor(x => x.CustomerLogo).Must(Fits).WithMessage("Müşteri logosu 2 MB'tan küçük olmalıdır.");
        RuleFor(x => x.CompanyLogo).Must(Fits).WithMessage("Firma logosu 2 MB'tan küçük olmalıdır.");
    }

    private static bool Fits(byte[]? logo) => logo is null || logo.Length <= Branding.MaxLogoBytes;
}
