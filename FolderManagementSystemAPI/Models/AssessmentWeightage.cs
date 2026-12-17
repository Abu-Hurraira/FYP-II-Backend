using System;
using System.Collections.Generic;

namespace WebApplication1.Models.TeacherScaffold;

/// <summary>
/// Database table AssessmentWeightages: weight (%) of an assessment type in one offered course's result.
/// </summary>
public partial class AssessmentWeightage
{
    public int WeightageId { get; set; }

    public int OfferedCourseId { get; set; }

    public int AssessmentTypeId { get; set; }

    public decimal WeightagePercentage { get; set; }

    public virtual AssessmentType AssessmentType { get; set; } = null!;
}
