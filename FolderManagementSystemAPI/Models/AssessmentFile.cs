using System;
using System.Collections.Generic;

namespace WebApplication1.Models.TeacherScaffold;

/// <summary>
/// Database table AssessmentFiles: links an uploaded folder file to an assessment and says what it is
/// (question paper, solution, best/average/worst sample).
/// </summary>
public partial class AssessmentFile
{
    public int AssessmentFileId { get; set; }

    public int AssessmentId { get; set; }

    public int FileId { get; set; }

    public string FilePurpose { get; set; } = null!;

    public virtual Assessment Assessment { get; set; } = null!;

    public virtual CourseFolderFile File { get; set; } = null!;
}
