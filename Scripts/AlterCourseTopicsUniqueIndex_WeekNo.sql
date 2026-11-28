-- Allow the same topic title under the same parent in different weeks
-- (e.g. root "Laboratory" once per week for CAI-262 outline).
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ__CourseTo__4A97F2CC62E3E420' AND parent_object_id = OBJECT_ID(N'dbo.CourseTopics'))
    ALTER TABLE [dbo].[CourseTopics] DROP CONSTRAINT [UQ__CourseTo__4A97F2CC62E3E420];
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_CourseTopics_ProgramCourse_Session_Parent_Title' AND object_id = OBJECT_ID(N'dbo.CourseTopics'))
    DROP INDEX [UQ_CourseTopics_ProgramCourse_Session_Parent_Title] ON [dbo].[CourseTopics];
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_CourseTopics_Session' AND object_id = OBJECT_ID(N'dbo.CourseTopics'))
    DROP INDEX [UQ_CourseTopics_Session] ON [dbo].[CourseTopics];
GO

CREATE UNIQUE NONCLUSTERED INDEX [UQ_CourseTopics_Session]
ON [dbo].[CourseTopics] ([ProgramCourseID], [SessionID], [ParentTopicID], [WeekNo], [TopicTitle])
WHERE ([SessionID] IS NOT NULL);
GO
