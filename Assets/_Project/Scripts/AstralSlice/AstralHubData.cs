using System;
using UnityEngine;

/// <summary>
/// Hub ortami prefab'inin oyun verisi (AstralHubBuilder yerlesimden yazar). Butun noktalar OYUN duzlemindedir (x, y);
/// sahne uzayindaki z derinligi y = z * sin(35) olur. Yalniz okunur; carpismayi ve istasyon yerlerini AstralHub kurar.
/// </summary>
[DisallowMultipleComponent]
public class AstralHubData : MonoBehaviour
{
    [Serializable]
    public struct Station
    {
        public HubInteractable.InteractionType type;
        [Tooltip("Etkilesim noktasi (oyun duzlemi).")]
        public Vector2 point;
    }

    [Serializable]
    public class Polygon
    {
        public Vector2[] points;
    }

    [Tooltip("Yurunebilir cokgen, oyun duzlemi.")]
    public Vector2[] walkable;
    [Tooltip("Yurunebilir cokgen, sahne uzayi (x, z metre): zemin maskesi bunu ister.")]
    public Vector2[] walkableScene;
    public Polygon[] blockers;
    [Tooltip("Zeminin gercek kenari, oyun duzlemi.")]
    public Rect groundArea;
    public Station[] stations;
    public Vector2 spawn;
    [Tooltip("Patlamanin merkezi ve Nabiz cani, ortam kokune gore sahne uzayi (metre).")]
    public Vector3 epicenter, bell;
}
