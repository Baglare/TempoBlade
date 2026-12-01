using System.Text;
using UnityEngine;

/// <summary>Sahnedeki bir nesnenin adi ve kardes sirasiyla yolu; editordeki beklentiyle oyuncudaki nesneyi eslestirir.</summary>
public static class SlicePath
{
    public static string Of(Transform t)
    {
        var path = new StringBuilder();
        for (Transform c = t; c != null; c = c.parent)
            path.Insert(0, (c.parent != null ? "/" + c.name + "#" + c.GetSiblingIndex() : c.name)); // kok sirasi calisma aninda degisir
        return path.ToString();
    }
}
