// Data shapes for student enrollment in offered courses.
namespace FolderManagementSystemAPI.DTOs;

/// <summary>One course a student is enrolled in.</summary>
public class StudentEnrollmentLinkDto
{
    public int StudentOfferedCourseId { get; set; }
    public int OfferedCourseId { get; set; }
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseTitle { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
}

/// <summary>A student with section and all enrollments.</summary>
public class StudentEnrollmentRowDto
{
    public int StudentId { get; set; }
    public int SectionId { get; set; }
    public string SectionName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string AridNo { get; set; } = string.Empty;
    public string? Email { get; set; }
    public List<StudentEnrollmentLinkDto> Enrollments { get; set; } = new();
}

/// <summary>Input: add one student to a section and enroll in a course.</summary>
public class EnrollSingleStudentDto
{
    public int SectionId { get; set; }
    public int OfferedCourseId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string AridNo { get; set; } = string.Empty;
    public string? Email { get; set; }
}

/// <summary>Input: enroll an existing student in another offered course.</summary>
public class AddStudentEnrollmentDto
{
    public int OfferedCourseId { get; set; }
}

/// <summary>Input: reopen an assessment's setup so the paper can be edited again.</summary>
public class ReopenAssessmentSetupDto
{
    public int TeacherUserId { get; set; }
}
