using System;

/// <summary>
/// Zemin hizini FIZIK ADIMI saatiyle hesaplar (saf hesap, Unity turu yok; yalniz AstralSlice durus katmani kullanir).
/// Goruntu karesinde (konum farki / deltaTime) hesaplamak yanlistir: govde 50 Hz'de adim adim ilerler, 60 fps'te alti
/// karenin birinde durur; vurus duraklamasinda tek fizik adimi cok kucuk bir deltaTime'a bolunur.
/// Her FixedUpdate'te bir kez cagrilir: karede sifir, bir ya da cok adim olmasi ve zaman olcegi sonucu degistirmez
/// (oyun zamani durunca adim gelmez, son deger korunur).
/// </summary>
public sealed class GroundSpeedEstimator
{
    /// <summary>
    /// Dusmanin ust siniri belli en hizli gercek hareketi (oyun duzlemi, m/sn): Iblis formunda ezici Clash itmesi,
    /// 0,9 m x 1,8 x 1,24 / 0,16 sn x 3 (kubik yavaslamanin ilk ani) = 37,7. Atilmalar en cok 20,8; elit Warden hucumu ~22.
    /// Bunlar degisirse burasi da degismelidir.
    /// </summary>
    public const float MaxRealSpeed = 38f;
    /// <summary>Itme ve bazi atilmalar konumu goruntu karesinde yazar: bir karelik yol tek fizik adimina duser.</summary>
    public const float MaxFrameSeconds = 0.05f;
    /// <summary>Eski yumusatmayla ayni hiz (1/sn), fizik suresiyle uygulanir.</summary>
    public const float Smoothing = 12f;
    /// <summary>Art arda kesintide son deger en cok bu kadar korunur; sonra hiz sifira iner.</summary>
    public const float HoldSeconds = 0.1f;

    private float lastX, lastY, held;
    private bool primed;

    /// <summary>Yumusatilmis zemin hizi (m/sn, y ekseni yerde uzamis haliyle).</summary>
    public float Value { get; private set; }
    /// <summary>Son adimin ham zemin hizi; kesintide son gecerli deger (yalniz olcum).</summary>
    public float Raw { get; private set; }
    /// <summary>Sifirlamadan beri kesinti (isinlanma) sayilan adimlar (yalniz olcum).</summary>
    public int Jumps { get; private set; }

    /// <summary>Dogus, bilesenin ya da kapinin kapanip acilmasi: bir sonraki adim yalniz konumu kaydeder.</summary>
    public void Reset()
    {
        primed = false;
        Value = Raw = held = 0f;
        Jumps = 0;
    }

    /// <param name="x">Oyun duzlemindeki konum.</param>
    /// <param name="y">Oyun duzlemindeki konum.</param>
    /// <param name="fixedSeconds">Fizik adiminin suresi (oyun zamani).</param>
    /// <param name="frameSeconds">Konumu yazabilmis son goruntu karesinin gercek suresi.</param>
    /// <param name="groundPerY">Oyun y'sinin zemindeki uzunlugu (1 / sin kamera yukselisi).</param>
    public void Step(float x, float y, float fixedSeconds, float frameSeconds, float groundPerY)
    {
        if (fixedSeconds <= 0f) return;
        float dx = x - lastX, dy = y - lastY;
        lastX = x;
        lastY = y;
        if (!primed)
        {
            primed = true;
            return;
        }
        float window = Math.Max(fixedSeconds, Math.Min(frameSeconds, MaxFrameSeconds));
        float limit = MaxRealSpeed * window;
        if (dx * dx + dy * dy > limit * limit)
        {
            // Kesinti hareket degildir: hiz sifirlanmaz, son deger kisa sure korunur.
            Jumps++;
            held += fixedSeconds;
            if (held <= HoldSeconds + 1e-5f) return;
            Raw = 0f;
        }
        else
        {
            held = 0f;
            dy *= groundPerY;
            Raw = (float)Math.Sqrt(dx * dx + dy * dy) / fixedSeconds;
        }
        Value += (Raw - Value) * (1f - (float)Math.Exp(-Smoothing * fixedSeconds));
    }
}
