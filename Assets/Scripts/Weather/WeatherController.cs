
using System;
using System.Collections;
using UnityEngine;

public class WeatherController : MonoBehaviour
{
    public static WeatherController Instance { get; private set; }

    [Header("Materials")]
    public Material OceanMaterial;
    public Material SkyMaterial;

    [Header("Lighting")]
    [Tooltip("The directional light used to illuminate the environment.")]
    public Light DirectionalLight;

    [Header("Wind")]
    [Tooltip("Wind manager used to control cloud and wave movement.")]
    [SerializeField] private WindManager windManager;

    [Tooltip("Cloud movement speed per unit of wind strength.")]
    [Min(0f)]
    [SerializeField] private float cloudSpeedMultiplier = 0.04f;

    [Tooltip("Wave movement speed per unit of wind strength.")]
    [Min(0f)]
    [SerializeField] private float waveSpeedMultiplier = 0.025f;

    [Header("Visual Wind Transitions")]
    [Tooltip("Maximum rate at which visual wind direction changes, in degrees per second.")]
    [Min(0f)]
    [SerializeField] private float visualDirectionTransitionSpeed = 45f;

    [Tooltip("Maximum rate at which visual wind strength changes, in wind-strength units per second.")]
    [Min(0f)]
    [SerializeField] private float visualStrengthTransitionSpeed = 2f;

    [Header("Calculated Wind Speeds")]
    [Tooltip("Calculated cloud movement vector. X and Y represent world X and Z.")]
    [SerializeField] private Vector2 cloudSpeed;

    [Tooltip("Calculated wave movement vector. X and Y represent world X and Z.")]
    [SerializeField] private Vector2 waveSpeed;

    public float CurrentWaveHeight => currentState.WaveHeight;
    public Vector2 CloudDirection => cloudSpeed;
    public Vector2 WaveDirection => waveSpeed;

    public float CloudSpeed => cloudSpeed.magnitude;
    public float WaveSpeed => waveSpeed.magnitude;

    [Header("Day/Night Cycle")]
    [Tooltip("Duration of one complete 24-hour cycle, in real-world minutes.")]
    [Min(0.01f)]
    public float DayLengthMinutes = 20f;

    [Tooltip("Pauses the day/night cycle without affecting weather transitions.")]
    public bool CyclePaused = false;

    [Tooltip("Time in hours. 0 and 24 are midnight, 12 is midday.")]
    [Range(0f, 24f)]
    [SerializeField] private float timeOfDay = 12f;

    public float TimeOfDay => timeOfDay;

    [Tooltip("Current daylight intensity. 0 = night, 1 = day.")]
    public float DaylightIntensity => GetDaylightIntensity();

    public bool IsNight => timeOfDay < 6f || timeOfDay >= 18f;

    public WeatherPreset CurrentWeather { get; private set; }

    public event Action<WeatherPreset> OnWeatherStarted;
    public event Action<WeatherPreset> OnWeatherEnded;

    private Coroutine transitionRoutine;
    private WeatherState currentState;

    private float visualWindAngle;
    private float visualWindStrength;

    private bool windMovementInitialized;
    private bool networkTimeAuthority;

    private struct WeatherState
    {
        public bool UseFog;
        public FogMode FogMode;
        public float FogDensity;
        public Color FogColour;

        public Color DirectionalLightColour;
        public float DirectionalLightIntensity;

        public float WaveHeight;
        public float WaveDepth;
        public Color FoamColour;
        public Color ShallowColour;
        public Color DeepColour;

        public float CloudDensity;
        public Color SkyColour1;
        public Color SkyColour2;
        public Color CloudColour;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Multiple WeatherControllers detected.", this);
            enabled = false;
            return;
        }

        Instance = this;

        if (windManager == null)
            windManager = WindManager.Instance;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        UpdateDayNightCycle();
        UpdateDirectionalLightRotation();

        if (CurrentWeather != null && transitionRoutine == null)
            ApplyState(EvaluatePreset(CurrentWeather));
    }

    private void LateUpdate()
    {
        UpdateWindMovement();
    }

    // Prevents clients from independently advancing networked time
    public void SetNetworkTimeAuthority(bool enabled)
    {
        networkTimeAuthority = enabled;
    }

    // Advances the time of day based on the configured day length
    private void UpdateDayNightCycle()
    {
        if (networkTimeAuthority &&
            Unity.Netcode.NetworkManager.Singleton != null &&
            !Unity.Netcode.NetworkManager.Singleton.IsServer)
            return;

        if (CyclePaused || DayLengthMinutes <= 0f)
            return;

        float cycleDuration = DayLengthMinutes * 60f;
        float hoursPerSecond = 24f / cycleDuration;

        timeOfDay += hoursPerSecond * Time.deltaTime;
        timeOfDay = Mathf.Repeat(timeOfDay, 24f);
    }

    // Rotates the directional light through 180 degrees over one full day
    private void UpdateDirectionalLightRotation()
    {
        if (DirectionalLight == null)
            return;

        float rotationX = -(timeOfDay / 24f) * 180f;

        DirectionalLight.transform.rotation = Quaternion.Euler(
            -rotationX,
            0f,
            0f);
    }

    // Smoothly transitions visual wind direction and strength independently
    private void UpdateWindMovement()
    {
        if (windManager == null)
            windManager = WindManager.Instance;

        if (windManager == null)
            return;

        float targetAngle = windManager.WindAngle;
        float targetStrength = windManager.WindStrength;

        if (!windMovementInitialized)
        {
            visualWindAngle = targetAngle;
            visualWindStrength = targetStrength;
            windMovementInitialized = true;
        }
        else
        {
            visualWindAngle = Mathf.MoveTowardsAngle(
                visualWindAngle,
                targetAngle,
                visualDirectionTransitionSpeed * Time.deltaTime);

            visualWindStrength = Mathf.MoveTowards(
                visualWindStrength,
                targetStrength,
                visualStrengthTransitionSpeed * Time.deltaTime);
        }

        float radians = visualWindAngle * Mathf.Deg2Rad;

        Vector2 visualWindVector = new Vector2(
            Mathf.Cos(radians),
            -Mathf.Sin(radians)) * visualWindStrength;

        cloudSpeed = visualWindVector * cloudSpeedMultiplier;
        waveSpeed = visualWindVector * waveSpeedMultiplier;

        if (OceanMaterial != null)
        {
            OceanMaterial.SetVector(
                "_Wave_Speed",
                new Vector4(waveSpeed.x, waveSpeed.y, 0f, 0f));
        }

        if (SkyMaterial != null)
        {
            SkyMaterial.SetVector(
                "_Cloud_Speed",
                new Vector4(cloudSpeed.x, cloudSpeed.y, 0f, 0f));
        }
    }

    // Changes the active weather and transitions to its preset
    public void SwitchToWeather(WeatherPreset preset, float transitionDuration = -1f)
    {
        if (preset == null)
        {
            Debug.LogWarning("Cannot switch to a null WeatherPreset.");
            return;
        }

        if (CurrentWeather == preset)
            return;

        WeatherPreset previousWeather = CurrentWeather;
        WeatherState startingState = currentState;

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }

        if (previousWeather != null)
            OnWeatherEnded?.Invoke(previousWeather);

        CurrentWeather = preset;
        OnWeatherStarted?.Invoke(preset);

        float duration = transitionDuration >= 0f
            ? transitionDuration
            : preset.TransitionDuration;

        if (previousWeather == null || duration <= 0f)
        {
            ApplyState(EvaluatePreset(preset));
            return;
        }

        transitionRoutine = StartCoroutine(
            TransitionWeather(startingState, preset, duration));
    }

    // Applies a networked weather change, optionally skipping its transition
    public void ApplyNetworkWeather(WeatherPreset preset, bool instant)
    {
        if (preset == null)
            return;

        if (instant)
        {
            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
                transitionRoutine = null;
            }

            if (CurrentWeather != null && CurrentWeather != preset)
                OnWeatherEnded?.Invoke(CurrentWeather);

            CurrentWeather = preset;
            ApplyState(EvaluatePreset(preset));
            OnWeatherStarted?.Invoke(preset);
            return;
        }

        SwitchToWeather(preset);
    }

    // Sets the current time of day in hours
    public void SetTimeOfDay(float value)
    {
        timeOfDay = Mathf.Repeat(value, 24f);

        UpdateDirectionalLightRotation();

        if (CurrentWeather != null && transitionRoutine == null)
            ApplyState(EvaluatePreset(CurrentWeather));
    }

    // Pauses or resumes the day/night cycle
    public void SetCyclePaused(bool paused)
    {
        CyclePaused = paused;
    }

    private float GetGradientTime()
    {
        return timeOfDay / 24f;
    }

    // Calculates daylight intensity based on the current time of day
    private float GetDaylightIntensity()
    {
        if (timeOfDay < 6f)
            return Mathf.SmoothStep(0f, 1f, timeOfDay / 6f);

        if (timeOfDay <= 18f)
            return 1f;

        return Mathf.SmoothStep(1f, 0f, (timeOfDay - 18f) / 6f);
    }

    // Evaluates a weather preset using the current time of day
    private WeatherState EvaluatePreset(WeatherPreset preset)
    {
        float gradientTime = GetGradientTime();
        float daylight = GetDaylightIntensity();

        WeatherState state = new WeatherState();

        state.UseFog = preset.UseFog;
        state.FogMode = preset.FogMode;
        state.FogDensity = Mathf.Lerp(
            preset.NighttimeFogDensity,
            preset.DaytimeFogDensity,
            daylight);

        state.FogColour = preset.FogColour.Evaluate(gradientTime);

        state.DirectionalLightColour =
            preset.DirectionalLightColour.Evaluate(gradientTime);

        state.DirectionalLightIntensity =
            Mathf.Max(0f, preset.DirectionalLightIntensity.Evaluate(gradientTime));

        state.WaveHeight = preset.WaveHeight;
        state.WaveDepth = preset.WaveDepth;
        state.FoamColour = preset.FoamColour.Evaluate(gradientTime);
        state.ShallowColour = preset.ShallowColour.Evaluate(gradientTime);
        state.DeepColour = preset.DeepColour.Evaluate(gradientTime);

        state.CloudDensity = preset.CloudDensity;
        state.SkyColour1 = preset.SkyColour1.Evaluate(gradientTime);
        state.SkyColour2 = preset.SkyColour2.Evaluate(gradientTime);
        state.CloudColour = preset.CloudColour.Evaluate(gradientTime);

        return state;
    }

    // Smoothly transitions between two weather configurations
    private IEnumerator TransitionWeather(
        WeatherState startingState,
        WeatherPreset targetPreset,
        float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / duration);
            WeatherState targetState = EvaluatePreset(targetPreset);

            WeatherState blendedState = LerpState(
                startingState,
                targetState,
                progress);

            ApplyState(blendedState);

            yield return null;
        }

        ApplyState(EvaluatePreset(targetPreset));
        transitionRoutine = null;
    }

    // Interpolates every weather property
    private WeatherState LerpState(
        WeatherState from,
        WeatherState to,
        float t)
    {
        WeatherState result = new WeatherState();

        result.UseFog = t >= 0.5f ? to.UseFog : from.UseFog;
        result.FogMode = t >= 0.5f ? to.FogMode : from.FogMode;
        result.FogDensity = Mathf.Lerp(from.FogDensity, to.FogDensity, t);
        result.FogColour = Color.Lerp(from.FogColour, to.FogColour, t);

        result.DirectionalLightColour = Color.Lerp(
            from.DirectionalLightColour,
            to.DirectionalLightColour,
            t);

        result.DirectionalLightIntensity = Mathf.Lerp(
            from.DirectionalLightIntensity,
            to.DirectionalLightIntensity,
            t);

        result.WaveHeight = Mathf.Lerp(from.WaveHeight, to.WaveHeight, t);
        result.WaveDepth = Mathf.Lerp(from.WaveDepth, to.WaveDepth, t);
        result.FoamColour = Color.Lerp(from.FoamColour, to.FoamColour, t);
        result.ShallowColour = Color.Lerp(from.ShallowColour, to.ShallowColour, t);
        result.DeepColour = Color.Lerp(from.DeepColour, to.DeepColour, t);

        result.CloudDensity = Mathf.Lerp(from.CloudDensity, to.CloudDensity, t);
        result.SkyColour1 = Color.Lerp(from.SkyColour1, to.SkyColour1, t);
        result.SkyColour2 = Color.Lerp(from.SkyColour2, to.SkyColour2, t);
        result.CloudColour = Color.Lerp(from.CloudColour, to.CloudColour, t);

        return result;
    }

    // Applies weather settings to Unity fog, lighting and materials
    private void ApplyState(WeatherState state)
    {
        currentState = state;

        RenderSettings.fog = state.UseFog;
        RenderSettings.fogMode = state.FogMode;
        RenderSettings.fogDensity = state.FogDensity;
        RenderSettings.fogColor = state.FogColour;

        if (DirectionalLight != null)
        {
            DirectionalLight.color = state.DirectionalLightColour;
            DirectionalLight.intensity = state.DirectionalLightIntensity;
        }

        if (OceanMaterial != null)
        {
            OceanMaterial.SetFloat("_Wave_Height_Intensity", state.WaveHeight);
            OceanMaterial.SetFloat("_Wave_Depth_Intensity", state.WaveDepth);

            OceanMaterial.SetColor("_Foam_Color", state.FoamColour);
            OceanMaterial.SetColor("_Shallow_Color", state.ShallowColour);
            OceanMaterial.SetColor("_Deep_Color", state.DeepColour);
        }

        if (SkyMaterial != null)
        {
            SkyMaterial.SetFloat("_Cloud_Density", state.CloudDensity);

            SkyMaterial.SetColor("_Skybox_Colour_1", state.SkyColour1);
            SkyMaterial.SetColor("_Skybox_Colour_2", state.SkyColour2);
            SkyMaterial.SetColor("_Cloud_Color", state.CloudColour);
        }
    }

    private void OnValidate()
    {
        cloudSpeedMultiplier = Mathf.Max(0f, cloudSpeedMultiplier);
        waveSpeedMultiplier = Mathf.Max(0f, waveSpeedMultiplier);

        visualDirectionTransitionSpeed = Mathf.Max(
            0f,
            visualDirectionTransitionSpeed);

        visualStrengthTransitionSpeed = Mathf.Max(
            0f,
            visualStrengthTransitionSpeed);
    }
}
