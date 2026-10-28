namespace Sds.Web.Models;

public record PageHeader(string Title, string? Subtitle = null)
{
    public List<(string Text, string Url)> Breadcrumbs { get; init; } = [];
}
