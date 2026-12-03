using System;
using UnityEngine;

/// <summary>
/// Paket 5: savas odasi / boss arenasi ortam prefab'inin oyun verisi. AstralArenaBuilder yerlesimden (tb.layout/1) yazar;
/// AstralRoom bu veriden carpismayi, kapilari, dogus noktalarini ve etkilesimli nesneleri kurar. Noktalar aksi yazilmadikca
/// OYUN duzlemindedir (x, y); sahne uzayindaki z derinligi y = z * sin(35) olur. Yalniz okunur.
/// </summary>
[DisallowMultipleComponent]
public class AstralArenaData : MonoBehaviour
{
    [Serializable]
    public class Polygon
    {
        [Tooltip("Yerlesimdeki sebep (cornerCut, rift, crystalCover, modul adi...).")]
        public string reason;
        public Vector2[] points;
    }

    [Serializable]
    public struct Door
    {
        [Tooltip("Kapi tetiginin merkezi: kemer gozunun onundeki yurunebilir kenar (oyun duzlemi).")]
        public Vector2 point;
        [Tooltip("Kemer gozunun merkezi, sahne uzayi (x, 0, z).")]
        public Vector3 bay;
        [Tooltip("Odaya bakan yon, sahne uzayi (x, 0, z), birim.")]
        public Vector3 inward;
    }

    public enum InteractableKind { HangSlab, CrystalCover }

    [Serializable]
    public struct Interactable
    {
        public InteractableKind kind;
        [Tooltip("Zemindeki merkez (oyun duzlemi).")]
        public Vector2 point;
        [Tooltip("Levha: dusus ve siper yaricapi; kristal: engel yaricapi (sahne metresi).")]
        public float radius;
        [Tooltip("Levha: asili yukseklik (m). Kristal: kac vurusta kirilir.")]
        public float height;
        public int hits;
        [Tooltip("Kristal: kirilinca parcalarin savruldugu yaricap (sahne metresi).")]
        public float burst;
        [Tooltip("Ortam prefab'i icinde parca yollari (Group_x/Modul_i): civi, levha ya da kristal.")]
        public string nail, slab, crystal;
        [Tooltip("Kristalin carpisma engeli (blockers dizisinde; yoksa -1).")]
        public int blocker;
    }

    [Serializable]
    public struct Rift
    {
        [Tooltip("Sahne uzayi merkezi (x, z) ve yaricap (metre). Oyun duzleminde elipstir.")]
        public Vector2 center;
        public float radius;
    }

    [Tooltip("Yerlesim sahnesi (oda_meydan_kirik ...).")]
    public string scene;
    [Tooltip("Yurunebilir cokgen, oyun duzlemi.")]
    public Vector2[] walkable;
    [Tooltip("Yurunebilir cokgen, sahne uzayi (x, z metre): zemin maskesi bunu ister.")]
    public Vector2[] walkableScene;
    public Polygon[] blockers;
    [Tooltip("Zeminin gercek kenari, oyun duzlemi.")]
    public Rect groundArea;
    public Vector2 start;
    [Tooltip("Dusman dogus noktalari: oyuncudan, kapilardan ve engellerden uzak (kurucu secer).")]
    public Vector2[] spawns;
    [Tooltip("Tek dogus noktali (boss) odalarda kullanilan nokta.")]
    public Vector2 bossSpawn;
    public Door[] doors;
    public Interactable[] interactables;
    public Rift[] rifts;

    public static float SinElevation => Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad);

    public static Vector2 ToGameplay(float x, float z) => new Vector2(x, z * SinElevation);

    public static Vector3 ToScene(Vector2 p) => new Vector3(p.x, 0f, p.y / SinElevation);
}
