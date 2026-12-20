using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PeerUp.Migrations
{
    /// <inheritdoc />
    public partial class AddSqlObjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
            CREATE TABLE RequestStatusHistory (
                Id INT IDENTITY(1,1) PRIMARY KEY,
                RequestId INT NOT NULL,
                OldStatus TINYINT NOT NULL,
                NewStatus TINYINT NOT NULL,
                ChangedAt DATETIME2 NOT NULL CONSTRAINT DF_RSH_ChangedAt DEFAULT (GETDATE())
            );");

            migrationBuilder.Sql(@"
            CREATE TRIGGER trg_BuddyRequests_StatusAudit
            ON BuddyRequests
            AFTER UPDATE
            AS
            BEGIN
                SET NOCOUNT ON;
                INSERT INTO RequestStatusHistory (RequestId, OldStatus, NewStatus)
                SELECT i.Id, d.Status, i.Status
                FROM inserted i
                INNER JOIN deleted d ON i.Id = d.Id
                WHERE i.Status <> d.Status;
            END");

            migrationBuilder.Sql(@"
            CREATE FUNCTION fn_UserAcceptedPairsCount(@UserId INT)
            RETURNS INT
            AS
            BEGIN
                DECLARE @cnt INT;
                SELECT @cnt = COUNT(*) FROM BuddyRequests
                WHERE Status = 1 AND (SenderId = @UserId OR ReceiverId = @UserId);
                RETURN @cnt;
            END");

            migrationBuilder.Sql(@"
            CREATE PROCEDURE sp_GetUserActivityStats
            AS
            BEGIN
                SET NOCOUNT ON;
                SELECT u.Id AS UserId, u.Email,
                       dbo.fn_UserAcceptedPairsCount(u.Id) AS AcceptedPairs,
                       (SELECT COUNT(*) FROM ChatMessages m WHERE m.SenderId = u.Id) AS MessagesSent
                FROM Users u
                ORDER BY AcceptedPairs DESC, MessagesSent DESC;
            END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_BuddyRequests_StatusAudit;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS sp_GetUserActivityStats;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS fn_UserAcceptedPairsCount;");
            migrationBuilder.DropTable("RequestStatusHistory");
        }
    }
}
