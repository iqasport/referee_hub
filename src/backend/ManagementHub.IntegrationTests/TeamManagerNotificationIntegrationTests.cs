using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using ManagementHub.IntegrationTests.Helpers;
using ManagementHub.IntegrationTests.Models;
using ManagementHub.Models.Domain.Notification;
using ManagementHub.Models.Domain.Team;
using ManagementHub.Storage;
using ManagementHub.Storage.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using NotificationEntity = ManagementHub.Models.Data.Notification;

namespace ManagementHub.IntegrationTests;

public class TeamManagerNotificationIntegrationTests : IClassFixture<TestWebApplicationFactory>
{
	private readonly TestWebApplicationFactory factory;

	public TeamManagerNotificationIntegrationTests(TestWebApplicationFactory factory)
	{
		this.factory = factory;
	}

	[Theory]
	[InlineData("Yankees", true)]
	[InlineData("LA Bisons", false)]
	public async Task AddTeamManager_ShouldReturnNotificationWithTeamName(string teamName, bool useNgbEndpoint)
	{
		using var client = this.factory.CreateClient();
		await AuthenticationHelper.AuthenticateAsAsync(client, "ngb_admin@example.com", "password");

		var teamsResponse = await client.GetAsync("/api/v2/ngbs/USA/teams");
		teamsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var teams = await teamsResponse.Content.ReadFromJsonAsync<JsonElement>();
		var team = teams.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("name").GetString() == teamName);
		var teamId = team.GetProperty("teamId").GetString();
		teamId.Should().NotBeNullOrEmpty();

		var endpoint = useNgbEndpoint
			? $"/api/v2/ngbs/USA/teams/{teamId}/managers"
			: $"/api/v2/teams/{teamId}/managers";
		var response = await client.PostAsJsonAsync(endpoint, new
		{
			Email = "referee@example.com",
			CreateAccountIfNotExists = false,
		});
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		if (useNgbEndpoint)
		{
			var status = await response.Content.ReadFromJsonAsync<TeamManagerCreationStatusDto>();
			status.Should().Be(TeamManagerCreationStatusDto.ManagerRoleAdded);
		}

		await AuthenticationHelper.AuthenticateAsAsync(client, "referee@example.com", "password");
		var notificationsResponse = await client.GetAsync("/api/v2/notifications");
		notificationsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var notifications = await notificationsResponse.Content.ReadFromJsonAsync<JsonElement>();
		var notification = notifications.GetProperty("notifications").EnumerateArray().Single(item =>
			item.GetProperty("type").GetString() == "ManagerAssignment" &&
			item.GetProperty("relatedEntityType").GetString() == "Team" &&
			item.GetProperty("relatedEntityId").GetString() == teamId);
		notification.GetProperty("message").GetString().Should().Be($"You can now manage team {teamName}.");
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task AddTeamManager_MissingTeam_ShouldNotCreateNotification(bool useNgbEndpoint)
	{
		using var client = this.factory.CreateClient();
		await AuthenticationHelper.AuthenticateAsAsync(client, "ngb_admin@example.com", "password");
		const string teamId = "TM_9223372036854775807";
		var endpoint = useNgbEndpoint
			? $"/api/v2/ngbs/USA/teams/{teamId}/managers"
			: $"/api/v2/teams/{teamId}/managers";
		var response = await client.PostAsJsonAsync(endpoint, new
		{
			Email = "referee@example.com",
			CreateAccountIfNotExists = false,
		});
		response.StatusCode.Should().Be(HttpStatusCode.NotFound);

		await AuthenticationHelper.AuthenticateAsAsync(client, "referee@example.com", "password");
		var notificationsResponse = await client.GetAsync("/api/v2/notifications");
		notificationsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var notifications = await notificationsResponse.Content.ReadFromJsonAsync<JsonElement>();
		notifications.GetProperty("notifications").EnumerateArray()
			.Should().NotContain(item => item.GetProperty("relatedEntityId").GetString() == teamId);
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(true, false)]
	[InlineData(true, true)]
	public async Task Backfill_ShouldCorrectOnlyLegacyTeamMessagesAndPreserveState(bool read, bool archived)
	{
		// The API cannot create legacy messages or retrieve archived notifications.
		using var scope = this.factory.Services.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<ManagementHubDbContext>();
		await using var transaction = await db.Database.BeginTransactionAsync();
		var user = await db.Users.SingleAsync(item => item.Email == "referee@example.com");
		var team = await db.Teams.SingleAsync(item => item.Name == "Yankees");
		var teamId = new TeamIdentifier(team.Id).ToString();
		var date = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
		var oldMessage = $"You can now manage team {teamId}.";
		var notifications = new[]
		{
			(NotificationType.ManagerAssignment, "Team", teamId, oldMessage),
			(NotificationType.ManagerAssignment, "Team", teamId, "Custom assignment message"),
			(NotificationType.ManagerAssignment, "Team", teamId, $"You can now manage team {team.Name}."),
			(NotificationType.ManagerAssignment, "Ngb", teamId, oldMessage),
			(NotificationType.TeamApprovalNeeded, "Team", teamId, oldMessage),
			(NotificationType.ManagerAssignment, "Team", "TM_9223372036854775807", "You can now manage team TM_9223372036854775807."),
		}.Select(item => new NotificationEntity
		{
			UserId = user.Id,
			UniqueId = NotificationIdentifier.NewNotificationId().ToString(),
			Type = item.Item1,
			Title = "You were added as team manager",
			RelatedEntityType = item.Item2,
			RelatedEntityId = item.Item3,
			Message = item.Item4,
			CreatedAt = date,
			ReadAt = read ? date : null,
			ArchivedAt = archived ? date : null,
		}).ToArray();
		db.Notifications.AddRange(notifications);
		await db.SaveChangesAsync();

		db.Database.GetMigrations().Should().Contain("20261102161500_UseTeamNamesInManagerNotifications");
		var migration = new UseTeamNamesInManagerNotifications();
		foreach (var operation in migration.UpOperations.Cast<SqlOperation>())
		{
			await db.Database.ExecuteSqlRawAsync(operation.Sql);
		}

		db.ChangeTracker.Clear();
		for (var index = 0; index < notifications.Length; index++)
		{
			var original = notifications[index];
			var updated = await db.Notifications.SingleAsync(item => item.Id == original.Id);
			updated.Message.Should().Be(index == 0 ? $"You can now manage team {team.Name}." : original.Message);
			updated.UniqueId.Should().Be(original.UniqueId);
			updated.CreatedAt.Should().Be(original.CreatedAt);
			updated.ReadAt.Should().Be(original.ReadAt);
			updated.ArchivedAt.Should().Be(original.ArchivedAt);
			updated.RelatedEntityId.Should().Be(original.RelatedEntityId);
		}
	}
}
