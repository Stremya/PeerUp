using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeerUp.Migrations
{
    /// <inheritdoc />
    public partial class AddAvatarToProfileAndFixFKs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AvatarPath",
                table: "Profiles",
                type: "nvarchar(max)",
                nullable: true);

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

            migrationBuilder.DropColumn(
                name: "AvatarPath",
                table: "Profiles");
        }
    }
}
