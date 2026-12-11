using System;
using System.Collections.Generic;
using ManagementHub.Models.Abstraction;

namespace ManagementHub.Models.Data;

public class TeamPractice : IIdentifiable
{
	public long Id { get; set; }
	public string UniqueId { get; set; } = null!;
	public long SeriesId { get; set; }
	public string Name { get; set; } = null!;
	public string? Description { get; set; }
	public string? Location { get; set; }
	public DateTime StartsAt { get; set; }
	public DateTime EndsAt { get; set; }
	public string TimeZone { get; set; } = null!;
	public DateTime? CancelledAt { get; set; }
	public DateTime CreatedAt { get; set; }
	public DateTime UpdatedAt { get; set; }

	public virtual TeamPracticeSeries Series { get; set; } = null!;
	public virtual ICollection<TeamPracticeGuest> Guests { get; set; } = new HashSet<TeamPracticeGuest>();
	public virtual ICollection<TeamPracticeAttendance> Attendance { get; set; } = new HashSet<TeamPracticeAttendance>();
}
