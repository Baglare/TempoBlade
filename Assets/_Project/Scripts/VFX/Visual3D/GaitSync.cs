using System;

/// <summary>
/// Yurume, kosu ve sprint dongulerini ayak temaslarina gore eslestirir (saf hesap, Unity turu yok; yalniz AstralSlice
/// durus katmani kullanir). Klipler tek dogrusal evreyle karisirsa basma paylari farkli oldugu icin (yurume %50, kosu %24,
/// hizli sprint %14) pencere uclarinda ayak kayar. Burada dort olay (sol basar, sol kalkar, sag basar, sag kalkar) butun
/// kliplerde ayni ana getirilir. Basma bolumunun suresi, basan ayagin zeminle esit hizda kalacagi sekilde hizdan bulunur.
/// </summary>
public sealed class GaitSync
{
    public const int Max = 5;
    /// <summary>En yavas adim bu oynatma hizina kadar yavaslar; altinda adim beklemeyle karisarak kuculur (ayak biraz surter).</summary>
    public const float MinRateGrounded = 0.3f;
    /// <summary>En yavas adim havada fazliysa (kosu) alt sinir: daha yavasta govde havada asili gorunur.</summary>
    public const float MinRateFlight = 0.55f;
    public const float MaxRate = 1.25f;
    /// <summary>Iki adim, hizlarinin geometrik ortasinda degisir; bu pay gidip gelmeyi onler.</summary>
    public const float Hysteresis = 0.04f;
    public const float SwitchSeconds = 0.35f;
    /// <summary>Beklemeyle karisan adimin en kucuk agirligi; daha yavasta adim kuculmez, dongu yavaslar.</summary>
    public const float MinLoco = 0.45f;
    public const float StopSpeed = 0.10f, StartSpeed = 0.25f;

    /// <summary>Bir dongu: sure (sn), normal hizdaki zemin hizi (m/sn) ve normal zamandaki temas pencereleri.</summary>
    public struct Gait
    {
        public float length, stride;
        public float leftOn, leftOff, rightOn, rightOff;
    }

    private readonly Gait[] gaits = new Gait[Max];
    private readonly float[,] edges = new float[Max, 5];
    private readonly float[] origin = new float[Max];
    private int count;
    private bool synced;
    private float position;     // sirali adimlar arasindaki konum (0 = en yavas); yalniz gecis sirasinda kesirli
    private int wantedGait;
    private int segment;
    private float fraction;

    private readonly float[] before = new float[Max];

    public readonly float[] Weights = new float[Max];
    /// <summary>Kliplerin 0-1 zamani.</summary>
    public readonly float[] Times = new float[Max];
    /// <summary>Beklemeye karsi adim agirligi.</summary>
    public float Loco { get; private set; }
    /// <summary>Saniyedeki dongu (son adim; yalniz olcum).</summary>
    public float PhaseRate { get; private set; }
    /// <summary>Butun kliplerin temas penceresi var mi. Yoksa tek dogrusal evre kullanilir (pencere uclarinda ayak kayar).</summary>
    public bool Synced => synced;
    public int Count => count;

    /// <summary>Adimlari yavastan hizliya verir. Evre korunur.</summary>
    public void Set(Gait[] ordered, int n)
    {
        n = Math.Min(Max, n);
        bool keep = count > 0;
        float cycle = keep ? Times[Dominant()] - origin[Dominant()] : 0f;
        count = n;
        synced = n > 0;
        for (int i = 0; i < n; i++)
        {
            gaits[i] = ordered[i];
            synced &= Edges(i);
        }
        if (!synced)
        {
            // Pencere eksik: tek bolum, dogrusal evre.
            for (int i = 0; i < n; i++)
            {
                origin[i] = 0f;
                edges[i, 0] = 0f;
                for (int k = 1; k < 5; k++) edges[i, k] = 1f;
            }
        }
        position = Clamp(position, 0f, Math.Max(0, n - 1));
        wantedGait = Math.Min(wantedGait, Math.Max(0, n - 1));
        segment = 0;
        fraction = 0f;
        if (n == 0) return;
        if (keep) Seek((int)Math.Round(position), Frac(cycle));
        WriteTimes();
    }

    private bool Edges(int i)
    {
        Gait g = gaits[i];
        if (g.leftOn == g.leftOff || g.rightOn == g.rightOff) return false;
        float a = Frac(g.leftOff - g.leftOn), b = Frac(g.rightOn - g.leftOn), c = Frac(g.rightOff - g.leftOn);
        if (c < b - 1e-4f || c < 1e-4f) c += 1f;
        // Iki ayagin birlikte bastigi (basma payi %50'den buyuk) yuruyus bu siraya uymaz.
        if (a <= 0f || a > b + 1e-3f || c > 1f + 1e-3f) return false;
        origin[i] = g.leftOn;
        edges[i, 0] = 0f;
        edges[i, 1] = Math.Min(a, b);
        edges[i, 2] = b;
        edges[i, 3] = Math.Min(c, 1f);
        edges[i, 4] = 1f;
        return true;
    }

    private int Dominant()
    {
        int best = 0;
        for (int i = 1; i < count; i++) if (Weights[i] > Weights[best]) best = i;
        return best;
    }

    private void Seek(int gait, float cycle)
    {
        for (int k = 0; k < 4; k++)
        {
            float len = edges[gait, k + 1] - edges[gait, k];
            if (cycle > edges[gait, k + 1] || len <= 1e-5f) continue;
            segment = k;
            fraction = Clamp((cycle - edges[gait, k]) / len, 0f, 0.9999f);
            return;
        }
    }

    /// <summary>Hizi (3B zemin, m/sn) verilen sure kadar ilerletir.</summary>
    public void Step(float speed, float dt)
    {
        if (count == 0) return;
        // Eklem karisimi dogrusal degildir: iki adim arasinda duran bir karisimda ayak kayar. Her hizda tek adim oynar,
        // hiz farkini oynatma hizi karsilar; karisim yalniz kisa geciste olur (temaslar yine eslidir).
        while (wantedGait + 1 < count && speed > Middle(wantedGait) * (1f + Hysteresis)) wantedGait++;
        while (wantedGait > 0 && speed < Middle(wantedGait - 1) * (1f - Hysteresis)) wantedGait--;
        position = Toward(position, wantedGait, dt / SwitchSeconds);
        float low = (synced && edges[0, 1] > 0.45f ? MinRateGrounded : MinRateFlight) * gaits[0].stride;
        float wanted = Math.Max(MinLoco, Math.Min(1f, speed / low)) * Clamp((speed - StopSpeed) / (StartSpeed - StopSpeed), 0f, 1f);
        Loco = Toward(Loco, wanted, dt / 0.12f);
        // Adim beklemeyle karisinca kuculur; basan ayak zeminle esit hizda kalsin diye dongu o kadar hizlanir.
        Advance(speed / Math.Max(Loco, 0.05f), dt);
    }

    private float Middle(int i) => (float)Math.Sqrt(gaits[i].stride * gaits[i + 1].stride);

    /// <summary>Karisim konumunu ve adim agirligini dogrudan kurar (olcum icin).</summary>
    public void Force(float gaitPosition, float loco, float speed, float dt)
    {
        position = Clamp(gaitPosition, 0f, count - 1);
        Loco = loco;
        Advance(speed / Math.Max(loco, 0.05f), dt);
    }

    private void Advance(float speed, float dt)
    {
        for (int i = 0; i < Max; i++)
        {
            before[i] = Weights[i];
            Weights[i] = 0f;
        }
        int a = Math.Min((int)position, count - 1), b = Math.Min(a + 1, count - 1);
        float t = position - a;
        Weights[a] += 1f - t;
        Weights[b] += t;
        float natural = Weights[a] * gaits[a].stride + (b != a ? Weights[b] * gaits[b].stride : 0f);
        speed = Clamp(speed, 0f, natural * 1.6f);
        speed = Math.Min(speed, gaits[count - 1].stride * MaxRate);
        float cycle = 0f;
        for (int k = 0; k < 4; k++) cycle += Duration(k, speed, natural);
        PhaseRate = cycle > 1e-5f && speed > 1e-3f ? 1f / cycle : 0f;
        if (speed > 1e-3f)
        {
            float left = dt;
            // Adim degisirken basan ayak iki klipte farkli yerdedir (adim boylari farkli): agirliktan gelen bu hiz,
            // evre hizindan dusulur. Basma merkezleri uretimde hizalidir, bu yuzden yalniz adim boyu yeter.
            float contact = speed;
            if (synced && segment % 2 == 0 && dt > 1e-5f)
            {
                for (int i = 0; i < count; i++)
                    contact += (Weights[i] - before[i]) / dt * gaits[i].stride * gaits[i].length
                        * (edges[i, segment + 1] - edges[i, segment]) * (0.5f - fraction);
                contact = Clamp(contact, speed * 0.3f, speed * 2f);
            }
            for (int guard = 0; guard < 32 && left > 0f; guard++)
            {
                float d = Duration(segment, guard == 0 ? contact : speed, natural);
                float rest = d * (1f - fraction);
                if (d > 1e-6f && left < rest)
                {
                    fraction += left / d;
                    break;
                }
                left -= rest;
                segment = (segment + 1) % 4;
                fraction = 0f;
            }
        }
        WriteTimes();
    }

    // Bolumun suresi (sn). Cift bolum: havada (sure hizla olceklenir); tek bolum: basma (yol / hiz).
    private float Duration(int k, float speed, float natural)
    {
        if (speed < 1e-4f) return 0f;
        float travel = 0f, time = 0f;
        for (int i = 0; i < count; i++)
        {
            float part = Weights[i] * gaits[i].length * (edges[i, k + 1] - edges[i, k]);
            time += part;
            travel += part * gaits[i].stride;
        }
        return k % 2 == 0 ? travel / speed : time * natural / speed;
    }

    private void WriteTimes()
    {
        for (int i = 0; i < count; i++)
            Times[i] = Frac(origin[i] + edges[i, segment] + (edges[i, segment + 1] - edges[i, segment]) * fraction);
    }

    private static float Frac(float v) => v - (float)Math.Floor(v);
    private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    private static float Toward(float v, float target, float step) => Math.Abs(target - v) <= step ? target : v + Math.Sign(target - v) * step;
}
