using System;
using FluentAssertions;
using ManagementHub.Processing.Domain.Practices;
using Xunit;

namespace ManagementHub.UnitTests.Tests;

public class WeeklyPracticeScheduleTests
{
	private static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

	[Fact]
	public void Create_PreservesLocalTimeAcrossSpringTransition()
	{
		var result = WeeklyPracticeSchedule.Create(
			new DateTime(2026, 3, 22, 18, 30, 0), new DateOnly(2026, 4, 5), Madrid);

		result.Should().Equal(
			new DateTimeOffset(2026, 3, 22, 17, 30, 0, TimeSpan.Zero),
			new DateTimeOffset(2026, 3, 29, 16, 30, 0, TimeSpan.Zero),
			new DateTimeOffset(2026, 4, 5, 16, 30, 0, TimeSpan.Zero));
	}

	[Fact]
	public void Create_ShiftsSkippedTimeByClockChange()
	{
		var result = WeeklyPracticeSchedule.Create(
			new DateTime(2026, 3, 22, 2, 30, 0), new DateOnly(2026, 3, 29), Madrid);

		result.Should().Equal(
			new DateTimeOffset(2026, 3, 22, 1, 30, 0, TimeSpan.Zero),
			new DateTimeOffset(2026, 3, 29, 1, 30, 0, TimeSpan.Zero));
	}

	[Fact]
	public void Create_UsesEarlierInstantForAmbiguousTime()
	{
		var result = WeeklyPracticeSchedule.Create(
			new DateTime(2026, 10, 25, 2, 30, 0), new DateOnly(2026, 10, 25), Madrid);

		result.Should().Equal(new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero));
	}

	[Fact]
	public void Create_EnforcesInclusiveEndAndMaximumOccurrences()
	{
		var start = new DateTime(2026, 1, 4, 10, 0, 0);
		WeeklyPracticeSchedule.Create(start, new DateOnly(2026, 1, 10), Madrid).Should().HaveCount(1);
		WeeklyPracticeSchedule.Create(start, DateOnly.FromDateTime(start.AddDays(51 * 7)), Madrid).Should().HaveCount(52);

		var tooLong = () => WeeklyPracticeSchedule.Create(start, DateOnly.FromDateTime(start.AddDays(52 * 7)), Madrid);
		tooLong.Should().Throw<ArgumentOutOfRangeException>();
		var tooEarly = () => WeeklyPracticeSchedule.Create(start, new DateOnly(2026, 1, 3), Madrid);
		tooEarly.Should().Throw<ArgumentOutOfRangeException>();
	}

	[Fact]
	public void Create_RejectsUtcOrLocalDateTimes()
	{
		var start = new DateTime(2026, 1, 4, 10, 0, 0, DateTimeKind.Utc);
		var action = () => WeeklyPracticeSchedule.Create(start, new DateOnly(2026, 1, 4), Madrid);
		action.Should().Throw<ArgumentException>();
	}
}
