using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Unwalked.Domain.Feedback;
using Unwalked.Domain.Places;

namespace Unwalked.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps daily feedback totals to the feedback_daily_total table.
/// </summary>
public sealed class FeedbackDailyTotalConfiguration : IEntityTypeConfiguration<FeedbackDailyTotal>
{
    public void Configure(EntityTypeBuilder<FeedbackDailyTotal> builder)
    {
        builder.ToTable("feedback_daily_total", table =>
        {
            table.HasCheckConstraint("ck_feedback_daily_total_type", $"recommendation_type IN ({FeedbackColumns.AllowedValues<RecommendationType>()})");
            table.HasCheckConstraint("ck_feedback_daily_total_action", $"action IN ({FeedbackColumns.AllowedValues<FeedbackAction>()})");
            FeedbackColumns.AddNoveltyChecks(table, "feedback_daily_total");
            table.HasCheckConstraint("ck_feedback_daily_total_rating", "rating BETWEEN 1 AND 5");
            table.HasCheckConstraint("ck_feedback_daily_total_count_positive", "event_count > 0");
        });
        builder.HasKey(total => total.Id);
        FeedbackColumns.Configure(builder.Property(total => total.RecommendationType), builder.Property(total => total.Action));
        FeedbackColumns.ConfigureNovelty(
            builder.Property(total => total.NoveltyDistance),
            builder.Property(total => total.NoveltyArea),
            builder.Property(total => total.NoveltyRecency),
            builder.Property(total => total.NoveltyCategory));
        builder.HasIndex(total => new { total.ReceivedOn, total.RecommendationType, total.Action, total.CategoryId, total.NoveltyDistance, total.NoveltyArea, total.NoveltyRecency, total.NoveltyCategory, total.Rating })
            .IsUnique()
            .AreNullsDistinct(false)
            .HasDatabaseName("ux_feedback_daily_total_group");
        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(total => total.CategoryId)
            .HasConstraintName("fk_feedback_daily_total_category")
            .OnDelete(DeleteBehavior.SetNull);
    }
}
