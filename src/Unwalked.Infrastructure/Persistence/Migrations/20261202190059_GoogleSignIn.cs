using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unwalked.Infrastructure.Persistence.Migrations
{
    public partial class GoogleSignIn : Migration
    {
        private const string AppWrite = DatabaseRoleNames.AppWrite;

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "password_hash",
                table: "user_account",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "google_subject",
                table: "user_account",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_account_google_subject",
                table: "user_account",
                column: "google_subject",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_user_account_sign_in_method",
                table: "user_account",
                sql: "password_hash IS NOT NULL OR google_subject IS NOT NULL");

            migrationBuilder.Sql($"GRANT UPDATE (google_subject, password_hash) ON user_account TO {AppWrite};");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"REVOKE UPDATE (google_subject, password_hash) ON user_account FROM {AppWrite};");

            migrationBuilder.DropIndex(
                name: "ix_user_account_google_subject",
                table: "user_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_user_account_sign_in_method",
                table: "user_account");

            migrationBuilder.DropColumn(
                name: "google_subject",
                table: "user_account");

            migrationBuilder.AlterColumn<string>(
                name: "password_hash",
                table: "user_account",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }
    }
}
