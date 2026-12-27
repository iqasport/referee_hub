using System.Security.Cryptography;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;
using Microsoft.AspNetCore.DataProtection;

namespace ManagementHub.Service.Services;

public sealed record PracticeInvitation(TeamIdentifier TeamId, PracticeIdentifier PracticeId, UserIdentifier ManagerId);

public interface IPracticeInvitationProtector
{
	string Create(PracticeInvitation invitation, DateTimeOffset expiresAt);
	bool TryRead(string token, out PracticeInvitation? invitation);
}

public sealed class PracticeInvitationProtector : IPracticeInvitationProtector
{
	private readonly ITimeLimitedDataProtector protector;

	public PracticeInvitationProtector(IDataProtectionProvider provider)
	{
		this.protector = provider.CreateProtector("ManagementHub.PracticeInvitation.v1").ToTimeLimitedDataProtector();
	}

	public string Create(PracticeInvitation invitation, DateTimeOffset expiresAt) =>
		this.protector.Protect($"{invitation.TeamId}|{invitation.PracticeId}|{invitation.ManagerId}", expiresAt);

	public bool TryRead(string token, out PracticeInvitation? invitation)
	{
		invitation = null;
		string payload;
		try
		{
			payload = this.protector.Unprotect(token, out _);
		}
		catch (CryptographicException)
		{
			return false;
		}
		var parts = payload.Split('|');
		if (parts.Length != 3 || !TeamIdentifier.TryParse(parts[0], out var teamId) ||
			!PracticeIdentifier.TryParse(parts[1], out var practiceId) || !UserIdentifier.TryParse(parts[2], out var managerId))
			return false;
		invitation = new PracticeInvitation(teamId, practiceId, managerId);
		return true;
	}
}
