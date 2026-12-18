/* QUESTION-POOL (switched off): all the rules. TO SWITCH ON: add one more / at the very start of this file, so it begins with //*

using FolderManagementSystemAPI.DTOs;
using FolderManagementSystemAPI.Models;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models.TeacherScaffold;

namespace FolderManagementSystemAPI.Services;

/// <summary>
/// Question pool: teachers of the same course suggest questions, the allocated paper setter picks them.
/// A broken rule is thrown as InvalidOperationException; the controller turns it into a 400 message.
/// </summary>
public class QuestionPoolService
{
    private readonly FolderManagementDbContext _context;
    private readonly CloAttainmentService _attainment;
    private readonly ContentSubmissionService _submissions;
    private readonly TeacherPermissionService _permissions;
    private readonly NotificationService _notifications;

    public QuestionPoolService(
        FolderManagementDbContext context,
        CloAttainmentService attainment,
        ContentSubmissionService submissions,
        TeacherPermissionService permissions,
        NotificationService notifications)
    {
        _context = context;
        _attainment = attainment;
        _submissions = submissions;
        _permissions = permissions;
        _notifications = notifications;
    }

    public sealed record CloOption(int CloId, string CloCode);

    /// <summary>Course, program and session of this class. Only its own teacher may continue.</summary>
    private async Task<CloAttainmentService.OfferedCourseScope> GetMyCourseAsync(int offeredCourseId, int me)
    {
        var scope = await _attainment.GetScopeForReadAsync(offeredCourseId);
        if (scope == null || scope.TeacherUserId != me)
            throw new InvalidOperationException("This is not your course.");
        return scope;
    }

    /// <summary>True when the HOD allocated this teacher to make the Mid / Final paper.</summary>
    private Task<bool> IsPaperSetterAsync(int me, int offeredCourseId, string examType) =>
        _permissions.HasPermissionForOfferedCourseAsync(me, offeredCourseId,
            examType == "Mid"
                ? TeacherPermissionTypes.UploadMidExamQuestions
                : TeacherPermissionTypes.UploadFinalExamQuestions);

    private Task<string> PaperStatusAsync(CloAttainmentService.OfferedCourseScope scope, string examType) =>
        _submissions.GetExamReviewStatusAsync(scope.ProgramCourseId, scope.SessionId,
            examType == "Mid" ? ContentSubmissionTypeCodes.MidExam : ContentSubmissionTypeCodes.FinalExam);

    /// <summary>After the paper is sent to the HOD (or approved) nothing may change.</summary>
    private async Task EnsurePaperOpenAsync(CloAttainmentService.OfferedCourseScope scope, string examType)
    {
        var status = await PaperStatusAsync(scope, examType);
        if (status is ContentStatuses.PendingReview or ContentStatuses.Approved)
            throw new InvalidOperationException($"The {examType} paper is already with the HOD or approved.");
    }

    private static string CheckExamType(string? examType) =>
        examType is "Mid" or "Final"
            ? examType
            : throw new InvalidOperationException("Exam type must be Mid or Final.");

    /// <summary>Approved CLOs that the CLO-Task mapping allows in this exam.</summary>
    private async Task<List<CloOption>> GetAllowedClosAsync(
        CloAttainmentService.OfferedCourseScope scope, string examType) =>
        await (
            from m in _context.CourseAssessmentTypeClomappings.AsNoTracking()
            join c in _context.Clos on m.Cloid equals c.Cloid
            join t in _context.AssessmentTypes on m.AssessmentTypeId equals t.AssessmentTypeId
            where m.ProgramCourseId == scope.ProgramCourseId
                  && m.SessionId == scope.SessionId
                  && t.AssessmentTypeName == examType
                  && m.ContentStatus == ContentStatuses.Approved
                  && c.ContentStatus == ContentStatuses.Approved
                  && m.Percentage > 0
            orderby c.Clocode
            select new CloOption(c.Cloid, c.Clocode)).ToListAsync();

    /// <summary>Everything the screen needs: my role, CLO list, open papers and questions.</summary>
    public async Task<object> GetAsync(int offeredCourseId, string? examType, int me)
    {
        examType = CheckExamType(examType);
        var scope = await GetMyCourseAsync(offeredCourseId, me);
        var isSetter = await IsPaperSetterAsync(me, offeredCourseId, examType);

        // Exam secrecy: a normal teacher sees only their own suggestions, the paper setter sees all.
        var questions = await (
            from p in _context.ExamQuestionProposals.AsNoTracking()
            join u in _context.Users on p.ProposedByUserId equals u.UserId
            join c in _context.Clos on p.CloId equals c.Cloid
            where p.ProgramCourseId == scope.ProgramCourseId
                  && p.SessionId == scope.SessionId
                  && p.ExamType == examType
                  && (isSetter || p.ProposedByUserId == me)
            orderby p.CreatedAt
            select new
            {
                p.ProposalId, p.QuestionText, p.Marks, p.Status, p.RejectReason,
                CloCode = c.Clocode, ProposedBy = u.FullName
            }).ToListAsync();

        // Only the setter gets the list of papers a question can be added to.
        var papers = await _context.Assessments.AsNoTracking()
            .Where(a => isSetter
                        && a.OfferedCourseId == offeredCourseId
                        && a.AssessmentType.AssessmentTypeName == examType
                        && !a.IsSetupComplete)
            .Select(a => new { a.AssessmentId, a.Title, a.TotalMarks })
            .ToListAsync();

        return new
        {
            examType,
            isPaperSetter = isSetter,
            paperStatus = await PaperStatusAsync(scope, examType),
            clos = await GetAllowedClosAsync(scope, examType),
            papers,
            questions
        };
    }

    /// <summary>Any teacher of the course suggests a question.</summary>
    public async Task ProposeAsync(int offeredCourseId, ProposeQuestionDto dto, int me)
    {
        var examType = CheckExamType(dto.ExamType);
        var scope = await GetMyCourseAsync(offeredCourseId, me);
        await EnsurePaperOpenAsync(scope, examType);

        if (string.IsNullOrWhiteSpace(dto.QuestionText))
            throw new InvalidOperationException("Write the question first.");
        if (dto.Marks <= 0)
            throw new InvalidOperationException("Marks must be more than 0.");
        if (!(await GetAllowedClosAsync(scope, examType)).Any(c => c.CloId == dto.CloId))
            throw new InvalidOperationException($"This CLO is not approved for the {examType} exam.");

        _context.ExamQuestionProposals.Add(new ExamQuestionProposal
        {
            ProgramCourseId = scope.ProgramCourseId, // the same for all sections of this course
            SessionId = scope.SessionId,
            ExamType = examType,
            CloId = dto.CloId,
            QuestionText = dto.QuestionText.Trim(),
            Marks = dto.Marks,
            ProposedByUserId = me,
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
    }

    /// <summary>Loads a waiting question and checks that the caller is the paper setter.</summary>
    private async Task<(ExamQuestionProposal Proposal, CloAttainmentService.OfferedCourseScope Scope)>
        LoadForSetterAsync(int offeredCourseId, int proposalId, int me)
    {
        var scope = await GetMyCourseAsync(offeredCourseId, me);
        var proposal = await _context.ExamQuestionProposals.FirstOrDefaultAsync(p =>
                p.ProposalId == proposalId
                && p.ProgramCourseId == scope.ProgramCourseId
                && p.SessionId == scope.SessionId)
            ?? throw new InvalidOperationException("Question not found.");

        if (!await IsPaperSetterAsync(me, offeredCourseId, proposal.ExamType))
            throw new InvalidOperationException("Only the allocated paper setter can do this.");
        if (proposal.Status != "Proposed")
            throw new InvalidOperationException("This question was already decided.");

        await EnsurePaperOpenAsync(scope, proposal.ExamType);
        return (proposal, scope);
    }

    /// <summary>The paper setter puts the question on the paper.</summary>
    public async Task AcceptAsync(int offeredCourseId, int proposalId, AcceptQuestionDto dto, int me)
    {
        var (proposal, scope) = await LoadForSetterAsync(offeredCourseId, proposalId, me);

        var paper = await _context.Assessments
            .Include(a => a.AssessmentType)
            .Include(a => a.AssessmentQuestions)
            .FirstOrDefaultAsync(a => a.AssessmentId == dto.AssessmentId && a.OfferedCourseId == offeredCourseId);
        if (paper == null || paper.AssessmentType.AssessmentTypeName != proposal.ExamType)
            throw new InvalidOperationException($"Choose a {proposal.ExamType} paper of this course.");
        if (paper.IsSetupComplete)
            throw new InvalidOperationException("This paper's setup is complete. Reopen it first.");
        if (paper.TotalMarks is null or <= 0)
            throw new InvalidOperationException("Set the total marks of the paper first.");

        // Rule 1: marks must fit in the paper. Only main questions are added up (parts are inside them).
        var used = paper.AssessmentQuestions.Where(q => q.ParentQuestionId == null).Sum(q => q.Marks ?? 0);
        if (used + proposal.Marks > paper.TotalMarks)
            throw new InvalidOperationException($"Only {paper.TotalMarks - used:0.##} marks are left on this paper.");

        // Rule 2: one CLO can be covered at most 100% in one exam type.
        if (dto.CoveragePercent is <= 0 or > 100)
            throw new InvalidOperationException("Coverage must be between 1 and 100.");
        var covered = await _context.AssessmentQuestionClomappings
            .Where(m => m.Cloid == proposal.CloId
                        && m.Question.Assessment.OfferedCourseId == offeredCourseId
                        && m.Question.Assessment.AssessmentTypeId == paper.AssessmentTypeId)
            .SumAsync(m => m.Percentage ?? 0);
        if (covered + dto.CoveragePercent > 100)
            throw new InvalidOperationException($"Only {100 - covered:0.##}% of this CLO is left to cover.");

        // First free number: Q1, Q2 ...
        var number = 1;
        while (paper.AssessmentQuestions.Any(q => q.QuestionNo.Equals($"Q{number}", StringComparison.OrdinalIgnoreCase)))
            number++;

        var question = new AssessmentQuestion
        {
            AssessmentId = paper.AssessmentId,
            QuestionNo = $"Q{number}",
            QuestionText = proposal.QuestionText,
            Marks = proposal.Marks,
            DisplayOrder = (paper.AssessmentQuestions.Max(q => q.DisplayOrder) ?? 0) + 1
        };
        question.AssessmentQuestionClomappings.Add(new AssessmentQuestionClomapping
        {
            Cloid = proposal.CloId,
            Percentage = dto.CoveragePercent
        });
        _context.AssessmentQuestions.Add(question);
        proposal.Status = "Accepted";
        await _context.SaveChangesAsync(); // one save: both changes happen, or none

        await _notifications.CreateAsync(proposal.ProposedByUserId, "Question accepted",
            $"Your {proposal.ExamType} question for {scope.CourseTitle} was added to the paper.",
            "QuestionPool", proposal.ProposalId);
    }

    /// <summary>The paper setter refuses the question and gives a reason.</summary>
    public async Task RejectAsync(int offeredCourseId, int proposalId, string? reason, int me)
    {
        var (proposal, scope) = await LoadForSetterAsync(offeredCourseId, proposalId, me);
        if (string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException("Give a reason.");

        proposal.Status = "Rejected";
        proposal.RejectReason = reason.Trim();
        await _context.SaveChangesAsync();

        await _notifications.CreateAsync(proposal.ProposedByUserId, "Question not used",
            $"Your {proposal.ExamType} question for {scope.CourseTitle} was not used. Reason: {proposal.RejectReason}",
            "QuestionPool", proposal.ProposalId);
    }
}

//*/
