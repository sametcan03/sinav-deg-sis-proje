namespace Sds.Core.Common;

public interface IYumusakSilinebilir
{
    bool SilindiMi { get; set; }
    DateTime? SilinmeZamani { get; set; }
    Guid? SilenKullaniciId { get; set; }
}
