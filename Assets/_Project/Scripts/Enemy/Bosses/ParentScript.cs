using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kahramanin adi (Ebe'nin gorevi, 3C). 3C adi verince Provider'i baglar; bos donerse saniye anindaki cumle adsiz kalir
/// (SecondMomentRules.Compose). Hat 3F adi uretmez.
/// </summary>
public static class BossHeroName
{
    public static Func<string> Provider;
    public static string Current => Provider != null ? Provider() : null;
}

/// <summary>
/// Hat 3F: iki ebeveynin ortak iskeleti (yazi-masasi-2.md 4.4). Faz 1 kendi salonu; faz 2 "o gece" (arena degisir, kendi
/// kurali); faz 3 girisinde saniye ani (zaman durur, tek cumle + ad); faz 3 zinciri (can kilitli) ve Pencere (3,5 sn, yalniz
/// agir darbe). Aciklikta olum: Taken (cumle kesilir, esya "alinan", ilk ebeveynde dal menusuz "oldur"); aciklik gecerse:
/// Given (cumle tamamlanir, esya "verilen", boss cekilir; mevcut birak/oldur secimi gelir). Obur ebeveyn (oldur dali) faz 1'i
/// atlar ve ilk cumlesi onceki Pencere'yi bilir.
/// </summary>
public abstract class ParentScript : BossScript
{
    public readonly ParentWindowState Window = new ParentWindowState();
    public bool FirstParent { get; private set; } = true;
    public bool ChainRunning { get; protected set; }
    public bool ChainDone { get; protected set; }
    public int MomentsPlayed { get; private set; }
    public string LastMomentLine { get; private set; }
    public string OpeningLine { get; private set; }
    public string LastWeaponGranted { get; private set; }
    public float WindowOpenedAt { get; private set; } = -1f;
    public float ChainStartedAt { get; private set; } = -1f;
    /// <summary>Test icin: zincir basladiginda, Pencere acildiginda ve kapandiginda.</summary>
    public Action<ParentScript> OnChainStarted, OnWindowOpened, OnWindowClosed;

    /// <summary>Entegrasyon (3C hikaye olaylari): faz 3 basladi / Pencere sonucu yazildi. Her ebeveyn icin; dinleyen kopru.</summary>
    public static event Action<ParentScript> Phase3Began;
    public static event Action<ParentScript, ParentWindowOutcome> WindowRecorded;
    /// <summary>Saniye aninda kahramanin adi ilk kez soylendi (Ebe'nin gorevi; arg = ad).</summary>
    public static event Action<ParentScript, string> HeroNameSpoken;

    protected readonly List<GameObject> setPieces = new List<GameObject>();
    private Transform setRoot;

    // ── alt siniflarin doldurdugu yer ──
    /// <summary>Saniye Ani ve Pencere'nin cizecegi ebeveyn.</summary>
    public abstract HikayeKisi Kisi { get; }
    public string SpeakerName => Boss != null && Boss.Profile != null ? Boss.Profile.displayName : "";
    protected abstract string WeaponId { get; }
    protected abstract string MomentLine();
    protected abstract string OtherParentOpening(ParentWindowOutcome firstOutcome);
    protected abstract string WindowLine { get; }
    protected abstract string WindowLineGiven { get; }
    protected abstract string WindowLineCut { get; }
    /// <summary>Faz 2 kurulumu (arena degistikten sonra) ve sokumu.</summary>
    protected virtual void BuildPhase2() { }
    protected virtual void ClearPhase2() { }
    /// <summary>Faz 3 sahnesi (saniye anindan once kurulur, zaman durunca gorunur).</summary>
    protected virtual void BuildPhase3() { }
    /// <summary>Faz 1-2 beyin karesi (faz 2 kurallari). true: olagan karar calismaz.</summary>
    protected virtual bool TickEarly(float now) => false;
    /// <summary>Faz 3 zinciri basladi (saniye ani bitti).</summary>
    protected abstract void StartChain();
    /// <summary>Zincir karesi. true: olagan karar calismaz.</summary>
    protected abstract bool TickChain(float now);
    protected abstract string ChainMove(float now, out float windup);
    /// <summary>Aciklikta olduruldu (DK: yariga duser). Olum yolu zaten basladi.</summary>
    protected virtual void OnTakenDeath() { }
    /// <summary>Faz 2'de agir/hafif vurus kurali (Heroine: bohca). Donus: uygulanacak can hasari.</summary>
    protected virtual float GatePhase2(float damage, EnemyDamageResult result) => damage;

    public override bool TargetsCompanions => Boss == null || Boss.PhaseIndex == 0;

    public override void OnBossStarted()
    {
        RoomManager rooms = RoomManager.Instance;
        FirstParent = !RouteFlow.IsOtherParentFight(rooms != null ? rooms.currentRoomData : null);
        if (!FirstParent) StartCoroutine(OtherParentStart());
    }

    private IEnumerator OtherParentStart()
    {
        yield return null;
        if (Boss == null || Boss.IsDead) yield break;
        Boss.SkipToPhase(1);
        ShiftFor(1);
        BuildPhase2();
        RunManager run = RunManager.Instance;
        OpeningLine = OtherParentOpening(run != null ? run.parentRecord.firstParent : ParentWindowOutcome.None);
        Boss.SayLine(OpeningLine);
        Boss.HoldScripted(1.4f);
    }

    public override float OnPhaseEntered(int phaseIndex)
    {
        if (phaseIndex == 1)
        {
            bool shifted = ShiftFor(1);
            BuildPhase2();
            SecondMoment.Warm();
            return shifted ? ArenaShiftRules.ShiftExtraSeconds : 0f;
        }
        if (phaseIndex == 2)
        {
            ClearPhase2();
            Window.BeginChain();
            bool shifted = ShiftFor(2);
            BuildPhase3();
            Phase3Began?.Invoke(this);
            StartCoroutine(MomentThenChain());
            return 0.6f + (shifted ? ArenaShiftRules.ShiftExtraSeconds : 0f);
        }
        return 0f;
    }

    public override bool ShowsPhaseLine(int phaseIndex) => phaseIndex == 1;

    private bool ShiftFor(int phase)
    {
        BossProfileSO p = Boss.Profile;
        string arena = p != null && p.HasV3Phases && phase < p.v3Phases.Count && p.v3Phases[phase] != null ? p.v3Phases[phase].arena : null;
        if (!ArenaShiftRules.Wants(BossArena.CurrentScene, arena) || !BossArena.Exists(arena)) return false;
        return BossArena.Shift(arena, transform, Boss.Player);
    }

    private IEnumerator MomentThenChain()
    {
        yield return null;
        RunManager run = RunManager.Instance;
        bool first = run == null || run.parentRecord.namedMoments == 0;
        string heroName = BossHeroName.Current;
        string line = SecondMomentRules.Compose(MomentLine(), heroName, first);
        if (first && !string.IsNullOrEmpty(heroName) && run != null) run.parentRecord.namedMoments++;
        if (first && !string.IsNullOrEmpty(heroName)) HeroNameSpoken?.Invoke(this, heroName);
        LastMomentLine = line;
        MomentsPlayed++;
        bool done = false;
        SecondMoment.Play(line, SecondMomentRules.ParentHoldSeconds, SecondMoment.Mode.StopTime, () => done = true, Kisi, SpeakerName);
        while (!done) yield return null;
        // Gecis arasi (scriptedUntil) bitsin: zincir temiz baslar.
        yield return new WaitForSeconds(0.4f);
        if (Boss == null || Boss.IsDead) yield break;
        Boss.ReleaseScripted();
        ChainRunning = true;
        ChainStartedAt = Time.time;
        StartChain();
        OnChainStarted?.Invoke(this);
    }

    /// <summary>Zincir bitti: aciklik acilir (alt sinif cagirir).</summary>
    protected void OpenWindow()
    {
        if (Window.Phase != ParentWindowPhase.Chain) return;
        ChainRunning = false;
        ChainDone = true;
        Boss.CutMove();
        Window.OpenWindow(Time.time, Boss.BossHealth);
        WindowOpenedAt = Time.time;
        Speak(WindowLine);
        Rigidbody2D body = Boss.Body;
        if (body != null) body.linearVelocity = Vector2.zero;
        OnWindowOpened?.Invoke(this);
    }

    /// <summary>Pencere cumlesi: altyazi ve canli isaret katmani (UI-05 R21); dovus ve girdi degismez.</summary>
    private void Speak(string line)
    {
        Boss.NoteLine(line);
        PencereOverlay.Say(this, line);
    }

    public override float GateHealthDamage(float damage, EnemyDamageResult result)
    {
        if (Boss.PhaseIndex < 1) return damage;
        if (Boss.PhaseIndex == 1) return GatePhase2(damage, result);
        return Window.Gate(damage, BossArena.IsHeavy(result));
    }

    public override bool TickBrain(float now)
    {
        if (Boss.PhaseIndex < 2) return TickEarly(now);
        if (Window.Open)
        {
            if (Window.Tick(now)) Given();
            Rigidbody2D body = Boss.Body;
            if (body != null) body.linearVelocity = Vector2.zero;
            return true; // diz cokmus: karar yok
        }
        if (Window.Phase == ParentWindowPhase.Closed) return true;
        return !ChainRunning || TickChain(now);
    }

    public override string ForcedMoveId(float now, out float windup)
    {
        windup = 0f;
        if (Boss.PhaseIndex < 2 || !ChainRunning || Window.Phase != ParentWindowPhase.Chain) return null;
        return ChainMove(now, out windup);
    }

    private void Given()
    {
        Speak(WindowLineGiven);
        Record(ParentWindowOutcome.Given);
        OnWindowClosed?.Invoke(this);
        StartCoroutine(YieldAfter(2.6f));
    }

    private IEnumerator YieldAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (Boss != null && !Boss.IsDead) Boss.KillByScript();
    }

    public override bool OnBossDying()
    {
        if (Window.Open && Window.NoteKilled())
        {
            Speak(WindowLineCut);
            Record(ParentWindowOutcome.Taken);
            OnWindowClosed?.Invoke(this);
            OnTakenDeath();
            ClearSetPieces();
            return true;
        }
        ClearSetPieces();
        return Window.Outcome == ParentWindowOutcome.Given;
    }

    private void Record(ParentWindowOutcome o)
    {
        RouteFlow.ApplyParentWindow(FirstParent, o);
        LastWeaponGranted = ParentWeapons.Grant(WeaponId, o);
        WindowRecorded?.Invoke(this, o);
    }

    // ── sahne parcalari (oda nesnesinin disinda: arena degisimi onlari silmez) ──

    protected Transform SetRoot
    {
        get
        {
            if (setRoot == null) setRoot = new GameObject("BossSetPieces_" + GetType().Name).transform;
            return setRoot;
        }
    }

    protected GameObject Piece(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(SetRoot, false);
        setPieces.Add(go);
        return go;
    }

    protected void ClearSetPieces()
    {
        foreach (GameObject g in setPieces) if (g != null) Destroy(g);
        setPieces.Clear();
        Unframe();
    }

    private bool framed;

    /// <summary>Kamera bu dikdortgeni ekrana alir (faz 3: capalar/yarik ekranda kalsin; yazi-masasi-2.md 4.4 "Kamera").</summary>
    protected void FrameArena(Rect r)
    {
        IsoStage.BossFrame = r;
        framed = true;
    }

    protected void Unframe()
    {
        if (!framed) return;
        framed = false;
        IsoStage.BossFrame = null;
    }

    private void OnDestroy()
    {
        ClearSetPieces();
        if (setRoot != null) Destroy(setRoot.gameObject);
    }

    // ── ortak yardimcilar ──

    protected static int WallLayer => Mathf.Max(0, LayerMask.NameToLayer("Environment"));

    /// <summary>Yuruyusu kesen sahne duvari (oyun duzlemi kutusu) ve gorunumu (yer seridi).</summary>
    protected GameObject Wall(string name, Rect r, Color color)
    {
        GameObject go = Piece(name);
        go.layer = WallLayer;
        go.transform.position = new Vector3(r.center.x, r.center.y, 0f);
        var box = go.AddComponent<BoxCollider2D>();
        box.size = r.size;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;
        Strip(go.transform, r, color, 0.9f);
        return go;
    }

    /// <summary>Yerde dikdortgen cerceve (dunya cizgisi; oyun duzlemi).</summary>
    protected static LineRenderer Strip(Transform parent, Rect r, Color c, float width)
    {
        var g = new GameObject("Cizgi");
        g.transform.SetParent(parent, true);
        var l = g.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        l.loop = true;
        l.positionCount = 4;
        l.SetPosition(0, new Vector3(r.xMin, r.yMin, 0f));
        l.SetPosition(1, new Vector3(r.xMax, r.yMin, 0f));
        l.SetPosition(2, new Vector3(r.xMax, r.yMax, 0f));
        l.SetPosition(3, new Vector3(r.xMin, r.yMax, 0f));
        l.startWidth = l.endWidth = width;
        l.sharedMaterial = LineMat;
        l.startColor = l.endColor = c;
        l.sortingOrder = 5;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return l;
    }

    protected static LineRenderer Ring(Transform parent, Vector2 center, float radius, Color c, float width)
    {
        var g = new GameObject("Halka");
        g.transform.SetParent(parent, true);
        var l = g.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        l.loop = true;
        l.positionCount = 32;
        for (int i = 0; i < 32; i++)
        {
            float a = i * Mathf.PI * 2f / 32f;
            l.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius, 0f));
        }
        l.startWidth = l.endWidth = width;
        l.sharedMaterial = LineMat;
        l.startColor = l.endColor = c;
        l.sortingOrder = 5;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return l;
    }

    private static Material lineMat;
    protected static Material LineMat => lineMat != null ? lineMat : (lineMat = new Material(Shader.Find("Sprites/Default")));

    protected static Color Frozen => new Color(0.62f, 0.52f, 1f, 0.85f);
    protected static Color Crimson => new Color(0.9f, 0.16f, 0.22f, 0.95f);
}

/// <summary>
/// Ebeveyn silahlari (Annenin Kilici; Demon King'in silahi): iki surum (verilen / alinan), guc ayni, gorunum ve sayfa farkli.
/// Kayit: Resources/Bosses/ParentWeapons (ParentWeaponSetSO). Verilen silah kalici olarak acilir (SaveData.unlockedWeapons).
/// </summary>
public static class ParentWeapons
{
    public const string ResourcePath = "Bosses/ParentWeapons";

    /// <summary>Surumu acar; acilan silahin kayit adini dondurur (yoksa null).</summary>
    public static string Grant(string id, ParentWindowOutcome outcome)
    {
        if (outcome == ParentWindowOutcome.None || string.IsNullOrEmpty(id)) return null;
        ParentWeaponSetSO set = Resources.Load<ParentWeaponSetSO>(ResourcePath);
        WeaponSO w = set != null ? set.Get(id, outcome) : null;
        if (w == null) return null;
        SaveManager save = SaveManager.Instance;
        if (save != null && save.data != null)
        {
            string key = WeaponKeyResolver.KeyOf(w); // K22: sahiplik kimlikle (Alinan/Verilen ayri kimlik)
            if (!save.data.OwnsWeapon(key))
            {
                save.data.unlockedWeapons.Add(key);
                save.data.pendingNotices.Add(w.DisplayName + " artık senin.");
                save.Save();
            }
        }
        return w.weaponName;
    }
}
