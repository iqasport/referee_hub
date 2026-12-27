using System.ComponentModel.DataAnnotations;

namespace ManagementHub.Service.Areas.Tests;

/// <summary>Describes a problem with a test question.</summary>
public sealed record ReportTestQuestionRequest
{
	/// <summary>The question identifier returned when the test was started.</summary>
	[Required, Range(1, long.MaxValue)]
	public required long QuestionId { get; init; }

	/// <summary>The issue reported by the referee.</summary>
	[Required, StringLength(2000, MinimumLength = 1)]
	public required string Description { get; init; }
}
