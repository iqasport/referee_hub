using System;
using System.Collections.Generic;
using System.Linq;

namespace ManagementHub.Processing.Domain.Practices;

/// <summary>Generates weekly practice times in a named time zone.</summary>
public static class WeeklyPracticeSchedule
{
	public const int MaximumOccurrences = 52;

	/// <summary>
	/// Returns UTC start times for a weekly series ending on or before the specified local date.
	/// </summary>
	public static IReadOnlyList<DateTimeOffset> Create(
		DateTime firstLocalStart,
		DateOnly repeatUntil,
		TimeZoneInfo timeZone)
	{
		ArgumentNullException.ThrowIfNull(timeZone);
		if (firstLocalStart.Kind != DateTimeKind.Unspecified)
			throw new ArgumentException("The start time must be a local time without a UTC offset.", nameof(firstLocalStart));

		var firstDate = DateOnly.FromDateTime(firstLocalStart);
		if (repeatUntil < firstDate)
			throw new ArgumentOutOfRangeException(nameof(repeatUntil), "The end date must not precede the first practice.");

		var count = ((repeatUntil.DayNumber - firstDate.DayNumber) / 7) + 1;
		if (count > MaximumOccurrences)
			throw new ArgumentOutOfRangeException(nameof(repeatUntil), $"A series may have at most {MaximumOccurrences} practices.");

		var result = new List<DateTimeOffset>(count);
		for (var index = 0; index < count; index++)
		{
			var localStart = firstLocalStart.AddDays(index * 7);
			result.Add(ToUtc(localStart, timeZone));
		}

		return result;
	}

	private static DateTimeOffset ToUtc(DateTime localStart, TimeZoneInfo timeZone)
	{
		if (timeZone.IsInvalidTime(localStart))
		{
			var before = localStart;
			var after = localStart;
			for (var minute = 0; minute < 48 * 60 && timeZone.IsInvalidTime(before); minute++)
				before = before.AddMinutes(-1);
			for (var minute = 0; minute < 48 * 60 && timeZone.IsInvalidTime(after); minute++)
				after = after.AddMinutes(1);

			if (timeZone.IsInvalidTime(before) || timeZone.IsInvalidTime(after))
				throw new InvalidOperationException("Could not resolve the time-zone transition.");

			localStart = localStart.Add(timeZone.GetUtcOffset(after) - timeZone.GetUtcOffset(before));
			if (timeZone.IsInvalidTime(localStart))
				throw new InvalidOperationException("Could not resolve the time-zone transition.");
		}

		var offset = timeZone.IsAmbiguousTime(localStart)
			? timeZone.GetAmbiguousTimeOffsets(localStart).Max()
			: timeZone.GetUtcOffset(localStart);
		return new DateTimeOffset(localStart, offset).ToUniversalTime();
	}
}
