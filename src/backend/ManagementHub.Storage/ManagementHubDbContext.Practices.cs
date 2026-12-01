using ManagementHub.Models.Data;
using Microsoft.EntityFrameworkCore;

namespace ManagementHub.Storage;

public partial class ManagementHubDbContext
{
	public virtual DbSet<TeamPracticeSeries> TeamPracticeSeries { get; set; } = null!;
	public virtual DbSet<TeamPractice> TeamPractices { get; set; } = null!;
	public virtual DbSet<TeamPracticeGuest> TeamPracticeGuests { get; set; } = null!;
	public virtual DbSet<TeamPracticeAttendance> TeamPracticeAttendance { get; set; } = null!;

	partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
	{
		modelBuilder.Entity<TeamPracticeSeries>(entity =>
		{
			entity.ToTable("team_practice_series");
			entity.Property(e => e.Id).HasColumnName("id");
			entity.Property(e => e.TeamId).HasColumnName("team_id");
			entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
			entity.HasOne(e => e.Team).WithMany().HasForeignKey(e => e.TeamId)
				.OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_practice_series_team");
		});

		modelBuilder.Entity<TeamPractice>(entity =>
		{
			entity.ToTable("team_practices", table =>
				table.HasCheckConstraint("ck_practice_time_order", "ends_at > starts_at"));
			entity.HasIndex(e => e.UniqueId, "index_team_practices_on_unique_id").IsUnique();
			entity.HasIndex(e => new { e.SeriesId, e.StartsAt }, "index_team_practices_on_series_and_start");
			entity.HasIndex(e => e.StartsAt, "index_team_practices_on_start");
			entity.Property(e => e.Id).HasColumnName("id");
			entity.Property(e => e.UniqueId).HasColumnName("unique_id").HasMaxLength(29);
			entity.Property(e => e.SeriesId).HasColumnName("series_id");
			entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(200);
			entity.Property(e => e.Description).HasColumnName("description");
			entity.Property(e => e.Location).HasColumnName("location").HasMaxLength(500);
			entity.Property(e => e.StartsAt).HasColumnName("starts_at").HasColumnType("timestamp with time zone");
			entity.Property(e => e.EndsAt).HasColumnName("ends_at").HasColumnType("timestamp with time zone");
			entity.Property(e => e.TimeZone).HasColumnName("time_zone").HasMaxLength(100);
			entity.Property(e => e.CancelledAt).HasColumnName("cancelled_at").HasColumnType("timestamp with time zone");
			entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
			entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone");
			entity.HasOne(e => e.Series).WithMany(e => e.Practices).HasForeignKey(e => e.SeriesId)
				.OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_team_practices_series");
		});

		modelBuilder.Entity<TeamPracticeGuest>(entity =>
		{
			entity.ToTable("team_practice_guests");
			entity.HasIndex(e => new { e.PracticeId, e.UserId }, "index_practice_guests_on_practice_and_user").IsUnique();
			entity.Property(e => e.Id).HasColumnName("id");
			entity.Property(e => e.PracticeId).HasColumnName("practice_id");
			entity.Property(e => e.UserId).HasColumnName("user_id");
			entity.Property(e => e.InvitedByUserId).HasColumnName("invited_by_user_id");
			entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
			entity.HasOne(e => e.Practice).WithMany(e => e.Guests).HasForeignKey(e => e.PracticeId)
				.OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_practice_guests_practice");
			entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId)
				.OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_practice_guests_user");
			entity.HasOne(e => e.InvitedBy).WithMany().HasForeignKey(e => e.InvitedByUserId)
				.OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_practice_guests_invited_by");
		});

		modelBuilder.Entity<TeamPracticeAttendance>(entity =>
		{
			entity.ToTable("team_practice_attendance", table =>
			{
				table.HasCheckConstraint("ck_practice_response", "response IS NULL OR response IN (1, 2, 3)");
				table.HasCheckConstraint("ck_practice_reminder", "(reminder_minutes IS NULL AND NOT remind_by_email AND NOT remind_in_app) OR (reminder_minutes IS NOT NULL AND reminder_minutes IN (60, 1440, 10080) AND (remind_by_email OR remind_in_app))");
			});
			entity.HasIndex(e => new { e.PracticeId, e.UserId }, "index_practice_attendance_on_practice_and_user").IsUnique();
			entity.Property(e => e.Id).HasColumnName("id");
			entity.Property(e => e.PracticeId).HasColumnName("practice_id");
			entity.Property(e => e.UserId).HasColumnName("user_id");
			entity.Property(e => e.Response).HasColumnName("response").HasConversion<int>();
			entity.Property(e => e.ReminderMinutes).HasColumnName("reminder_minutes");
			entity.Property(e => e.RemindByEmail).HasColumnName("remind_by_email");
			entity.Property(e => e.RemindInApp).HasColumnName("remind_in_app");
			entity.Property(e => e.EmailReminderSentAt).HasColumnName("email_reminder_sent_at").HasColumnType("timestamp with time zone");
			entity.Property(e => e.InAppReminderSentAt).HasColumnName("in_app_reminder_sent_at").HasColumnType("timestamp with time zone");
			entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone");
			entity.HasOne(e => e.Practice).WithMany(e => e.Attendance).HasForeignKey(e => e.PracticeId)
				.OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_practice_attendance_practice");
			entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId)
				.OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_practice_attendance_user");
		});
	}
}
