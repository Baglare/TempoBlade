using UnityEngine;

/// <summary>Panelin cizimi ayri bilesendedir: kapatilinca Unity OnGUI'yi hic cagirmaz.</summary>
public class SlicePanelView : MonoBehaviour
{
    internal SlicePanel owner;

    private void OnGUI()
    {
        if (owner != null) owner.Draw();
    }
}
