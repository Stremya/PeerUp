using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeerUp.Migrations
{
    /// <inheritdoc />
    public partial class AddChatTasksFeature : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BuddyRequests_Users_ReceiverId",
                table: "BuddyRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_BuddyRequests_Users_SenderId",
                table: "BuddyRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_ChatMessages_BuddyRequests_BuddyRequestId",
                table: "ChatMessages");

            migrationBuilder.DropIndex(
                name: "IX_ChatMessages_BuddyRequestId",
                table: "ChatMessages");

            migrationBuilder.DropColumn(
                name: "BuddyRequestId",
                table: "ChatMessages");

            migrationBuilder.CreateTable(
                name: "Tasks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatorUserId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tasks_BuddyRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "BuddyRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Tasks_Users_CreatorUserId",
                        column: x => x.CreatorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CreatorUserId",
                table: "Tasks",
                column: "CreatorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_RequestId",
                table: "Tasks",
                column: "RequestId");

            migrationBuilder.AddForeignKey(
                name: "FK_BuddyRequests_Users_ReceiverId",
                table: "BuddyRequests",
                column: "ReceiverId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BuddyRequests_Users_SenderId",
                table: "BuddyRequests",
                column: "SenderId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BuddyRequests_Users_ReceiverId",
                table: "BuddyRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_BuddyRequests_Users_SenderId",
                table: "BuddyRequests");

            migrationBuilder.DropTable(
                name: "Tasks");

            migrationBuilder.AddColumn<int>(
                name: "BuddyRequestId",
                table: "ChatMessages",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_BuddyRequestId",
                table: "ChatMessages",
                column: "BuddyRequestId");

            migrationBuilder.AddForeignKey(
                name: "FK_BuddyRequests_Users_ReceiverId",
                table: "BuddyRequests",
                column: "ReceiverId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_BuddyRequests_Users_SenderId",
                table: "BuddyRequests",
                column: "SenderId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ChatMessages_BuddyRequests_BuddyRequestId",
                table: "ChatMessages",
                column: "BuddyRequestId",
                principalTable: "BuddyRequests",
                principalColumn: "Id");
        }
    }
}
