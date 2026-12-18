/* QUESTION-POOL (switched off): the table of suggested questions. TO SWITCH ON: add one more / at the very start of this file, so it begins with //*

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FolderManagementSystemAPI.Models;

/// <summary>Database table ExamQuestionProposals: a question suggested for the shared Mid / Final paper.</summary>
[Table("ExamQuestionProposals")]
public class ExamQuestionProposal
{
    [Key]
    [Column("ProposalID")]
    public int ProposalId { get; set; }

    [Column("ProgramCourseID")]
    public int ProgramCourseId { get; set; }

    [Column("SessionID")]
    public int SessionId { get; set; }

    public string ExamType { get; set; } = null!;

    [Column("CLOID")]
    public int CloId { get; set; }

    public string QuestionText { get; set; } = null!;

    [Column(TypeName = "decimal(6, 2)")]
    public decimal Marks { get; set; }

    [Column("ProposedByUserID")]
    public int ProposedByUserId { get; set; }

    public string Status { get; set; } = "Proposed";

    public string? RejectReason { get; set; }

    public DateTime CreatedAt { get; set; }
}

//*/
