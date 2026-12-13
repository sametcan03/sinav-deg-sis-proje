namespace Sds.Core.Common;

public abstract class TemelVarlik
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime OlusturmaZamani { get; set; } = DateTime.UtcNow;
    public DateTime? GuncellemeZamani { get; set; }
}
