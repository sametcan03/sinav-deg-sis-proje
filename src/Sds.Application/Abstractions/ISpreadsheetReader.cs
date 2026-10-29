namespace Sds.Application.Abstractions;

/// <summary>Excel (.xlsx) ya da CSV dosyasının ilk sayfasını hücre metinleri olarak okur.</summary>
public interface ISpreadsheetReader
{
    /// <exception cref="InvalidDataException">Dosya okunamıyorsa.</exception>
    IReadOnlyList<IReadOnlyList<string>> ReadRows(string fileName, byte[] data);
}
