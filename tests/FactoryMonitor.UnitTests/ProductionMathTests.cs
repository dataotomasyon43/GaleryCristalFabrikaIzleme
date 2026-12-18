using FactoryMonitor.Application.History;

namespace FactoryMonitor.UnitTests;

public class ProductionMathTests
{
    [Fact]
    public void KwhPerTon_is_energy_divided_by_tonnage() => Assert.Equal(50.0, ProductionMath.KwhPerTon(500, 10));

    [Theory]
    [InlineData(500, 0)]
    [InlineData(500, -1)]
    [InlineData(500, double.NaN)]
    [InlineData(double.NaN, 10)]
    [InlineData(double.PositiveInfinity, 10)]
    public void KwhPerTon_is_null_when_tonnage_is_not_positive_or_values_invalid(double kwh, double tons) => Assert.Null(ProductionMath.KwhPerTon(kwh, tons));

    [Fact]
    public void Zero_energy_with_tonnage_gives_zero() => Assert.Equal(0.0, ProductionMath.KwhPerTon(0, 5));

    [Fact]
    public void Stop_is_known_time_minus_run_time() => Assert.Equal(1800, ProductionMath.StopSeconds(1800, 1.0, 3600), 6);

    [Fact]
    public void Stop_excludes_unknown_time() => Assert.Equal(900, ProductionMath.StopSeconds(1800, 0.75, 3600), 6);

    [Fact]
    public void Stop_never_negative() => Assert.Equal(0, ProductionMath.StopSeconds(4000, 1.0, 3600));
}
