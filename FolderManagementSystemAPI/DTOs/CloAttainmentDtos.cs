// Data shapes for marks entry, CLO-Task design and CLO/PLO attainment results (class, student and program
// level).
namespace FolderManagementSystemAPI.DTOs;

/// <summary>A student on the roster of an offered course.</summary>
public class CloAttainmentStudentDto
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string AridNo { get; set; } = string.Empty;
}

/// <summary>A question column on the marks entry sheet.</summary>
public class MarksSheetQuestionDto
{
    public int QuestionId { get; set; }
    public string QuestionNo { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public decimal MaxMarks { get; set; }
    public List<string> CloCodes { get; set; } = new();
}

/// <summary>One student's marks per question on the marks sheet, with total and percentage.</summary>
public class MarksSheetStudentRowDto
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string AridNo { get; set; } = string.Empty;
    public Dictionary<int, decimal?> MarksByQuestionId { get; set; } = new();
    /// <summary>Sum of obtained marks across gradeable questions on the paper scale (null if none entered).</summary>
    public decimal? TotalObtained { get; set; }
    /// <summary>Paper marks converted into assessment TotalMarks weight (null if none entered).</summary>
    public decimal? ConvertedObtained { get; set; }
    /// <summary>Percentage of paper performance (= converted / TotalMarks when TotalMarks set).</summary>
    public decimal? Percentage { get; set; }
}

/// <summary>The marks entry sheet of one assessment: questions and student rows.</summary>
public class AssessmentMarksSheetDto
{
    public int AssessmentId { get; set; }
    public string AssessmentTitle { get; set; } = string.Empty;
    public string AssessmentTypeName { get; set; } = string.Empty;
    public int? AssessmentNo { get; set; }
    /// <summary>Official assessment weight in the course (e.g. Assignment = 50).</summary>
    public decimal? TotalMarks { get; set; }
    /// <summary>Sum of gradeable question/part max marks on the paper scale.</summary>
    public decimal PaperMaxMarks { get; set; }
    public bool IsSetupComplete { get; set; }
    public List<MarksSheetQuestionDto> Questions { get; set; } = new();
    public List<MarksSheetStudentRowDto> Students { get; set; } = new();
}

/// <summary>Input: save marks for many students and questions.</summary>
public class SaveAssessmentMarksDto
{
    public int TeacherUserId { get; set; }
    public List<SaveStudentQuestionMarkDto> Marks { get; set; } = new();
}

/// <summary>Input: one student's marks on one question (null clears it).</summary>
public class SaveStudentQuestionMarkDto
{
    public int StudentId { get; set; }
    public int QuestionId { get; set; }
    public decimal? ObtainedMarks { get; set; }
}

/// <summary>A CLO column in the CLO-Task design grid.</summary>
public class CloAssessmentDesignColumnDto
{
    public int CloId { get; set; }
    public string CloCode { get; set; } = string.Empty;
    public string CloDescription { get; set; } = string.Empty;
}

/// <summary>One assessment-type row in the CLO-Task design grid with % per CLO.</summary>
public class CloAssessmentDesignRowDto
{
    public int AssessmentTypeId { get; set; }
    public string AssessmentTypeName { get; set; } = string.Empty;
    public Dictionary<int, decimal?> PercentagesByCloId { get; set; } = new();
}

/// <summary>
/// The CLO-Task design grid of a program course and session, with CLO column totals.
/// </summary>
public class CloAssessmentDesignDto
{
    public int ProgramCourseId { get; set; }
    public int SessionId { get; set; }
    public List<CloAssessmentDesignColumnDto> Clos { get; set; } = new();
    public List<CloAssessmentDesignRowDto> Rows { get; set; } = new();
    public Dictionary<int, decimal> CloColumnTotals { get; set; } = new();
}

/// <summary>Input: save one cell (assessment type x CLO %) of the design grid.</summary>
public class SaveCloAssessmentDesignCellDto
{
    public int TeacherUserId { get; set; }
    public int? SessionId { get; set; }
    public int? OfferedCourseId { get; set; }
    public int AssessmentTypeId { get; set; }
    public int CloId { get; set; }
    public decimal? Percentage { get; set; }
}

/// <summary>
/// How one assessment type contributed to a CLO's attainment (local % x design share).
/// </summary>
public class CloTypeContributionDto
{
    public string AssessmentTypeName { get; set; } = string.Empty;
    public decimal DesignSharePercent { get; set; }
    public decimal? LocalAttainmentPercent { get; set; }
    public decimal WeightedContribution { get; set; }
    public string? Note { get; set; }
}

/// <summary>Calculated attainment of one CLO with its per-type breakdown.</summary>
public class CloAttainmentResultItemDto
{
    public int CloId { get; set; }
    public string CloCode { get; set; } = string.Empty;
    public string CloDescription { get; set; } = string.Empty;
    public decimal AttainmentPercentage { get; set; }
    public List<CloTypeContributionDto> Contributions { get; set; } = new();
}

/// <summary>CLO attainment results of a section with warnings.</summary>
public class CloAttainmentResultsDto
{
    public int OfferedCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public DateTime? CalculatedAt { get; set; }
    public List<CloAttainmentResultItemDto> Results { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>Input: run the CLO attainment calculation.</summary>
public class CalculateCloAttainmentDto
{
    public int TeacherUserId { get; set; }
}

/// <summary>How one CLO contributed to a PLO's attainment (CLO % x mapping %).</summary>
public class PloCloContributionDto
{
    public int CloId { get; set; }
    public string CloCode { get; set; } = string.Empty;
    public decimal MappingPercent { get; set; }
    public decimal? CloAttainmentPercent { get; set; }
    public decimal WeightedContribution { get; set; }
    public string? Note { get; set; }
}

/// <summary>Calculated attainment of one PLO with its per-CLO breakdown.</summary>
public class PloAttainmentResultItemDto
{
    public int PloId { get; set; }
    public string PloCode { get; set; } = string.Empty;
    public string PloDescription { get; set; } = string.Empty;
    public decimal AttainmentPercentage { get; set; }
    public List<PloCloContributionDto> Contributions { get; set; } = new();
}

/// <summary>PLO attainment results of a section with warnings.</summary>
public class PloAttainmentResultsDto
{
    public int OfferedCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public DateTime? CalculatedAt { get; set; }
    public bool HasCloPloMapping { get; set; }
    public List<PloAttainmentResultItemDto> Results { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>CLO and PLO results returned together after "calculate all".</summary>
public class SubjectAttainmentBundleDto
{
    public CloAttainmentResultsDto Clo { get; set; } = new();
    public PloAttainmentResultsDto Plo { get; set; } = new();
}

/// <summary>One bar of the CLO progress chart on the attainment dashboard.</summary>
public class CloProgressChartItemDto
{
    public int CloId { get; set; }
    public string CloCode { get; set; } = string.Empty;
    public string CloDescription { get; set; } = string.Empty;
    public decimal AttainmentPercentage { get; set; }
    public bool IsMapped { get; set; }
    public List<CloTypeContributionDto> MappedBreakdown { get; set; } = new();
}

/// <summary>One bar of the PLO progress chart on the attainment dashboard.</summary>
public class PloProgressChartItemDto
{
    public int PloId { get; set; }
    public string PloCode { get; set; } = string.Empty;
    public string PloDescription { get; set; } = string.Empty;
    public decimal AttainmentPercentage { get; set; }
    public bool IsMapped { get; set; }
    public List<PloCloContributionDto> MappedBreakdown { get; set; } = new();
}

/// <summary>
/// Attainment dashboard of a section: design grid, attainment cells, CLO/PLO progress and warnings.
/// </summary>
public class SubjectAttainmentDashboardDto
{
    public int OfferedCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public DateTime? CalculatedAt { get; set; }
    public bool HasCloTaskMapping { get; set; }
    public bool HasCloPloMapping { get; set; }
    /// <summary>Task×CLO design (for Results matrices).</summary>
    public CloAssessmentDesignDto Design { get; set; } = new();
    /// <summary>Live marks-based local/weighted cells for Results matrices (not question coverage).</summary>
    public List<AssessmentFolderCompletionCellDto> AttainmentCells { get; set; } = new();
    public List<CloProgressChartItemDto> CloProgress { get; set; } = new();
    public List<PloProgressChartItemDto> PloProgress { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// Master Folder → Assessment: design matrix, question-coverage completion, and counts.
/// </summary>
public class AssessmentFolderTypeCountDto
{
    public int AssessmentTypeId { get; set; }
    public string AssessmentTypeName { get; set; } = string.Empty;
    public int Count { get; set; }
}

/// <summary>
/// One task-type x CLO cell of the assessment folder overview (design share, local %, weighted %).
/// </summary>
public class AssessmentFolderCompletionCellDto
{
    public int AssessmentTypeId { get; set; }
    public string AssessmentTypeName { get; set; } = string.Empty;
    public int CloId { get; set; }
    public string CloCode { get; set; } = string.Empty;
    /// <summary>CLO and Task design share for this type×CLO (e.g. 30).</summary>
    public decimal DesignSharePercent { get; set; }
    /// <summary>
    /// Assessment: question coverage of this type’s share (0–100).
    /// Results: student local attainment on that type×CLO (0–100).
    /// </summary>
    public decimal? LocalAttainmentPercent { get; set; }
    /// <summary>Local value scaled by design share (e.g. 30 if local=100 and share=30).</summary>
    public decimal WeightedContribution { get; set; }
    public string? Note { get; set; }
}

/// <summary>Overall covered % of one CLO in the assessment folder overview.</summary>
public class AssessmentFolderCloSummaryDto
{
    public int CloId { get; set; }
    public string CloCode { get; set; } = string.Empty;
    public string CloDescription { get; set; } = string.Empty;
    /// <summary>Σ weighted contributions (original-share context).</summary>
    public decimal OverallWeightedPercent { get; set; }
    /// <summary>Average of local attainments across mapped types that have data.</summary>
    public decimal? OverallLocalPercent { get; set; }
}

/// <summary>Assessment folder overview: how well the papers cover the CLO-Task design.</summary>
public class AssessmentFolderOverviewDto
{
    public int OfferedCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public CloAssessmentDesignDto Design { get; set; } = new();
    public List<AssessmentFolderCompletionCellDto> CompletionCells { get; set; } = new();
    public List<AssessmentFolderCloSummaryDto> CloSummaries { get; set; } = new();
    public List<AssessmentFolderTypeCountDto> AssessmentCounts { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>One line of a student's PLO detail (a CLO's obtained vs maximum and pass/fail).</summary>
public class StudentPloDetailItemDto
{
    public string Label { get; set; } = string.Empty;
    public int? CloId { get; set; }
    public string? CloCode { get; set; }
    public string CloDescription { get; set; } = string.Empty;
    public decimal Obtained { get; set; }
    public decimal Maximum { get; set; }
    public decimal? Percent { get; set; }
    public decimal MappingPercent { get; set; }
    public decimal? AttainmentPercent { get; set; }
    public bool Failed { get; set; }
}

/// <summary>A student's score on one PLO, whether failed, and which CLOs to improve.</summary>
public class StudentPloScoreDto
{
    public int PloId { get; set; }
    public string PloCode { get; set; } = string.Empty;
    public string PloDescription { get; set; } = string.Empty;
    public decimal? Percent { get; set; }
    public bool Failed { get; set; }
    public List<StudentPloDetailItemDto> Detail { get; set; } = new();
    public List<string> ClosToPass { get; set; } = new();
    public string PassAdvice { get; set; } = string.Empty;
}

/// <summary>One student's row in the section's student PLO results.</summary>
public class StudentPloResultRowDto
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string AridNo { get; set; } = string.Empty;
    public List<StudentPloScoreDto> Plos { get; set; } = new();
    public List<string> FailedPloCodes { get; set; } = new();
    public List<string> ClosToPass { get; set; } = new();
    public bool FailedByPlo { get; set; }
    public string PassAdvice { get; set; } = string.Empty;
}

/// <summary>Student PLO results of a section (fail threshold, PLO columns, student rows).</summary>
public class StudentPloResultsDto
{
    public int OfferedCourseId { get; set; }
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public decimal FailThresholdPercent { get; set; } = 50m;
    public List<StudentPloScoreDto> PloColumns { get; set; } = new();
    public List<StudentPloResultRowDto> Students { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>A student's PLO summary across all their courses in a program.</summary>
public class StudentProgramPloSummaryDto
{
    public CloAttainmentStudentDto Student { get; set; } = new();
    public int ProgramId { get; set; }
    public string ProgramCode { get; set; } = string.Empty;
    public string ProgramName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public decimal FailThresholdPercent { get; set; } = 50m;
    public List<StudentPloItemDto> Plos { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// Program-level PLO matrix for one student (HOD PLO Results).
/// Course PLO % uses the same formula as the course PLO results:
///   CLO % = Σ(assessment-type attainment × type share), course PLO % = Σ(CLO % × CLO→PLO mapping %).
/// Program PLO % = average of the course PLO % values that have results.
/// </summary>
public class StudentPloMatrixDto
{
    public CloAttainmentStudentDto Student { get; set; } = new();
    public int ProgramId { get; set; }
    public string ProgramCode { get; set; } = string.Empty;
    public string ProgramName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public decimal FailThresholdPercent { get; set; } = 50m;
    public List<StudentPloMatrixPloDto> Plos { get; set; } = new();
    public List<StudentPloMatrixCourseDto> Courses { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>One PLO in a student's program PLO matrix.</summary>
public class StudentPloMatrixPloDto
{
    public int PloId { get; set; }
    public string PloCode { get; set; } = string.Empty;
    public string PloDescription { get; set; } = string.Empty;
    public decimal? Percent { get; set; }
    public bool Failed { get; set; }
    /// <summary>Courses of this student mapped to the PLO.</summary>
    public int MappedCourseCount { get; set; }
    /// <summary>Mapped courses that already have results (the average's denominator).</summary>
    public int ResultCourseCount { get; set; }
    public List<string> Suggestions { get; set; } = new();
}

/// <summary>One course row in a student's program PLO matrix.</summary>
public class StudentPloMatrixCourseDto
{
    public int OfferedCourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public List<StudentPloMatrixCellDto> Cells { get; set; } = new();
}

/// <summary>One course x PLO cell in a student's PLO matrix.</summary>
public class StudentPloMatrixCellDto
{
    public int PloId { get; set; }
    public bool Mapped { get; set; }
    public decimal? Percent { get; set; }
    public bool Failed { get; set; }
    public List<StudentPloDetailItemDto> Clos { get; set; } = new();
}

/// <summary>One student's PLO attainment within one course.</summary>
public class StudentCoursePloDto
{
    public int OfferedCourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public decimal FailThresholdPercent { get; set; } = 50m;
    public List<StudentCoursePloItemDto> Plos { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>A student's result on one PLO inside one course.</summary>
public class StudentCoursePloItemDto
{
    public int PloId { get; set; }
    public string PloCode { get; set; } = string.Empty;
    public string PloDescription { get; set; } = string.Empty;
    public decimal? Percent { get; set; }
    public bool Failed { get; set; }
    public List<StudentPloDetailItemDto> Clos { get; set; } = new();
    public List<string> Suggestions { get; set; } = new();
}

/// <summary>A student's combined score on one PLO across courses.</summary>
public class StudentPloItemDto
{
    public int PloId { get; set; }
    public string PloCode { get; set; } = string.Empty;
    public string PloDescription { get; set; } = string.Empty;
    public decimal Obtained { get; set; }
    public decimal Maximum { get; set; }
    public decimal? Percentage { get; set; }
    public bool Failed { get; set; }
    public int CourseCount { get; set; }
    public List<string> FailedClos { get; set; } = new();
    public string AlertMessage { get; set; } = string.Empty;
    public List<StudentPloCourseScoreDto> Courses { get; set; } = new();
}

/// <summary>A student's score on a PLO from one course.</summary>
public class StudentPloCourseScoreDto
{
    public int OfferedCourseId { get; set; }
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public decimal Obtained { get; set; }
    public decimal Maximum { get; set; }
    public decimal? Percentage { get; set; }
    public bool Failed { get; set; }
    public List<StudentPloCloScoreDto> Clos { get; set; } = new();
}

/// <summary>A student's score on one CLO.</summary>
public class StudentPloCloScoreDto
{
    public int CloId { get; set; }
    public string CloCode { get; set; } = string.Empty;
    public string CloDescription { get; set; } = string.Empty;
    public decimal Obtained { get; set; }
    public decimal Maximum { get; set; }
    public decimal? Percentage { get; set; }
    public bool Failed { get; set; }
}

