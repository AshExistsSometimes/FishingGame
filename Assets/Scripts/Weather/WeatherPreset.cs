
using UnityEngine;

[CreateAssetMenu(fileName = "New Weather Preset", menuName = "Weather/Weather Preset")]
public class WeatherPreset : ScriptableObject
{
    [Header("Transition")]
    [Tooltip("How long it takes to transition into this weather.")]
    [Min(0f)] public float TransitionDuration = 5f;

    [Header("Wind")]
    [Tooltip("Minimum and maximum wind strength for this weather. X = minimum, Y = maximum.")]
    public Vector2 MinMaxWindSpeed = new Vector2(0f, 20f);

    [Header("Fog")]
    public bool UseFog = true;
    public FogMode FogMode = FogMode.ExponentialSquared;

    [Tooltip("Fog density during daytime.")]
    [Min(0f)] public float DaytimeFogDensity = 0.01f;

    [Tooltip("Fog density during nighttime.")]
    [Min(0f)] public float NighttimeFogDensity = 0.02f;

    public Gradient FogColour = new Gradient();

    [Header("Directional Light")]
    [Tooltip("Directional light colour throughout the day.")]
    public Gradient DirectionalLightColour = new Gradient();

    [Tooltip("Directional light intensity throughout the day. X = time (0-1), Y = intensity.")]
    public AnimationCurve DirectionalLightIntensity = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.25f, 0.5f),
        new Keyframe(0.5f, 1f),
        new Keyframe(0.75f, 0.5f),
        new Keyframe(1f, 0f));

    [Header("Ocean")]
    [Tooltip("Reference: _Wave_Height_Intensity")]
    [Range(0f, 1.5f)] public float WaveHeight = 0.758f;

    [Tooltip("Reference: _Wave_Depth_Intensity")]
    [Range(0f, 0.4f)] public float WaveDepth = 0.103f;

    [Tooltip("Reference: _Foam_Color")]
    public Gradient FoamColour = new Gradient();

    [Tooltip("Reference: _Shallow_Color")]
    public Gradient ShallowColour = new Gradient();

    [Tooltip("Reference: _Deep_Color")]
    public Gradient DeepColour = new Gradient();

    [Header("Sky")]
    [Tooltip("Reference: _Cloud_Density")]
    [Range(0f, 2.34f)] public float CloudDensity = 0.8f;

    [Tooltip("Reference: _Skybox_Colour_1")]
    public Gradient SkyColour1 = new Gradient();

    [Tooltip("Reference: _Skybox_Colour_2")]
    public Gradient SkyColour2 = new Gradient();

    [Tooltip("Reference: _Cloud_Color")]
    public Gradient CloudColour = new Gradient();

    private void OnValidate()
    {
        MinMaxWindSpeed.x = Mathf.Max(0f, MinMaxWindSpeed.x);
        MinMaxWindSpeed.y = Mathf.Max(MinMaxWindSpeed.x, MinMaxWindSpeed.y);
    }
}
