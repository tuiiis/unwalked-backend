using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unwalked.Infrastructure.Persistence.Migrations
{
    public partial class StudyAnswers : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_recommendation_feedback_action",
                table: "recommendation_feedback");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recommendation_feedback_type",
                table: "recommendation_feedback");

            migrationBuilder.DropIndex(
                name: "ux_feedback_daily_total_group",
                table: "feedback_daily_total");

            migrationBuilder.DropCheckConstraint(
                name: "ck_feedback_daily_total_action",
                table: "feedback_daily_total");

            migrationBuilder.DropCheckConstraint(
                name: "ck_feedback_daily_total_type",
                table: "feedback_daily_total");

            migrationBuilder.AddColumn<short>(
                name: "rating",
                table: "recommendation_feedback",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "rating",
                table: "feedback_daily_total",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_recommendation_feedback_action",
                table: "recommendation_feedback",
                sql: "action IN ('accepted', 'dismissed', 'visited', 'opened', 'confirmed', 'rejected')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recommendation_feedback_rating",
                table: "recommendation_feedback",
                sql: "rating BETWEEN 1 AND 5");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recommendation_feedback_type",
                table: "recommendation_feedback",
                sql: "recommendation_type IN ('nearby_new_place', 'along_habitual_route', 'unvisited_cell', 'walking_route', 'closest_place', 'popular_place')");

            migrationBuilder.CreateIndex(
                name: "ux_feedback_daily_total_group",
                table: "feedback_daily_total",
                columns: new[] { "received_on", "recommendation_type", "action", "category_id", "novelty_distance", "novelty_area", "novelty_recency", "novelty_category", "rating" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_feedback_daily_total_action",
                table: "feedback_daily_total",
                sql: "action IN ('accepted', 'dismissed', 'visited', 'opened', 'confirmed', 'rejected')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_feedback_daily_total_rating",
                table: "feedback_daily_total",
                sql: "rating BETWEEN 1 AND 5");

            migrationBuilder.AddCheckConstraint(
                name: "ck_feedback_daily_total_type",
                table: "feedback_daily_total",
                sql: "recommendation_type IN ('nearby_new_place', 'along_habitual_route', 'unvisited_cell', 'walking_route', 'closest_place', 'popular_place')");

            migrationBuilder.Sql("""
                CREATE OR REPLACE PROCEDURE aggregate_feedback(cutoff date)
                LANGUAGE sql AS $$
                    WITH moved AS (
                        DELETE FROM recommendation_feedback
                        WHERE received_on < cutoff
                        RETURNING received_on, recommendation_type, action, category_id,
                                  novelty_distance, novelty_area, novelty_recency, novelty_category, rating
                    )
                    INSERT INTO feedback_daily_total (received_on, recommendation_type, action, category_id,
                                                      novelty_distance, novelty_area, novelty_recency, novelty_category, rating, event_count)
                    SELECT received_on, recommendation_type, action, category_id,
                           novelty_distance, novelty_area, novelty_recency, novelty_category, rating, count(*)
                    FROM moved
                    GROUP BY received_on, recommendation_type, action, category_id,
                             novelty_distance, novelty_area, novelty_recency, novelty_category, rating
                    ON CONFLICT (received_on, recommendation_type, action, category_id,
                                 novelty_distance, novelty_area, novelty_recency, novelty_category, rating)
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

            migrationBuilder.DropCheckConstraint(
                name: "ck_recommendation_feedback_action",
                table: "recommendation_feedback");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recommendation_feedback_rating",
                table: "recommendation_feedback");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recommendation_feedback_type",
                table: "recommendation_feedback");

            migrationBuilder.DropIndex(
                name: "ux_feedback_daily_total_group",
                table: "feedback_daily_total");

            migrationBuilder.DropCheckConstraint(
                name: "ck_feedback_daily_total_action",
                table: "feedback_daily_total");

            migrationBuilder.DropCheckConstraint(
                name: "ck_feedback_daily_total_rating",
                table: "feedback_daily_total");

            migrationBuilder.DropCheckConstraint(
                name: "ck_feedback_daily_total_type",
                table: "feedback_daily_total");

            migrationBuilder.DropColumn(
                name: "rating",
                table: "recommendation_feedback");

            migrationBuilder.DropColumn(
                name: "rating",
                table: "feedback_daily_total");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recommendation_feedback_action",
                table: "recommendation_feedback",
                sql: "action IN ('accepted', 'dismissed', 'visited')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recommendation_feedback_type",
                table: "recommendation_feedback",
                sql: "recommendation_type IN ('nearby_new_place', 'along_habitual_route', 'unvisited_cell', 'walking_route')");

            migrationBuilder.CreateIndex(
                name: "ux_feedback_daily_total_group",
                table: "feedback_daily_total",
                columns: new[] { "received_on", "recommendation_type", "action", "category_id", "novelty_distance", "novelty_area", "novelty_recency", "novelty_category" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_feedback_daily_total_action",
                table: "feedback_daily_total",
                sql: "action IN ('accepted', 'dismissed', 'visited')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_feedback_daily_total_type",
                table: "feedback_daily_total",
                sql: "recommendation_type IN ('nearby_new_place', 'along_habitual_route', 'unvisited_cell', 'walking_route')");
        }
    }
}
