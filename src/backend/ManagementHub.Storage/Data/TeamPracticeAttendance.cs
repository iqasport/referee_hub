using System;
using ManagementHub.Models.Abstraction;

namespace ManagementHub.Models.Data;

public enum PracticeResponse
{
	Yes = 1,
	No = 2,
	Maybe = 3,
}

public class TeamPracticeAttendance : IIdentifiable
{
	public long Id { get; set; }
	public long PracticeId { get; set; }
	public long UserId { get; set; }
	public PracticeResponse? Response { get; set; }
	public int? ReminderMinutes { get; set; }
	public bool RemindByEmail { get; set; }
	public bool RemindInApp { get; set; }
	public DateTime? EmailReminderSentAt { get; set; }
	public DateTime? InAppReminderSentAt { get; set; }
	public DateTime UpdatedAt { get; set; }

	public virtual TeamPractice Practice { get; set; } = null!;
	public virtual User User { get; set; } = null!;
}
