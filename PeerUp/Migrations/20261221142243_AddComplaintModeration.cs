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
            // Колонки (добавляем только если их нет)
            migrationBuilder.Sql(@"
                IF COL_LENGTH('dbo.Complaints', 'ModeratorComment') IS NULL
                    ALTER TABLE Complaints ADD ModeratorComment nvarchar(500) NULL;
                IF COL_LENGTH('dbo.Complaints', 'ModeratorId') IS NULL
                    ALTER TABLE Complaints ADD ModeratorId int NULL;");

            // Индексы (только новые; ReporterId/ReportedUserId уже из InitialCreate)
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Complaints_ModeratorId' AND object_id = OBJECT_ID('dbo.Complaints'))
                    CREATE INDEX IX_Complaints_ModeratorId ON Complaints(ModeratorId);
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Complaints_Status' AND object_id = OBJECT_ID('dbo.Complaints'))
                    CREATE INDEX IX_Complaints_Status ON Complaints(Status);
                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Complaints_ReporterId_ReportedUserId_Status' AND object_id = OBJECT_ID('dbo.Complaints'))
                    CREATE INDEX IX_Complaints_ReporterId_ReportedUserId_Status ON Complaints(ReporterId, ReportedUserId, Status);");

            // Внешние ключи (в InitialCreate их не было вообще)
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Complaints_Users_ReporterId')
                    ALTER TABLE Complaints ADD CONSTRAINT FK_Complaints_Users_ReporterId FOREIGN KEY (ReporterId) REFERENCES Users(Id);
                IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Complaints_Users_ReportedUserId')
                    ALTER TABLE Complaints ADD CONSTRAINT FK_Complaints_Users_ReportedUserId FOREIGN KEY (ReportedUserId) REFERENCES Users(Id);
                IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Complaints_Users_ModeratorId')
                    ALTER TABLE Complaints ADD CONSTRAINT FK_Complaints_Users_ModeratorId FOREIGN KEY (ModeratorId) REFERENCES Users(Id) ON DELETE SET NULL;");

            // CHECK: нельзя жаловаться на себя
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Complaints_NotSelfReport' AND parent_object_id = OBJECT_ID('dbo.Complaints'))
                    ALTER TABLE Complaints ADD CONSTRAINT CK_Complaints_NotSelfReport CHECK (ReporterId <> ReportedUserId);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Complaints_NotSelfReport' AND parent_object_id = OBJECT_ID('dbo.Complaints'))
                    ALTER TABLE Complaints DROP CONSTRAINT CK_Complaints_NotSelfReport;
                IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Complaints_Users_ModeratorId')
                    ALTER TABLE Complaints DROP CONSTRAINT FK_Complaints_Users_ModeratorId;
                IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Complaints_Users_ReportedUserId')
                    ALTER TABLE Complaints DROP CONSTRAINT FK_Complaints_Users_ReportedUserId;
                IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Complaints_Users_ReporterId')
                    ALTER TABLE Complaints DROP CONSTRAINT FK_Complaints_Users_ReporterId;
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Complaints_ReporterId_ReportedUserId_Status' AND object_id = OBJECT_ID('dbo.Complaints'))
                    DROP INDEX IX_Complaints_ReporterId_ReportedUserId_Status ON Complaints;
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Complaints_Status' AND object_id = OBJECT_ID('dbo.Complaints'))
                    DROP INDEX IX_Complaints_Status ON Complaints;
                IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Complaints_ModeratorId' AND object_id = OBJECT_ID('dbo.Complaints'))
                    DROP INDEX IX_Complaints_ModeratorId ON Complaints;
                IF COL_LENGTH('dbo.Complaints', 'ModeratorId') IS NOT NULL
                    ALTER TABLE Complaints DROP COLUMN ModeratorId;
                IF COL_LENGTH('dbo.Complaints', 'ModeratorComment') IS NOT NULL
                    ALTER TABLE Complaints DROP COLUMN ModeratorComment;");
        }
    }
}
