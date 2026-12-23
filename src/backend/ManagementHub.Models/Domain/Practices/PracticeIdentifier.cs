using System;

namespace ManagementHub.Models.Domain.Practices;

public record struct PracticeIdentifier(Ulid UniqueId)
{
	private const string IdPrefix = "PR_";
	private const int UlidLength = 26;

	public override string ToString() => $"{IdPrefix}{this.UniqueId}";

	public static PracticeIdentifier NewPracticeId() => new(Ulid.NewUlid());

	public static bool TryParse(string value, out PracticeIdentifier result)
	{
		result = default;
		if (value is null || value.Length != IdPrefix.Length + UlidLength ||
			!value.StartsWith(IdPrefix, StringComparison.OrdinalIgnoreCase) ||
			!Ulid.TryParse(value.AsSpan().Slice(IdPrefix.Length), out var id))
		{
			return false;
		}

		result = new PracticeIdentifier(id);
		return true;
	}

	public static PracticeIdentifier Parse(string value) =>
		TryParse(value, out var result) ? result : throw new FormatException($"The string is not a valid {nameof(PracticeIdentifier)}");
}
