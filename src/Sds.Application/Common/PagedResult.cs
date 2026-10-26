namespace Sds.Application.Common;

public record PagedResult<T>(List<T> Items, int Page, int PageSize, long TotalCount);
