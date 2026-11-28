using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unwalked.Infrastructure.Persistence.Migrations
{
    public partial class FeedbackNovelty : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_feedback_daily_total_day_type_action_category",
                table: "feedback_daily_total");

            migrationBuilder.AddColumn<string>(
                name: "novelty_area",
                table: "recommendation_feedback",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "novelty_category",
                table: "recommendation_feedback",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "novelty_distance",
                table: "recommendation_feedback",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "novelty_recency",
                table: "recommendation_feedback",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "novelty_area",
                table: "feedback_daily_total",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "novelty_category",
                table: "feedback_daily_total",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "novelty_distance",
                table: "feedback_daily_total",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "novelty_recency",
                table: "feedback_daily_total",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_recommendation_feedback_novelty_area",
                table: "recommendation_feedback",
                sql: "novelty_area IN ('low', 'medium', 'high')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recommendation_feedback_novelty_category",
                table: "recommendation_feedback",
                sql: "novelty_category IN ('low', 'medium', 'high')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recommendation_feedback_novelty_distance",
                table: "recommendation_feedback",
                sql: "novelty_distance IN ('low', 'medium', 'high')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recommendation_feedback_novelty_recency",
                table: "recommendation_feedback",
                sql: "novelty_recency IN ('low', 'medium', 'high')");

            migrationBuilder.CreateIndex(
                name: "ux_feedback_daily_total_group",
                table: "feedback_daily_total",
                columns: new[] { "received_on", "recommendation_type", "action", "category_id", "novelty_distance", "novelty_area", "novelty_recency", "novelty_category" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_feedback_daily_total_novelty_area",
                table: "feedback_daily_total",
                sql: "novelty_area IN ('low', 'medium', 'high')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_feedback_daily_total_novelty_category",
                table: "feedback_daily_total",
                sql: "novelty_category IN ('low', 'medium', 'high')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_feedback_daily_total_novelty_distance",
                table: "feedback_daily_total",
                sql: "novelty_distance IN ('low', 'medium', 'high')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_feedback_daily_total_novelty_recency",
                table: "feedback_daily_total",
                sql: "novelty_recency IN ('low', 'medium', 'high')");

            migrationBuilder.Sql("""
                CREATE OR REPLACE PROCEDURE aggregate_feedback(cutoff date)
                LANGUAGE sql AS $$
                    WITH moved AS (
                        DELETE FROM recommendation_feedback
                        WHERE received_on < cutoff
                        RETURNING received_on, recommendation_type, action, category_id,
                                  novelty_distance, novelty_area, novelty_recency, novelty_category
                    )
                    INSERT INTO feedback_daily_total (received_on, recommendation_type, action, category_id,
                                                      novelty_distance, novelty_area, novelty_recency, novelty_category, event_count)
                    SELECT received_on, recommendation_type, action, category_id,
                           novelty_distance, novelty_area, novelty_recency, novelty_category, count(*)
                    FROM moved
                    GROUP BY received_on, recommendation_type, action, category_id,
                             novelty_distance, novelty_area, novelty_recency, novelty_category
                    ON CONFLICT (received_on, recommendation_type, action, category_id,
                                 novelty_distance, novelty_area, novelty_recency, novelty_category)
                    DO UPDATE SET event_count = feedback_daily_total.event_count + EXCLUDED.event_count;
                $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE PROCEDURE aggregate_feedback(cutoff date)
                LANGUAGE sql AS $$
                    WITH moved AS (
                        DELETE FROM recommendation_feedback
                        WHERE received_on < cutoff
                        RETURNING received_on, recommendation_type, action, category_id
                    )
                    INSERT INTO feedback_daily_total (received_on, recommendation_type, action, category_id, event_count)
                    SELECT received_on, recommendation_type, action, category_id, count(*)
                    FROM moved
                    GROUP BY received_on, recommendation_type, action, category_id
                    ON CONFLICT (received_on, recommendation_type, action, category_id)
                    DO UPDATE SET event_count = feedback_daily_total.event_count + EXCLUDED.event_count;
                $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_recommendation_feedback_novelty_area",
                table: "recommendation_feedback");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recommendation_feedback_novelty_category",
                table: "recommendation_feedback");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recommendation_feedback_novelty_distance",
                table: "recommendation_feedback");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recommendation_feedback_novelty_recency",
                table: "recommendation_feedback");

            migrationBuilder.DropIndex(
                name: "ux_feedback_daily_total_group",
                table: "feedback_daily_total");

            migrationBuilder.DropCheckConstraint(
                name: "ck_feedback_daily_total_novelty_area",
                table: "feedback_daily_total");

            migrationBuilder.DropCheckConstraint(
                name: "ck_feedback_daily_total_novelty_category",
                table: "feedback_daily_total");

            migrationBuilder.DropCheckConstraint(
                name: "ck_feedback_daily_total_novelty_distance",
                table: "feedback_daily_total");

            migrationBuilder.DropCheckConstraint(
                name: "ck_feedback_daily_total_novelty_recency",
                table: "feedback_daily_total");

            migrationBuilder.DropColumn(
                name: "novelty_area",
                table: "recommendation_feedback");

            migrationBuilder.DropColumn(
                name: "novelty_category",
                table: "recommendation_feedback");

            migrationBuilder.DropColumn(
                name: "novelty_distance",
                table: "recommendation_feedback");

            migrationBuilder.DropColumn(
                name: "novelty_recency",
                table: "recommendation_feedback");

            migrationBuilder.DropColumn(
                name: "novelty_area",
                table: "feedback_daily_total");

            migrationBuilder.DropColumn(
                name: "novelty_category",
                table: "feedback_daily_total");

            migrationBuilder.DropColumn(
                name: "novelty_distance",
                table: "feedback_daily_total");

            migrationBuilder.DropColumn(
                name: "novelty_recency",
                table: "feedback_daily_total");

            migrationBuilder.CreateIndex(
                name: "ux_feedback_daily_total_day_type_action_category",
                table: "feedback_daily_total",
                columns: new[] { "received_on", "recommendation_type", "action", "category_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }
    }
}
