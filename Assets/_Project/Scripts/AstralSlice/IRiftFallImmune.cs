/// <summary>
/// Paket 5: bu arayuzu tasiyan dusman (ya da bilesen) yariga dusmez. Sinif kuralinin (boss, mini boss, elit) disinda
/// tek tek muafiyet icin; tip adina bakilmaz.
/// </summary>
public interface IRiftFallImmune
{
    bool RiftFallImmune { get; }
}
