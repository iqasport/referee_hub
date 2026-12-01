using System;
using ManagementHub.Models.Abstraction;

namespace ManagementHub.Models.Data;

public class TeamPracticeGuest : IIdentifiable
{
	public long Id { get; set; }
	public long PracticeId { get; set; }
	public long UserId { get; set; }
	public long InvitedByUserId { get; set; }
	public DateTime CreatedAt { get; set; }

	public virtual TeamPractice Practice { get; set; } = null!;
	public virtual User User { get; set; } = null!;
	public virtual User InvitedBy { get; set; } = null!;
}
