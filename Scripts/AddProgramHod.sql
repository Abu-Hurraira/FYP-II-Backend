/*
  One HOD per academic program.
  - AcademicPrograms.HODUserID = the HOD who created the program. The app fills it in automatically.
  - One HOD may own more than one program.
  - Programs made before this change have no recorded creator, so their HOD is set once below.
  Safe to run more than once (it never changes an HOD that is already set).
*/
IF COL_LENGTH('dbo.AcademicPrograms', 'HODUserID') IS NULL
    ALTER TABLE dbo.AcademicPrograms ADD HODUserID INT NULL;
GO

IF OBJECT_ID(N'dbo.FK_AcademicPrograms_HODUser', N'F') IS NULL
    ALTER TABLE dbo.AcademicPrograms
        ADD CONSTRAINT FK_AcademicPrograms_HODUser
        FOREIGN KEY (HODUserID) REFERENCES dbo.Users (UserID);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AcademicPrograms_HODUserID')
    CREATE INDEX IX_AcademicPrograms_HODUserID ON dbo.AcademicPrograms (HODUserID);
GO

UPDATE p
SET HODUserID = u.UserID
FROM dbo.AcademicPrograms p
JOIN (VALUES
    (N'BSCS', N'munir@biit.edu.pk'),
    (N'BSSS', N'mohsin@biit.edu.pk'),
    (N'BSAI', N'iram@biit.edu.pk')
) existing (ProgramCode, Email) ON existing.ProgramCode = p.ProgramCode
JOIN dbo.Users u ON u.Email = existing.Email
WHERE p.HODUserID IS NULL;
GO
