namespace Sds.Application.Common;

internal static class StringUzantilari
{
    public static string Kisalt(this string value, int enFazla) => value.Length <= enFazla ? value : value[..enFazla];
}
