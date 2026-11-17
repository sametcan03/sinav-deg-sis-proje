using Sds.Application.Bologna;
using Sds.Application.Organization;
using Sds.Application.Terms;

namespace Sds.Web.Models;

public record BolognaFormViewModel(List<DepartmentDto> Departments, List<AcademicTermDto> OpenTerms);

/// <param name="Data">Onayda aynı dosyanın yeniden gönderilmesi için Base64 içerik.</param>
public record BolognaPreviewViewModel(BolognaPreviewDto Preview, string FileName, string Data);
