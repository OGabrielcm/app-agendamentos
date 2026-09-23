using Agendamentos.Api.DTOs;
using Agendamentos.Api.Services;

namespace Agendamentos.UnitTests;

public sealed class AvailabilityTests
{
    private static readonly DateOnly Date = new(2030, 1, 7);
    private static readonly DateTime Before = new(2030, 1, 6);
    [Fact]
    public void GeneratesSlotsWithinClosingTimeAndAnchorsAtOpening()
    {
        var slots = AvailabilityCalculator.Calculate(Date, new(8, 10), new(9, 15), 30, Before, TimeZoneInfo.Utc, []);
        Assert.Equal(new[] { new TimeOnly(8, 10), new TimeOnly(8, 40) }, slots.Select(x => x.HoraInicio));
        Assert.Equal(new TimeOnly(9, 10), slots[^1].HoraFim);
        Assert.Null(AvailabilityCalculator.Candidate(Date, new(8, 30), new(8, 10), new(9, 15), 30, Before, TimeZoneInfo.Utc));
    }
    [Fact]
    public void RemovesPartialOverlapsButAllowsAdjacentIntervals()
    {
        var busy = new[] { new SlotDto(new(8, 20), new(8, 40)) };
        var slots = AvailabilityCalculator.Calculate(Date, new(8, 0), new(9, 30), 30, Before, TimeZoneInfo.Utc, busy);
        Assert.Equal(new TimeOnly(9, 0), Assert.Single(slots).HoraInicio);
        Assert.False(AvailabilityCalculator.Overlaps(new(new(8, 0), new(8, 30)), new(new(8, 30), new(9, 0))));
    }
    [Fact]
    public void RejectsPastAndExactCurrentStart()
    {
        var slots = AvailabilityCalculator.Calculate(Date, new(8, 0), new(9, 0), 30, Date.ToDateTime(new(8, 0)), TimeZoneInfo.Utc, []);
        Assert.Equal(new TimeOnly(8, 30), Assert.Single(slots).HoraInicio);
        Assert.Empty(AvailabilityCalculator.Calculate(Date, new(8, 0), new(9, 0), 30, new DateTime(2030, 1, 8), TimeZoneInfo.Utc, []));
    }
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1440)]
    public void InvalidDurationCannotCauseInfiniteLoop(int duration) => Assert.Throws<ArgumentOutOfRangeException>(() =>
        AvailabilityCalculator.Calculate(Date, new(8, 0), new(9, 0), duration, Before, TimeZoneInfo.Utc, []));
    [Fact]
    public void CannotWrapAcrossMidnightOrAcceptSeconds()
    {
        Assert.Null(AvailabilityCalculator.Candidate(Date, new(23, 45), new(23, 0), new(23, 59), 30, Before, TimeZoneInfo.Utc));
        Assert.Null(AvailabilityCalculator.Candidate(Date, new(8, 0, 1), new(8, 0), new(9, 0), 30, Before, TimeZoneInfo.Utc));
    }
    [Fact]
    public void RejectsInvalidAndAmbiguousLocalEndpoints()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var now = new DateTime(2026, 1, 1);
        var spring = AvailabilityCalculator.Calculate(new(2026, 3, 8), new(1, 0), new(4, 0), 30, now, zone, []);
        Assert.Equal(new[] { new TimeOnly(1, 0), new TimeOnly(3, 0), new TimeOnly(3, 30) }, spring.Select(x => x.HoraInicio));
        var fall = AvailabilityCalculator.Calculate(new(2026, 11, 1), new(0, 30), new(3, 0), 30, now, zone, []);
        Assert.Equal(new[] { new TimeOnly(2, 0), new TimeOnly(2, 30) }, fall.Select(x => x.HoraInicio));
    }
}
