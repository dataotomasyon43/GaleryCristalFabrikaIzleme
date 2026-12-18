using FactoryMonitor.Application.Services;
using FactoryMonitor.Core.Entities;

namespace FactoryMonitor.UnitTests;

public class ShiftScheduleTests
{
    private static ShiftDefinition Shift(string name, string start, string end) =>
        new() { Name = name, StartTime = TimeOnly.Parse(start), EndTime = TimeOnly.Parse(end) };

    [Fact]
    public void Back_to_back_shifts_are_valid()
    {
        Assert.Null(ShiftSchedule.Validate([Shift("A", "06:00", "14:00"), Shift("B", "14:00", "22:00"), Shift("C", "22:00", "06:00")]));
    }

    [Fact]
    public void Shift_passing_midnight_is_valid()
    {
        Assert.Null(ShiftSchedule.Validate([Shift("Gece", "22:00", "06:00")]));
    }

    [Fact]
    public void Overlapping_shifts_are_rejected()
    {
        Assert.NotNull(ShiftSchedule.Validate([Shift("A", "06:00", "14:00"), Shift("B", "13:00", "21:00")]));
    }

    [Fact]
    public void Midnight_shift_overlapping_morning_shift_is_rejected()
    {
        Assert.NotNull(ShiftSchedule.Validate([Shift("Gece", "22:00", "07:00"), Shift("Sabah", "06:00", "14:00")]));
    }

    [Fact]
    public void Midnight_shift_overlapping_late_evening_shift_is_rejected()
    {
        Assert.NotNull(ShiftSchedule.Validate([Shift("Gece", "22:00", "06:00"), Shift("Aksam", "21:00", "23:00")]));
    }

    [Fact]
    public void Same_start_and_end_blank_or_duplicate_names_are_rejected()
    {
        Assert.NotNull(ShiftSchedule.Validate([Shift("A", "06:00", "06:00")]));
        Assert.NotNull(ShiftSchedule.Validate([Shift(" ", "06:00", "14:00")]));
        Assert.NotNull(ShiftSchedule.Validate([Shift("A", "06:00", "10:00"), Shift("a", "12:00", "14:00")]));
    }
}
