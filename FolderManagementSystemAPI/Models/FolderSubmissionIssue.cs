using System;
using System.Collections.Generic;

namespace WebApplication1.Models.TeacherScaffold;

/// <summary>
/// Database table FolderSubmissionIssues: one problem the HOD noted on a folder submission, and whether it is
/// fixed.
/// </summary>
public partial class FolderSubmissionIssue
{
    public int IssueId { get; set; }

    public int SubmissionId { get; set; }

    public string IssueMessage { get; set; } = null!;

    public bool IsResolved { get; set; }

    public virtual FolderSubmission Submission { get; set; } = null!;
}
