/*
  Moves the BSAI sections out of the BSCS program into the BSAI (Artificial Intelligence) program.

  - Sections keep their IDs, so students, enrollments, attendance, marks, results and folders stay attached.
  - PLOs are copied from BSCS to BSAI (BSAI has none), so CLO-PLO mappings and PLO results keep working.
  - Course content (CLOs, topics, mappings, approvals):
      only BSAI sections take the course  -> the content moves
      BSCS/BSSE sections also take it     -> BSAI gets its own copy; BSCS keeps the original
  Everything is one transaction: if a check at the end fails, nothing is changed.
  Safe to run again: it does nothing when no BSAI section is left under BSCS.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
BEGIN TRANSACTION;

DECLARE @Cs INT = (SELECT ProgramID FROM AcademicPrograms WHERE ProgramCode = N'BSCS');
DECLARE @Ai INT = (SELECT ProgramID FROM AcademicPrograms WHERE ProgramCode = N'BSAI');

DECLARE @Sec TABLE (SectionID INT PRIMARY KEY, OldSession INT);
INSERT @Sec SELECT s.SectionID, s.SessionID
FROM Sections s JOIN AcademicSessions a ON a.SessionID = s.SessionID
WHERE a.ProgramID = @Cs AND s.SectionName LIKE N'BSAI%';

IF @Cs IS NULL OR @Ai IS NULL OR NOT EXISTS (SELECT 1 FROM @Sec)
BEGIN
    PRINT 'Nothing to move.';
    COMMIT; RETURN;
END;
IF (SELECT COUNT(DISTINCT OldSession) FROM @Sec) <> 1 OR EXISTS (SELECT 1 FROM PLOs WHERE ProgramID = @Ai)
   OR EXISTS (SELECT 1 FROM CLOs c JOIN AcademicProgramCourses pc ON pc.ProgramCourseID = c.ProgramCourseID WHERE pc.ProgramID = @Ai)
    THROW 50001, 'BSAI already has PLOs or CLOs, or more than one session is involved. Move these by hand.', 1;

DECLARE @OldSes INT = (SELECT TOP 1 OldSession FROM @Sec), @NewSes INT;
INSERT AcademicSessions (ProgramID, SessionTitle, AcademicYear, StartDate)
SELECT @Ai, SessionTitle, AcademicYear, StartDate FROM AcademicSessions WHERE SessionID = @OldSes;
SET @NewSes = SCOPE_IDENTITY();

-- The offered courses that move with the sections
DECLARE @Oc TABLE (OfferedCourseID INT PRIMARY KEY, CourseID INT, TeacherUserID INT);
INSERT @Oc SELECT OfferedCourseID, CourseID, TeacherUserID FROM OfferedCourses WHERE SectionID IN (SELECT SectionID FROM @Sec);

-- Old and new program-course of every course. Shared = BSCS still teaches it after the move.
INSERT AcademicProgramCourses (ProgramID, CourseID)
SELECT DISTINCT @Ai, CourseID FROM @Oc o
WHERE NOT EXISTS (SELECT 1 FROM AcademicProgramCourses pc WHERE pc.ProgramID = @Ai AND pc.CourseID = o.CourseID);
DECLARE @Pc TABLE (OldPc INT PRIMARY KEY, NewPc INT, CourseID INT, Shared BIT);
INSERT @Pc
SELECT cs.ProgramCourseID, ai.ProgramCourseID, cs.CourseID,
       CASE WHEN EXISTS (SELECT 1 FROM OfferedCourses o JOIN Sections s ON s.SectionID = o.SectionID
                         WHERE o.CourseID = cs.CourseID AND s.SessionID = @OldSes
                           AND s.SectionID NOT IN (SELECT SectionID FROM @Sec)) THEN 1 ELSE 0 END
FROM AcademicProgramCourses cs
JOIN AcademicProgramCourses ai ON ai.CourseID = cs.CourseID AND ai.ProgramID = @Ai
WHERE cs.ProgramID = @Cs AND cs.CourseID IN (SELECT CourseID FROM @Oc);

-- PLOs
DECLARE @Plo TABLE (OldId INT PRIMARY KEY, NewId INT);
MERGE PLOs AS t USING (SELECT * FROM PLOs WHERE ProgramID = @Cs) AS s ON 1 = 0
WHEN NOT MATCHED THEN INSERT (ProgramID, PLOCode, PLODescription, OutcomeStatus) VALUES (@Ai, s.PLOCode, s.PLODescription, s.OutcomeStatus)
OUTPUT s.PLOID, inserted.PLOID INTO @Plo;
INSERT ProgramCoursePLOMappings (ProgramCourseID, PLOID, Percentage, MappedByUserID)
SELECT pc.NewPc, pl.NewId, m.Percentage, m.MappedByUserID
FROM ProgramCoursePLOMappings m JOIN @Pc pc ON pc.OldPc = m.ProgramCourseID JOIN @Plo pl ON pl.OldId = m.PLOID;

-- Shared courses: copy approvals, CLOs, topics and mappings
DECLARE @Sub TABLE (OldId INT PRIMARY KEY, NewId INT);
MERGE ProgramCourseContentSubmissions AS t
USING (SELECT x.*, pc.NewPc FROM ProgramCourseContentSubmissions x JOIN @Pc pc ON pc.OldPc = x.ProgramCourseID AND pc.Shared = 1 WHERE x.SessionID = @OldSes) AS s ON 1 = 0
WHEN NOT MATCHED THEN INSERT (ProgramCourseID, SessionID, ContentTypeID, SubmittedByUserID, SubmittedAt, SubmissionStatus, ReviewedByUserID, ReviewedAt, HodFeedback, VersionNo, IsCurrentApproved)
VALUES (s.NewPc, @NewSes, s.ContentTypeID, s.SubmittedByUserID, s.SubmittedAt, s.SubmissionStatus, s.ReviewedByUserID, s.ReviewedAt, s.HodFeedback, s.VersionNo, s.IsCurrentApproved)
OUTPUT s.SubmissionID, inserted.SubmissionID INTO @Sub;

DECLARE @Clo TABLE (OldId INT PRIMARY KEY, NewId INT);
MERGE CLOs AS t
USING (SELECT c.*, pc.NewPc, sb.NewId AS NewSub FROM CLOs c JOIN @Pc pc ON pc.OldPc = c.ProgramCourseID AND pc.Shared = 1 LEFT JOIN @Sub sb ON sb.OldId = c.SubmissionID WHERE c.SessionID = @OldSes) AS s ON 1 = 0
WHEN NOT MATCHED THEN INSERT (ProgramCourseID, CLOCode, CLODescription, OutcomeStatus, ApprovalStatus, SubmittedByUserID, SubmittedAt, ApprovedByUserID, ApprovedAt, RejectionReason, SessionID, ContentStatus, SubmissionID)
VALUES (s.NewPc, s.CLOCode, s.CLODescription, s.OutcomeStatus, s.ApprovalStatus, s.SubmittedByUserID, s.SubmittedAt, s.ApprovedByUserID, s.ApprovedAt, s.RejectionReason, @NewSes, s.ContentStatus, s.NewSub)
OUTPUT s.CLOID, inserted.CLOID INTO @Clo;

DECLARE @Top TABLE (OldId INT PRIMARY KEY, NewId INT, OldParent INT);
MERGE CourseTopics AS t
USING (SELECT c.*, pc.NewPc, sb.NewId AS NewSub FROM CourseTopics c JOIN @Pc pc ON pc.OldPc = c.ProgramCourseID AND pc.Shared = 1 LEFT JOIN @Sub sb ON sb.OldId = c.SubmissionID WHERE c.SessionID = @OldSes) AS s ON 1 = 0
WHEN NOT MATCHED THEN INSERT (ProgramCourseID, ParentTopicID, WeekNo, TopicTitle, TopicDescription, DisplayOrder, SessionID, ContentStatus, SubmissionID)
VALUES (s.NewPc, s.ParentTopicID, s.WeekNo, s.TopicTitle, s.TopicDescription, s.DisplayOrder, @NewSes, s.ContentStatus, s.NewSub)
OUTPUT s.TopicID, inserted.TopicID, s.ParentTopicID INTO @Top;
UPDATE c SET ParentTopicID = p.NewId FROM CourseTopics c JOIN @Top m ON m.NewId = c.TopicID JOIN @Top p ON p.OldId = m.OldParent;

INSERT CourseTopicCLOMappings (TopicID, CLOID)
SELECT tp.NewId, cl.NewId FROM CourseTopicCLOMappings m JOIN @Top tp ON tp.OldId = m.TopicID JOIN @Clo cl ON cl.OldId = m.CLOID;
INSERT PLOCLOMappings (ProgramCourseID, PLOID, CLOID, Percentage, UpdatedByUserID, SessionID, ContentStatus, SubmissionID)
SELECT pc.NewPc, pl.NewId, cl.NewId, m.Percentage, m.UpdatedByUserID, @NewSes, m.ContentStatus, sb.NewId
FROM PLOCLOMappings m JOIN @Pc pc ON pc.OldPc = m.ProgramCourseID JOIN @Clo cl ON cl.OldId = m.CLOID JOIN @Plo pl ON pl.OldId = m.PLOID LEFT JOIN @Sub sb ON sb.OldId = m.SubmissionID
WHERE m.SessionID = @OldSes;
INSERT CourseAssessmentTypeCLOMappings (ProgramCourseID, AssessmentTypeID, CLOID, Percentage, UpdatedByUserID, SessionID, ContentStatus, SubmissionID)
SELECT pc.NewPc, m.AssessmentTypeID, cl.NewId, m.Percentage, m.UpdatedByUserID, @NewSes, m.ContentStatus, sb.NewId
FROM CourseAssessmentTypeCLOMappings m JOIN @Pc pc ON pc.OldPc = m.ProgramCourseID JOIN @Clo cl ON cl.OldId = m.CLOID LEFT JOIN @Sub sb ON sb.OldId = m.SubmissionID
WHERE m.SessionID = @OldSes;
INSERT CourseSessionTaskTypes (ProgramCourseID, SessionID, AssessmentTypeID, DisplayOrder, CreatedAt)
SELECT pc.NewPc, @NewSes, m.AssessmentTypeID, m.DisplayOrder, m.CreatedAt
FROM CourseSessionTaskTypes m JOIN @Pc pc ON pc.OldPc = m.ProgramCourseID AND pc.Shared = 1 WHERE m.SessionID = @OldSes;

-- Point the moved sections' questions, progress and attainment at the copies
UPDATE m SET CLOID = cl.NewId
FROM AssessmentQuestionCLOMappings m JOIN AssessmentQuestions k ON k.QuestionID = m.QuestionID
JOIN Assessments a ON a.AssessmentID = k.AssessmentID JOIN @Oc o ON o.OfferedCourseID = a.OfferedCourseID JOIN @Clo cl ON cl.OldId = m.CLOID;
UPDATE m SET TopicID = tp.NewId FROM OfferedCourseTopicProgress m JOIN @Oc o ON o.OfferedCourseID = m.OfferedCourseID JOIN @Top tp ON tp.OldId = m.TopicID;
UPDATE m SET CLOID = cl.NewId FROM CLOAttainmentResults m JOIN @Oc o ON o.OfferedCourseID = m.OfferedCourseID JOIN @Clo cl ON cl.OldId = m.CLOID;
UPDATE m SET PLOID = pl.NewId FROM PLOAttainmentResults m JOIN @Oc o ON o.OfferedCourseID = m.OfferedCourseID JOIN @Plo pl ON pl.OldId = m.PLOID;

-- Courses only BSAI takes: move the content itself
UPDATE m SET ProgramCourseID = pc.NewPc, SessionID = @NewSes FROM ProgramCourseContentSubmissions m JOIN @Pc pc ON pc.OldPc = m.ProgramCourseID AND pc.Shared = 0 WHERE m.SessionID = @OldSes;
UPDATE m SET ProgramCourseID = pc.NewPc, SessionID = @NewSes FROM CLOs m JOIN @Pc pc ON pc.OldPc = m.ProgramCourseID AND pc.Shared = 0 WHERE m.SessionID = @OldSes;
UPDATE m SET ProgramCourseID = pc.NewPc, SessionID = @NewSes FROM CourseTopics m JOIN @Pc pc ON pc.OldPc = m.ProgramCourseID AND pc.Shared = 0 WHERE m.SessionID = @OldSes;
UPDATE m SET ProgramCourseID = pc.NewPc, SessionID = @NewSes, PLOID = pl.NewId FROM PLOCLOMappings m JOIN @Pc pc ON pc.OldPc = m.ProgramCourseID AND pc.Shared = 0 JOIN @Plo pl ON pl.OldId = m.PLOID WHERE m.SessionID = @OldSes;
UPDATE m SET ProgramCourseID = pc.NewPc, SessionID = @NewSes FROM CourseAssessmentTypeCLOMappings m JOIN @Pc pc ON pc.OldPc = m.ProgramCourseID AND pc.Shared = 0 WHERE m.SessionID = @OldSes;
UPDATE m SET ProgramCourseID = pc.NewPc, SessionID = @NewSes FROM CourseSessionTaskTypes m JOIN @Pc pc ON pc.OldPc = m.ProgramCourseID AND pc.Shared = 0 WHERE m.SessionID = @OldSes;

-- Teacher permissions follow the teacher into BSAI; they leave BSCS only when the teacher no longer teaches the course there
INSERT TeacherPermissions (TeacherUserID, ProgramCourseID, PermissionTypeID, HODUserID, IsAllowed)
SELECT p.TeacherUserID, pc.NewPc, p.PermissionTypeID, p.HODUserID, p.IsAllowed
FROM TeacherPermissions p JOIN @Pc pc ON pc.OldPc = p.ProgramCourseID
WHERE EXISTS (SELECT 1 FROM @Oc o WHERE o.CourseID = pc.CourseID AND o.TeacherUserID = p.TeacherUserID)
  AND NOT EXISTS (SELECT 1 FROM TeacherPermissions x WHERE x.TeacherUserID = p.TeacherUserID AND x.ProgramCourseID = pc.NewPc AND x.PermissionTypeID = p.PermissionTypeID);
DELETE p FROM TeacherPermissions p JOIN @Pc pc ON pc.OldPc = p.ProgramCourseID
WHERE EXISTS (SELECT 1 FROM @Oc o WHERE o.CourseID = pc.CourseID AND o.TeacherUserID = p.TeacherUserID)
  AND NOT EXISTS (SELECT 1 FROM OfferedCourses o JOIN Sections s ON s.SectionID = o.SectionID JOIN AcademicSessions a ON a.SessionID = s.SessionID
                  WHERE a.ProgramID = @Cs AND o.CourseID = pc.CourseID AND o.TeacherUserID = p.TeacherUserID AND s.SectionID NOT IN (SELECT SectionID FROM @Sec));

-- Finally the sections themselves
UPDATE Sections SET SessionID = @NewSes WHERE SectionID IN (SELECT SectionID FROM @Sec);
DELETE c FROM HodOfferingProgressCache c JOIN @Oc o ON o.OfferedCourseID = c.OfferedCourseID; -- rebuilt by the app

-- Checks: nothing of a moved section may still point at a BSCS record
IF EXISTS (SELECT 1 FROM AssessmentQuestionCLOMappings m JOIN AssessmentQuestions k ON k.QuestionID = m.QuestionID JOIN Assessments a ON a.AssessmentID = k.AssessmentID JOIN @Oc o ON o.OfferedCourseID = a.OfferedCourseID JOIN CLOs c ON c.CLOID = m.CLOID JOIN AcademicProgramCourses pc ON pc.ProgramCourseID = c.ProgramCourseID WHERE pc.ProgramID <> @Ai OR pc.CourseID <> o.CourseID)
 OR EXISTS (SELECT 1 FROM OfferedCourseTopicProgress m JOIN @Oc o ON o.OfferedCourseID = m.OfferedCourseID JOIN CourseTopics c ON c.TopicID = m.TopicID JOIN AcademicProgramCourses pc ON pc.ProgramCourseID = c.ProgramCourseID WHERE pc.ProgramID <> @Ai)
 OR EXISTS (SELECT 1 FROM CLOAttainmentResults m JOIN @Oc o ON o.OfferedCourseID = m.OfferedCourseID JOIN CLOs c ON c.CLOID = m.CLOID JOIN AcademicProgramCourses pc ON pc.ProgramCourseID = c.ProgramCourseID WHERE pc.ProgramID <> @Ai)
 OR EXISTS (SELECT 1 FROM PLOAttainmentResults m JOIN @Oc o ON o.OfferedCourseID = m.OfferedCourseID JOIN PLOs p ON p.PLOID = m.PLOID WHERE p.ProgramID <> @Ai)
 OR EXISTS (SELECT 1 FROM PLOCLOMappings m JOIN PLOs p ON p.PLOID = m.PLOID JOIN AcademicProgramCourses pc ON pc.ProgramCourseID = m.ProgramCourseID JOIN CLOs c ON c.CLOID = m.CLOID WHERE p.ProgramID <> pc.ProgramID OR c.ProgramCourseID <> m.ProgramCourseID)
    THROW 50002, 'Check failed: some BSAI data still points at BSCS. Nothing was changed.', 1;

DECLARE @n INT = (SELECT COUNT(*) FROM @Sec), @m INT = (SELECT COUNT(*) FROM @Oc);
COMMIT;
PRINT CONCAT('Moved ', @n, ' sections and ', @m, ' offered courses to BSAI.');
GO
