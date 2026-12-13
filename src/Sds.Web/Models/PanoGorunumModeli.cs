using Sds.Application.Courses;
using Sds.Application.Exams;

namespace Sds.Web.Models;

public record PanoGorunumModeli(List<DersDto> Dersler, List<SinavDto> Sinavlar);
