using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagementHub.Models.Abstraction.Commands;
using ManagementHub.Models.Data;
using ManagementHub.Models.Domain.Practices;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Models.Domain.User;
using ManagementHub.Models.Enums;
using ManagementHub.Storage;
using ManagementHub.Storage.Commands.Team;
using ManagementHub.Storage.Database.Transactions;
using ManagementHub.Storage.Extensions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace ManagementHub.UnitTests.Tests;

public class PracticeStorageTests
{
	[Fact]
	public async Task CreateSeries_SavesWeeklyOccurrencesAtTheirLocalTime()
	{
		using var db = CreateDatabase();
		var teamId = db.TeamPracticeSeries.Single().TeamId;
		var now = DateTime.UtcNow;
		db.TeamManagers.Add(new TeamManager { TeamId = teamId, UserId = 3, AddedByUserId = 3, CreatedAt = now, UpdatedAt = now });
		await db.SaveChangesAsync();
		var command = CreateCommand(db);

		var result = await command.ExecuteAsync(CreateRequest(teamId, 3), CancellationToken.None);

		Assert.Equal(ICreateTeamPracticeSeriesCommand.Outcome.Success, result.Status);
		Assert.Equal(3, result.PracticeIds.Count);
		var occurrences = db.TeamPractices.Where(practice => practice.SeriesId != 1)
			.OrderBy(practice => practice.StartsAt).ToArray();
		Assert.Equal(3, occurrences.Length);
		Assert.Equal(new DateTime(2025, 3, 23, 9, 0, 0), occurrences[0].StartsAt);
		Assert.Equal(new DateTime(2025, 3, 30, 8, 0, 0), occurrences[1].StartsAt);
		Assert.All(occurrences, practice => Assert.Equal(TimeSpan.FromHours(1), practice.EndsAt - practice.StartsAt));
		Assert.All(occurrences, practice => Assert.Equal("Europe/Madrid", practice.TimeZone));
	}

	[Fact]
	public async Task CreateSeries_RejectsNonManagersAndOversizedSeriesWithoutSaving()
	{
		using var db = CreateDatabase();
		var teamId = db.TeamPracticeSeries.Single().TeamId;
		var command = CreateCommand(db);
		var request = CreateRequest(teamId, 2);

		var forbidden = await command.ExecuteAsync(request, CancellationToken.None);
		var tooLong = await command.ExecuteAsync(request with
		{
			RepeatUntil = DateOnly.FromDateTime(request.FirstLocalStart.AddDays(364))
		}, CancellationToken.None);

		Assert.Equal(ICreateTeamPracticeSeriesCommand.Outcome.Forbidden, forbidden.Status);
		Assert.Equal(ICreateTeamPracticeSeriesCommand.Outcome.InvalidSchedule, tooLong.Status);
		Assert.Empty(forbidden.PracticeIds);
		Assert.Empty(tooLong.PracticeIds);
		Assert.Equal(2, db.TeamPractices.Count());
		Assert.Single(db.TeamPracticeSeries);
	}

	[Fact]
	public async Task CreateSeries_SupportsSingleOccurrenceAndRejectsInvalidTimes()
	{
		using var db = CreateDatabase();
		var teamId = db.TeamPracticeSeries.Single().TeamId;
		var now = DateTime.UtcNow;
		db.TeamManagers.Add(new TeamManager { TeamId = teamId, UserId = 3, AddedByUserId = 3, CreatedAt = now, UpdatedAt = now });
		await db.SaveChangesAsync();
		var command = CreateCommand(db);
		var request = CreateRequest(teamId, 3);

		var invalidKind = await command.ExecuteAsync(request with
		{
			FirstLocalStart = DateTime.SpecifyKind(request.FirstLocalStart, DateTimeKind.Utc)
		}, CancellationToken.None);
		var overflowingDuration = await command.ExecuteAsync(request with { Duration = TimeSpan.MaxValue }, CancellationToken.None);
		var single = await command.ExecuteAsync(request with
		{
			RepeatUntil = DateOnly.FromDateTime(request.FirstLocalStart)
		}, CancellationToken.None);

		Assert.Equal(ICreateTeamPracticeSeriesCommand.Outcome.InvalidSchedule, invalidKind.Status);
		Assert.Equal(ICreateTeamPracticeSeriesCommand.Outcome.InvalidSchedule, overflowingDuration.Status);
		Assert.Equal(ICreateTeamPracticeSeriesCommand.Outcome.Success, single.Status);
		Assert.Single(single.PracticeIds);
		Assert.Equal(3, db.TeamPractices.Count());
	}

	[Fact]
	public void Visibility_IsLimitedToCurrentTeamMembersManagersAndInvitedOccurrences()
	{
		using var db = CreateDatabase();
		var teamId = db.TeamPracticeSeries.Single().TeamId;
		var now = DateTime.UtcNow;
		db.RefereeTeams.Add(new RefereeTeam { TeamId = teamId, RefereeId = 1, AssociationType = RefereeTeamAssociationType.Player, CreatedAt = now, UpdatedAt = now });
		db.RefereeTeams.Add(new RefereeTeam { TeamId = teamId, RefereeId = 4, AssociationType = null, CreatedAt = now, UpdatedAt = now });
		db.TeamManagers.Add(new TeamManager { TeamId = teamId, UserId = 3, AddedByUserId = 3, CreatedAt = now, UpdatedAt = now });
		db.TeamPracticeGuests.Add(new TeamPracticeGuest { PracticeId = 1, UserId = 2, InvitedByUserId = 3, CreatedAt = now });
		db.SaveChanges();
		db.Database.ExecuteSqlRaw("UPDATE referee_teams SET association_type = NULL WHERE referee_id = 4");

		Assert.Equal(new long[] { 1, 2 }, db.VisibleTo(UserIdentifier.FromLegacyUserId(1)).Select(practice => practice.Id).OrderBy(id => id).ToArray());
		Assert.Equal(new long[] { 1 }, db.VisibleTo(UserIdentifier.FromLegacyUserId(2)).Select(practice => practice.Id).ToArray());
		Assert.Equal(new long[] { 1, 2 }, db.VisibleTo(UserIdentifier.FromLegacyUserId(3)).Select(practice => practice.Id).OrderBy(id => id).ToArray());
		Assert.Empty(db.VisibleTo(UserIdentifier.FromLegacyUserId(4)));
		db.Database.ExecuteSqlRaw("UPDATE referee_teams SET association_type = 99 WHERE referee_id = 4");
		Assert.Empty(db.VisibleTo(UserIdentifier.FromLegacyUserId(4)));

		db.RefereeTeams.Remove(db.RefereeTeams.Single(member => member.RefereeId == 1));
		db.TeamPracticeGuests.Remove(db.TeamPracticeGuests.Single());
		db.TeamManagers.Remove(db.TeamManagers.Single());
		db.SaveChanges();
		Assert.Empty(db.VisibleTo(UserIdentifier.FromLegacyUserId(1)));
		Assert.Empty(db.VisibleTo(UserIdentifier.FromLegacyUserId(2)));
		Assert.Empty(db.VisibleTo(UserIdentifier.FromLegacyUserId(3)));
	}

	[Fact]
	public void AttendanceConstraints_RejectInvalidRemindersAndDuplicateResponses()
	{
		using var db = CreateDatabase();
		db.Database.ExecuteSqlRaw(
			"INSERT INTO team_practice_attendance (practice_id, user_id, remind_by_email, remind_in_app, updated_at) VALUES (1, 1, 0, 0, '2026-01-01')");

		Assert.Throws<SqliteException>(() => db.Database.ExecuteSqlRaw(
			"INSERT INTO team_practice_attendance (practice_id, user_id, remind_by_email, remind_in_app, updated_at) VALUES (1, 1, 0, 0, '2026-01-01')"));
		Assert.Throws<SqliteException>(() => db.Database.ExecuteSqlRaw(
			"INSERT INTO team_practice_attendance (practice_id, user_id, remind_by_email, remind_in_app, updated_at) VALUES (1, 2, 1, 0, '2026-01-01')"));
		Assert.Throws<SqliteException>(() => db.Database.ExecuteSqlRaw(
			"INSERT INTO team_practice_attendance (practice_id, user_id, reminder_minutes, remind_by_email, remind_in_app, updated_at) VALUES (1, 2, 15, 1, 0, '2026-01-01')"));
		Assert.Throws<SqliteException>(() => db.Database.ExecuteSqlRaw(
			"INSERT INTO team_practice_attendance (practice_id, user_id, response, remind_by_email, remind_in_app, updated_at) VALUES (1, 2, 4, 0, 0, '2026-01-01')"));
		db.Database.ExecuteSqlRaw(
			"INSERT INTO team_practice_attendance (practice_id, user_id, reminder_minutes, remind_by_email, remind_in_app, updated_at) VALUES (1, 2, 60, 1, 1, '2026-01-01')");
	}

	[Fact]
	public void GuestInvitation_IsUniquePerPracticeAndUser()
	{
		using var db = CreateDatabase();
		db.Database.ExecuteSqlRaw(
			"INSERT INTO team_practice_guests (practice_id, user_id, invited_by_user_id, created_at) VALUES (1, 2, 3, '2026-01-01')");
		Assert.Throws<SqliteException>(() => db.Database.ExecuteSqlRaw(
			"INSERT INTO team_practice_guests (practice_id, user_id, invited_by_user_id, created_at) VALUES (1, 2, 3, '2026-01-01')"));
		db.Database.ExecuteSqlRaw(
			"INSERT INTO team_practice_guests (practice_id, user_id, invited_by_user_id, created_at) VALUES (2, 2, 3, '2026-01-01')");
		Assert.Throws<SqliteException>(() => db.Database.ExecuteSqlRaw(
			"INSERT INTO team_practice_guests (practice_id, user_id, invited_by_user_id, created_at) VALUES (99, 2, 3, '2026-01-01')"));
	}

	[Fact]
	public void PracticeEnd_MustFollowStart()
	{
		using var db = CreateDatabase();
		Assert.Throws<SqliteException>(() => db.Database.ExecuteSqlRaw(
			"UPDATE team_practices SET ends_at = starts_at WHERE id = 1"));
	}

	private static ManagementHubDbContext CreateDatabase()
	{
		var options = new DbContextOptionsBuilder<ManagementHubDbContext>().UseSqlite("DataSource=:memory:").Options;
		var db = new ManagementHubDbContext(options);
		db.Database.OpenConnection();
		db.Database.EnsureCreated();

		var now = DateTime.UtcNow;
		var team = new Team { Name = "Team", City = "City", Country = "USA", CreatedAt = now, UpdatedAt = now };
		var series = new TeamPracticeSeries { Team = team, CreatedAt = now };
		for (var id = 1; id <= 4; id++)
		{
			db.Users.Add(new User { Id = id, Email = $"user{id}@example.test", EncryptedPassword = "", CreatedAt = now, UpdatedAt = now });
		}

		for (var id = 1; id <= 2; id++)
		{
			db.TeamPractices.Add(new TeamPractice
			{
				Id = id,
				UniqueId = PracticeIdentifier.NewPracticeId().ToString(),
				Series = series,
				Name = "Practice",
				StartsAt = now,
				EndsAt = now.AddHours(1),
				TimeZone = "UTC",
				CreatedAt = now,
				UpdatedAt = now,
			});
		}

		db.SaveChanges();
		return db;
	}

	private static CreateTeamPracticeSeriesCommand CreateCommand(ManagementHubDbContext db)
	{
		var transactions = new Mock<IDatabaseTransactionProvider>();
		transactions.Setup(provider => provider.BeginAsync(It.IsAny<IsolationLevel>()))
			.Returns((IsolationLevel level) => db.Database.BeginTransactionAsync(level));
		return new CreateTeamPracticeSeriesCommand(db, transactions.Object, NullLogger<CreateTeamPracticeSeriesCommand>.Instance);
	}

	private static ICreateTeamPracticeSeriesCommand.Request CreateRequest(long teamId, long managerId) =>
		new(
			new TeamIdentifier(teamId),
			UserIdentifier.FromLegacyUserId(managerId),
			"Training",
			null,
			"Field",
			new DateTime(2025, 3, 23, 10, 0, 0),
			new DateOnly(2025, 4, 6),
			TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"),
			TimeSpan.FromHours(1));
}
