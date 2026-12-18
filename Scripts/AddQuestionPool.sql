-- QUESTION-POOL: run this script once BEFORE you switch the feature on. It only adds one new table.
-- Questions suggested by any teacher of a course for the shared Mid / Final paper.
IF OBJECT_ID(N'dbo.ExamQuestionProposals') IS NULL
CREATE TABLE dbo.ExamQuestionProposals (
    ProposalID       INT IDENTITY(1,1) PRIMARY KEY,
    ProgramCourseID  INT           NOT NULL REFERENCES dbo.AcademicProgramCourses(ProgramCourseID),
    SessionID        INT           NOT NULL REFERENCES dbo.AcademicSessions(SessionID),
    ExamType         NVARCHAR(10)  NOT NULL CHECK (ExamType IN (N'Mid', N'Final')),
    CLOID            INT           NOT NULL REFERENCES dbo.CLOs(CLOID),
    QuestionText     NVARCHAR(MAX) NOT NULL,
    Marks            DECIMAL(6,2)  NOT NULL CHECK (Marks > 0),
    ProposedByUserID INT           NOT NULL REFERENCES dbo.Users(UserID),
    Status           NVARCHAR(20)  NOT NULL DEFAULT N'Proposed'
                     CHECK (Status IN (N'Proposed', N'Accepted', N'Rejected')),
    RejectReason     NVARCHAR(500) NULL,
    CreatedAt        DATETIME2     NOT NULL DEFAULT SYSDATETIME()
);
