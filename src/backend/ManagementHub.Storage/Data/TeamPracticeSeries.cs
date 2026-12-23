using System;
using System.Collections.Generic;
using ManagementHub.Models.Abstraction;

namespace ManagementHub.Models.Data;

public class TeamPracticeSeries : IIdentifiable
{
	public long Id { get; set; }
	public long TeamId { get; set; }
	public DateTime CreatedAt { get; set; }

	public virtual Team Team { get; set; } = null!;
	public virtual ICollection<TeamPractice> Practices { get; set; } = new HashSet<TeamPractice>();
}
