/* QUESTION-POOL (switched off): what the screen sends. TO SWITCH ON: add one more / at the very start of this file, so it begins with //*

namespace FolderManagementSystemAPI.DTOs;

/// <summary>Input: a teacher suggests a question.</summary>
public class ProposeQuestionDto
{
    public string ExamType { get; set; } = "Mid";
    public int CloId { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public decimal Marks { get; set; }
}

/// <summary>Input: the paper setter puts a suggested question on the paper.</summary>
public class AcceptQuestionDto
{
    public int AssessmentId { get; set; }

    /// <summary>How much of this CLO's share the question covers (1-100).</summary>
    public decimal CoveragePercent { get; set; }
}

/// <summary>Input: the paper setter refuses a suggested question.</summary>
public class RejectQuestionDto
{
    public string Reason { get; set; } = string.Empty;
}

//*/
