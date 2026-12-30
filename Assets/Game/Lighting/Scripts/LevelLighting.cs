using UnityEngine;

/// The four mood sliders of the level. It only hands values to the shaders, nothing runs per frame.
/// The two maps are baked by "Bamboo Leaf/Rebake Lights" (also part of "Rebuild Level").
[ExecuteAlways]
public class LevelLighting : MonoBehaviour
{
    [Tooltip("Brightness of everything the lamps do not reach")] [Range(0.4f, 1.6f)] public float ambientBrightness = 1f;
    [Tooltip("Mist between the background layers and on the floors")] [Range(0f, 2f)] public float fogAmount = 1f;
    [Tooltip("Teal light and glow of lanterns and crystals")] [Range(0f, 2f)] public float lightStrength = 1f;
    [Tooltip("Light shafts from the sun, windows and cave openings")] [Range(0f, 2f)] public float rayStrength = 1f;

    [Header("Baked, do not edit")]
    public Texture2D ambientMap;
    public Texture2D lampMap;
    public Vector2 levelSize = new Vector2(200, 60);

    static readonly int MapId = Shader.PropertyToID("_BL_Map"), TuneId = Shader.PropertyToID("_BL_Tune"),
        AmbientId = Shader.PropertyToID("_BL_AmbientMap"), LampId = Shader.PropertyToID("_BL_LampMap");

    private void OnEnable() { Apply(); }
    private void OnValidate() { if (isActiveAndEnabled) Apply(); }
    private void OnDisable() { Shader.SetGlobalVector(MapId, Vector4.zero); }

    /// Call after changing the sliders from code.
    public void Apply()
    {
        if (ambientMap == null || lampMap == null) return;
        Shader.SetGlobalTexture(AmbientId, ambientMap);
        Shader.SetGlobalTexture(LampId, lampMap);
        Shader.SetGlobalVector(MapId, new Vector4(1f / levelSize.x, 1f / levelSize.y, 1f, 0f));
        Shader.SetGlobalVector(TuneId, new Vector4(ambientBrightness, lightStrength, fogAmount, rayStrength));
    }
}
