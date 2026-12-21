using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeerUp.Migrations
{
    /// <inheritdoc />
    public partial class AddComplaintModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ModeratorComment",
                table: "Complaints",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModeratorId",
                table: "Complaints",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Complaints_ModeratorId",
                table: "Complaints",
                column: "ModeratorId");

            migrationBuilder.CreateIndex(
                name: "IX_Complaints_ReporterId_ReportedUserId_Status",
                table: "Complaints",
                columns: new[] { "ReporterId", "ReportedUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Complaints_Status",
                table: "Complaints",
                column: "Status");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Complaints_NotSelfReport",
                table: "Complaints",
                sql: "[ReporterId] <> [ReportedUserId]");

            migrationBuilder.AddForeignKey(
                name: "FK_Complaints_Users_ModeratorId",
                table: "Complaints",
                column: "ModeratorId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Complaints_Users_ReportedUserId",
                table: "Complaints",
                column: "ReportedUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Complaints_Users_ReporterId",
                table: "Complaints",
                column: "ReporterId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Complaints_Users_ModeratorId",
                table: "Complaints");

            migrationBuilder.DropForeignKey(
                name: "FK_Complaints_Users_ReportedUserId",
                table: "Complaints");

            migrationBuilder.DropForeignKey(
                name: "FK_Complaints_Users_ReporterId",
                table: "Complaints");

            migrationBuilder.DropIndex(
                name: "IX_Complaints_ModeratorId",
                table: "Complaints");

            migrationBuilder.DropIndex(
                name: "IX_Complaints_ReporterId_ReportedUserId_Status",
                table: "Complaints");

            migrationBuilder.DropIndex(
                name: "IX_Complaints_Status",
                table: "Complaints");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Complaints_NotSelfReport",
                table: "Complaints");

            migrationBuilder.DropColumn(
                name: "ModeratorComment",
                table: "Complaints");

            migrationBuilder.DropColumn(
                name: "ModeratorId",
                table: "Complaints");
        }
    }
}
