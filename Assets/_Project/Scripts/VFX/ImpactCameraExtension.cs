using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// ImpactDirector'un kameraya uzandigi tek nokta: Cinemachine boru hattinin SONUNDA konumu kaydirir (darbe tepmesi) ve
/// ortografik boyutu carpar (zoom). Cinemachine'in kendi degerlerini ezmez; her kare yeniden uygulanir, kaldirilinca iz kalmaz.
/// Ana kamera iki goruntu kipinin de kaynagidir (derinlik kamerasi ve eski ortografik duzen ana kameranin konumunu ve
/// ortografik boyutunu izler), bu yuzden ikisi de ayni yolla calisir. Yalniz ImpactDirector ekler ve sürer.
/// </summary>
[DisallowMultipleComponent]
public class ImpactCameraExtension : CinemachineExtension
{
    [HideInInspector] public Vector2 offset;
    [HideInInspector] public float zoomFactor = 1f;

    /// <summary>Son karede bizim degisikligimizden ONCE olan ortografik boyut ve konum (zoom kisiti icin).</summary>
    public float BaseOrtho { get; private set; }
    public Vector3 BaseCenter { get; private set; }
    public bool IsOrthographic { get; private set; }
    public bool HasSample { get; private set; }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage,
        ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize) return;

        IsOrthographic = state.Lens.Orthographic;
        BaseOrtho = state.Lens.OrthographicSize;
        BaseCenter = state.GetFinalPosition();
        HasSample = true;

        if (offset.sqrMagnitude > 1e-8f)
            state.PositionCorrection += new Vector3(offset.x, offset.y, 0f);
        if (zoomFactor < 0.9995f && IsOrthographic)
            state.Lens.OrthographicSize = BaseOrtho * Mathf.Clamp(zoomFactor, 0.5f, 1f);
    }
}
