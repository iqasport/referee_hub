using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.General;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;
using ManagementHub.Storage.Database.Transactions;
using ManagementHub.Storage.Extensions;
using Microsoft.EntityFrameworkCore;

namespace ManagementHub.Storage.Commands.Team;

public sealed class InvitePracticeGuestCommand : IInvitePracticeGuestCommand
{
	private readonly ManagementHubDbContext dbContext;
	private readonly IDatabaseTransactionProvider transactionProvider;

	public InvitePracticeGuestCommand(ManagementHubDbContext dbContext, IDatabaseTransactionProvider transactionProvider)
	{
		this.dbContext = dbContext;
		this.transactionProvider = transactionProvider;
	}

	public Task<IInvitePracticeGuestCommand.Outcome> ExecuteAsync(
		TeamIdentifier teamId, PracticeIdentifier practiceId, UserIdentifier managerId, Email guestEmail, CancellationToken cancellationToken)
	{
		var email = guestEmail.Value;
		var users = this.dbContext.Users.AsNoTracking().Where(user => user.Email.ToLower() == email);
		return this.ExecuteCoreAsync(teamId, practiceId, managerId, users, false, cancellationToken);
	}

	public Task<IInvitePracticeGuestCommand.Outcome> ExecuteAsync(
		TeamIdentifier teamId, PracticeIdentifier practiceId, UserIdentifier managerId, UserIdentifier guestId, CancellationToken cancellationToken)
		=> this.ExecuteCoreAsync(teamId, practiceId, managerId,
			this.dbContext.Users.AsNoTracking().WithIdentifier(guestId), true, cancellationToken);

	private async Task<IInvitePracticeGuestCommand.Outcome> ExecuteCoreAsync(
		TeamIdentifier teamId, PracticeIdentifier practiceId, UserIdentifier managerId,
		IQueryable<Models.Data.User> users, bool requireUpcoming, CancellationToken cancellationToken)
	{
		return await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			using var transaction = await this.transactionProvider.BeginAsync(IsolationLevel.Serializable);
			var managers = this.dbContext.Users.AsNoTracking().WithIdentifier(managerId).Select(user => user.Id);
			var managerDbId = await this.dbContext.TeamManagers.AsNoTracking()
				.Where(manager => manager.TeamId == teamId.Id && managers.Contains(manager.UserId))
				.Select(manager => (long?)manager.UserId).SingleOrDefaultAsync(cancellationToken);
			if (!managerDbId.HasValue) return IInvitePracticeGuestCommand.Outcome.Forbidden;

			var practiceDbId = await this.GetPracticeIdAsync(teamId, practiceId, requireUpcoming, cancellationToken);
			if (!practiceDbId.HasValue) return IInvitePracticeGuestCommand.Outcome.NotFound;

			var guest = await users
				.Select(user => new GuestUser(user.Id, user.UniqueId)).SingleOrDefaultAsync(cancellationToken);
			if (guest is null) return IInvitePracticeGuestCommand.Outcome.NotFound;

			var guestStatus = await this.GetGuestStatusAsync(teamId, practiceDbId.Value, guest, cancellationToken);
			if (guestStatus != IInvitePracticeGuestCommand.Outcome.Success) return guestStatus;

			this.dbContext.TeamPracticeGuests.Add(new TeamPracticeGuest
			{
				PracticeId = practiceDbId.Value,
				UserId = guest.Id,
				InvitedByUserId = managerDbId.Value,
				CreatedAt = DateTime.UtcNow,
			});
			await this.dbContext.SaveChangesAsync(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
			return IInvitePracticeGuestCommand.Outcome.Success;
		});
	}

	private Task<long?> GetPracticeIdAsync(
		TeamIdentifier teamId, PracticeIdentifier practiceId, bool requireUpcoming, CancellationToken cancellationToken)
	{
		var practiceUniqueId = practiceId.ToString();
		var now = DateTime.UtcNow;
		return this.dbContext.TeamPractices.AsNoTracking()
			.Where(practice => practice.UniqueId == practiceUniqueId && practice.Series.TeamId == teamId.Id && practice.CancelledAt == null)
			.Where(practice => !requireUpcoming || practice.StartsAt > now)
			.Select(practice => (long?)practice.Id).SingleOrDefaultAsync(cancellationToken);
	}

	private async Task<IInvitePracticeGuestCommand.Outcome> GetGuestStatusAsync(
		TeamIdentifier teamId, long practiceDbId, GuestUser guest, CancellationToken cancellationToken)
	{
		var guestId = guest.UniqueId is null ? UserIdentifier.FromLegacyUserId(guest.Id) : UserIdentifier.Parse(guest.UniqueId);
		if (await this.dbContext.MemberTeamIds(guestId).ContainsAsync(teamId.Id, cancellationToken) ||
			await this.dbContext.ManagedTeamIds(guestId).ContainsAsync(teamId.Id, cancellationToken))
			return IInvitePracticeGuestCommand.Outcome.AlreadyMember;
		var alreadyInvited = await this.dbContext.TeamPracticeGuests.AsNoTracking().AnyAsync(
			invitation => invitation.PracticeId == practiceDbId && invitation.UserId == guest.Id, cancellationToken);
		return alreadyInvited ? IInvitePracticeGuestCommand.Outcome.AlreadyInvited : IInvitePracticeGuestCommand.Outcome.Success;
	}

	private sealed record GuestUser(long Id, string? UniqueId);
}
