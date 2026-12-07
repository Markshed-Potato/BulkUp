using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BulkUp.Migrations
{
    public partial class ReplaceIdentityWithSupabaseAuth : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BodyWeightLogs_AspNetUsers_OwnerId",
                table: "BodyWeightLogs");
            migrationBuilder.DropForeignKey(
                name: "FK_MealLogs_AspNetUsers_OwnerId",
                table: "MealLogs");
            migrationBuilder.DropForeignKey(
                name: "FK_UserProfiles_AspNetUsers_OwnerId",
                table: "UserProfiles");
            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutRoutines_AspNetUsers_OwnerId",
                table: "WorkoutRoutines");
            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutSessions_AspNetUsers_OwnerId",
                table: "WorkoutSessions");

            migrationBuilder.CreateTable(
                name: "DataProtectionKeys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FriendlyName = table.Column<string>(type: "TEXT", nullable: true),
                    Xml = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "DataProtectionKeys");
            migrationBuilder.AddForeignKey(
                name: "FK_BodyWeightLogs_AspNetUsers_OwnerId",
                table: "BodyWeightLogs",
                column: "OwnerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(
                name: "FK_MealLogs_AspNetUsers_OwnerId",
                table: "MealLogs",
                column: "OwnerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(
                name: "FK_UserProfiles_AspNetUsers_OwnerId",
                table: "UserProfiles",
                column: "OwnerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutRoutines_AspNetUsers_OwnerId",
                table: "WorkoutRoutines",
                column: "OwnerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutSessions_AspNetUsers_OwnerId",
                table: "WorkoutSessions",
                column: "OwnerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
