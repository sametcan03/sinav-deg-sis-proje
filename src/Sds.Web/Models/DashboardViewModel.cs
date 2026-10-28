using Sds.Application.Courses;
using Sds.Application.Exams;

namespace Sds.Web.Models;

public record DashboardViewModel(List<CourseDto> Courses, List<ExamDto> Exams);
