using System.Collections.Generic;

/// <summary>
/// S10 plan taslagi geri alma gecmisi (saf C#). Her degisiklikten ONCE agacin plan kumesinin kopyasi kaydedilir;
/// Undo son kopyayi geri verir. Plan yalniz izleyiciye ozeldir (PlayerPrefs); puan ve kayit etkilenmez.
/// </summary>
public sealed class SkillPlanDraft
{
    public const int MaxSteps = 64;

    private readonly List<(string tree, string[] before)> steps = new List<(string, string[])>();

    public int Count => steps.Count;

    public void Record(string tree, IEnumerable<string> before)
    {
        steps.Add((tree, new List<string>(before).ToArray()));
        if (steps.Count > MaxSteps) steps.RemoveAt(0);
    }

    public bool TryUndo(out string tree, out string[] plan)
    {
        tree = null;
        plan = null;
        if (steps.Count == 0) return false;
        var last = steps[steps.Count - 1];
        steps.RemoveAt(steps.Count - 1);
        tree = last.tree;
        plan = last.before;
        return true;
    }

    public void Clear() => steps.Clear();
}
