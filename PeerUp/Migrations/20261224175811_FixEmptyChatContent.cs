using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeerUp.Migrations
{
    /// <inheritdoc />
    public partial class FixEmptyChatContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ChatMessages_ContentNotEmpty",
                table: "ChatMessages");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_ChatMessages_ContentNotEmpty",
                table: "ChatMessages",
                sql: "[Content] <> ''");
        }
    }
}
