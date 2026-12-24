
using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class WindManager : MonoBehaviour
{
    public static WindManager Instance { get; private set; }

    public bool GizmosOn = true;

    [Header("Default Wind Strength")]
    [Tooltip("Wind strength range used when no weather preset is active. X = minimum, Y = maximum.")]
    [SerializeField] private Vector2 defaultMinMaxWindSpeed = new Vector2(0f, 20f);

    [Header("Change Intervals")]
    [Tooltip("Minimum time between random wind direction changes.")]
    [Min(0f)]
    [SerializeField] private float minimumDirectionInterval = 100f;

    [Tooltip("Maximum time between random wind direction changes.")]
    [Min(0f)]
    [SerializeField] private float maximumDirectionInterval = 300f;

    [Tooltip("Minimum time between random wind strength changes.")]
    [Min(0f)]
    [SerializeField] private float minimumStrengthInterval = 100f;

    [Tooltip("Maximum time between random wind strength changes.")]
    [Min(0f)]
    [SerializeField] private float maximumStrengthInterval = 300f;

    [Header("Transition Duration")]
    [Tooltip("Minimum time taken to transition to a new wind direction or strength.")]
    [Min(0f)]
    [SerializeField] private float minimumTransitionDuration = 5f;

    [Tooltip("Maximum time taken to transition to a new wind direction or strength.")]
    [Min(0f)]
    [SerializeField] private float maximumTransitionDuration = 45f;

    [Header("Direction")]
    [Tooltip("Maximum angle a random direction change can move from the current direction.")]
    [Range(0f, 180f)]
    [SerializeField] private float maximumRandomDirectionChange = 45f;

    [Header("Scene Gizmo")]
    [Tooltip("Radius of the in-scene compass.")]
    [Min(0.1f)]
    [SerializeField] private float compassRadius = 3f;

    [Tooltip("Height above the WindManager transform at which the compass is drawn.")]
    [SerializeField] private float compassHeight = 2f;

    [Tooltip("Length of the wind direction indicator, as a fraction of compass radius.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float directionIndicatorLength = 0.8f;

    [Tooltip("Current wind direction. 0 degrees points along world +X.")]
    public float WindAngle { get; private set; }

    [Tooltip("Current wind strength.")]
    public float WindStrength { get; private set; }

    [Tooltip("Current wind vector. X and Y represent world X and Z respectively.")]
    public Vector2 WindVector2
    {
        get
        {
            float radians = WindAngle * Mathf.Deg2Rad;

            return new Vector2(
                Mathf.Cos(radians) * WindStrength,
                -Mathf.Sin(radians) * WindStrength);
        }
    }

    [Tooltip("Minimum and maximum wind strength for the currently active weather.")]
    public Vector2 MinMaxWindSpeed { get; private set; }

    public float MinimumWindStrength => MinMaxWindSpeed.x;
    public float MaximumWindStrength => MinMaxWindSpeed.y;

    public bool HasDirectionOverride { get; private set; }

    public float TimeUntilNextDirectionChange { get; private set; } = -1f;
    public float TimeUntilNextStrengthChange { get; private set; } = -1f;

    public bool IsDirectionTransitioning => isDirectionTransitioning;
    public bool IsStrengthTransitioning => isStrengthTransitioning;

    private WeatherController weatherController;

    private Coroutine directionRoutine;
    private Coroutine strengthRoutine;
    private Coroutine strengthTransitionRoutine;

    private bool isDirectionTransitioning;
    private bool isStrengthTransitioning;
    private bool networkClientMode;

    private float directionStartAngle;
    private float targetWindAngle;
    private float directionElapsed;
    private float directionDuration;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("Multiple WindManagers detected.", this);
            enabled = false;
            return;
        }

        Instance = this;

        defaultMinMaxWindSpeed.x = Mathf.Max(0f, defaultMinMaxWindSpeed.x);
        defaultMinMaxWindSpeed.y = Mathf.Max(
            defaultMinMaxWindSpeed.x,
            defaultMinMaxWindSpeed.y);

        MinMaxWindSpeed = defaultMinMaxWindSpeed;

        WindAngle = Random.Range(0f, 360f);
        targetWindAngle = WindAngle;

        WindStrength = Random.Range(
            MinMaxWindSpeed.x,
            MinMaxWindSpeed.y);
    }

    private void Start()
    {
        weatherController = WeatherController.Instance;

        if (weatherController != null)
        {
            weatherController.OnWeatherStarted += OnWeatherStarted;

            if (weatherController.CurrentWeather != null &&
                IsServerAuthority())
            {
                SetWindRange(weatherController.CurrentWeather.MinMaxWindSpeed);
            }
        }

        if (IsServerAuthority())
        {
            directionRoutine = StartCoroutine(DirectionRoutine());
            strengthRoutine = StartCoroutine(StrengthRoutine());
        }
        else
        {
            networkClientMode = true;
        }
    }

    private void Update()
    {
        if (networkClientMode)
            return;

        if (!IsServerAuthority())
            return;

        UpdateWindDirection();
        ClampWindStrength();

        if (TimeUntilNextDirectionChange > 0f)
        {
            TimeUntilNextDirectionChange = Mathf.Max(
                0f,
                TimeUntilNextDirectionChange - Time.deltaTime);
        }

        if (TimeUntilNextStrengthChange > 0f)
        {
            TimeUntilNextStrengthChange = Mathf.Max(
                0f,
                TimeUntilNextStrengthChange - Time.deltaTime);
        }
    }

    private void OnDestroy()
    {
        if (weatherController != null)
            weatherController.OnWeatherStarted -= OnWeatherStarted;

        if (Instance == this)
            Instance = null;
    }

    // Determines whether this instance is allowed to generate wind
    private bool IsServerAuthority()
    {
        if (NetworkManager.Singleton == null)
            return true;

        return NetworkManager.Singleton.IsServer;
    }

    // Updates the wind range when a new weather preset becomes active
    private void OnWeatherStarted(WeatherPreset preset)
    {
        if (!IsServerAuthority() || preset == null)
            return;

        SetWindRange(preset.MinMaxWindSpeed);
    }

    // Sets the target wind strength range and smoothly transitions into it
    public void SetWindRange(Vector2 range)
    {
        if (!IsServerAuthority())
            return;

        range.x = Mathf.Max(0f, range.x);
        range.y = Mathf.Max(range.x, range.y);

        float targetStrength = Random.Range(range.x, range.y);

        float duration = Random.Range(
            minimumTransitionDuration,
            maximumTransitionDuration);

        StartWindTransition(range, targetStrength, duration);
    }

    // Sets a direction target and enables an external direction override
    public void SetWindDirection(float angle)
    {
        if (!IsServerAuthority())
            return;

        HasDirectionOverride = true;

        float duration = Random.Range(
            minimumTransitionDuration,
            maximumTransitionDuration);

        StartDirectionTransition(angle, duration);
    }

    // Releases an external direction override and resumes random direction changes
    public void ClearWindDirectionOverride()
    {
        if (!IsServerAuthority())
            return;

        HasDirectionOverride = false;
    }

    // Applies wind values received from the server
    public void ApplyNetworkState(
        float angle,
        float strength,
        Vector2 range,
        bool directionOverride)
    {
        if (IsServerAuthority())
            return;

        networkClientMode = true;

        range.x = Mathf.Max(0f, range.x);
        range.y = Mathf.Max(range.x, range.y);

        MinMaxWindSpeed = range;
        WindAngle = Mathf.Repeat(angle, 360f);
        WindStrength = Mathf.Clamp(strength, range.x, range.y);
        HasDirectionOverride = directionOverride;

        targetWindAngle = WindAngle;
        isDirectionTransitioning = false;
        isStrengthTransitioning = false;
    }

    // Starts a smooth transition towards a new direction
    private void SetDirectionTarget(float angle)
    {
        float duration = Random.Range(
            minimumTransitionDuration,
            maximumTransitionDuration);

        StartDirectionTransition(angle, duration);
    }

    // Begins a timed direction transition from the current angle
    private void StartDirectionTransition(float angle, float duration)
    {
        targetWindAngle = Mathf.Repeat(angle, 360f);
        directionStartAngle = WindAngle;

        directionElapsed = 0f;
        directionDuration = duration;

        TimeUntilNextDirectionChange = -1f;

        if (duration <= 0f)
        {
            WindAngle = targetWindAngle;
            isDirectionTransitioning = false;
            return;
        }

        isDirectionTransitioning = true;
    }

    // Smoothly interpolates the wind direction without changing wind strength
    private void UpdateWindDirection()
    {
        if (!isDirectionTransitioning)
            return;

        directionElapsed += Time.deltaTime;

        float progress = Mathf.Clamp01(
            directionElapsed / directionDuration);

        float easedProgress = Mathf.SmoothStep(0f, 1f, progress);

        WindAngle = Mathf.Repeat(
            Mathf.LerpAngle(
                directionStartAngle,
                targetWindAngle,
                easedProgress),
            360f);

        if (progress >= 1f)
        {
            WindAngle = targetWindAngle;
            isDirectionTransitioning = false;
        }
    }

    // Keeps wind strength inside the current interpolated range
    private void ClampWindStrength()
    {
        WindStrength = Mathf.Clamp(
            WindStrength,
            MinMaxWindSpeed.x,
            MinMaxWindSpeed.y);
    }

    // Periodically selects a new random direction within the configured angle range
    private IEnumerator DirectionRoutine()
    {
        while (true)
        {
            if (HasDirectionOverride)
            {
                TimeUntilNextDirectionChange = -1f;
                yield return null;
                continue;
            }

            while (isDirectionTransitioning)
            {
                TimeUntilNextDirectionChange = -1f;
                yield return null;
            }

            float interval = Random.Range(
                minimumDirectionInterval,
                maximumDirectionInterval);

            TimeUntilNextDirectionChange = interval;

            yield return new WaitForSeconds(interval);

            if (HasDirectionOverride)
                continue;

            float offset = Random.Range(
                -maximumRandomDirectionChange,
                maximumRandomDirectionChange);

            SetDirectionTarget(WindAngle + offset);

            while (isDirectionTransitioning)
                yield return null;
        }
    }

    // Periodically selects new wind strengths independently of wind direction
    private IEnumerator StrengthRoutine()
    {
        while (true)
        {
            while (isStrengthTransitioning)
            {
                TimeUntilNextStrengthChange = -1f;
                yield return null;
            }

            float interval = Random.Range(
                minimumStrengthInterval,
                maximumStrengthInterval);

            TimeUntilNextStrengthChange = interval;

            yield return new WaitForSeconds(interval);

            while (isStrengthTransitioning)
                yield return null;

            StartStrengthTransition();

            while (isStrengthTransitioning)
                yield return null;
        }
    }

    // Starts a strength transition without changing the active range
    private void StartStrengthTransition()
    {
        float targetStrength = Random.Range(
            MinMaxWindSpeed.x,
            MinMaxWindSpeed.y);

        float duration = Random.Range(
            minimumTransitionDuration,
            maximumTransitionDuration);

        StartWindTransition(
            MinMaxWindSpeed,
            targetStrength,
            duration);
    }

    // Starts a strength and range transition from their current values
    private void StartWindTransition(
        Vector2 targetRange,
        float targetStrength,
        float duration)
    {
        if (strengthTransitionRoutine != null)
        {
            StopCoroutine(strengthTransitionRoutine);
            strengthTransitionRoutine = null;
        }

        targetRange.x = Mathf.Max(0f, targetRange.x);
        targetRange.y = Mathf.Max(targetRange.x, targetRange.y);

        targetStrength = Mathf.Clamp(
            targetStrength,
            targetRange.x,
            targetRange.y);

        Vector2 startingRange = MinMaxWindSpeed;
        float startingStrength = Mathf.Clamp(
            WindStrength,
            startingRange.x,
            startingRange.y);

        if (duration <= 0f)
        {
            MinMaxWindSpeed = targetRange;
            WindStrength = targetStrength;
            isStrengthTransitioning = false;
            return;
        }

        isStrengthTransitioning = true;
        TimeUntilNextStrengthChange = -1f;

        strengthTransitionRoutine = StartCoroutine(
            TransitionWindStrength(
                startingRange,
                startingStrength,
                targetRange,
                targetStrength,
                duration));
    }

    // Smoothly transitions both the active strength range and current strength
    private IEnumerator TransitionWindStrength(
        Vector2 startingRange,
        float startingStrength,
        Vector2 targetRange,
        float targetStrength,
        float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / duration);
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);

            MinMaxWindSpeed = Vector2.Lerp(
                startingRange,
                targetRange,
                easedProgress);

            WindStrength = Mathf.Lerp(
                startingStrength,
                targetStrength,
                easedProgress);

            ClampWindStrength();

            yield return null;
        }

        MinMaxWindSpeed = targetRange;
        WindStrength = targetStrength;

        isStrengthTransitioning = false;
        strengthTransitionRoutine = null;
    }

    // Draws a compass and wind direction indicator in the Scene view
    private void OnDrawGizmos()
    {
        if (!GizmosOn)
            return;

        Vector3 centre = transform.position + Vector3.up * compassHeight;

        float radians = WindAngle * Mathf.Deg2Rad;

        Vector3 windDirection = new Vector3(
            -Mathf.Cos(radians),
            0f,
            Mathf.Sin(radians)).normalized;

        Vector3 right = Vector3.Cross(Vector3.up, windDirection).normalized;

        Gizmos.color = Color.white;

        const int segments = 48;

        Vector3 previousPoint = centre + Vector3.forward * compassRadius;

        for (int i = 1; i <= segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;

            Vector3 point = centre + new Vector3(
                Mathf.Sin(angle) * compassRadius,
                0f,
                Mathf.Cos(angle) * compassRadius);

            Gizmos.DrawLine(previousPoint, point);
            previousPoint = point;
        }

        float markerLength = compassRadius * 0.12f;

        Gizmos.DrawLine(
            centre + Vector3.forward * (compassRadius - markerLength),
            centre + Vector3.forward * compassRadius);

        Gizmos.DrawLine(
            centre + Vector3.right * (compassRadius - markerLength),
            centre + Vector3.right * compassRadius);

        Gizmos.DrawLine(
            centre + Vector3.back * (compassRadius - markerLength),
            centre + Vector3.back * compassRadius);

        Gizmos.DrawLine(
            centre + Vector3.left * (compassRadius - markerLength),
            centre + Vector3.left * compassRadius);

        float arrowLength = compassRadius * directionIndicatorLength;
        Vector3 arrowTip = centre + windDirection * arrowLength;
        Vector3 arrowBase = centre - windDirection * (arrowLength * 0.2f);
        float arrowHeadLength = compassRadius * 0.12f;
        float arrowHeadWidth = compassRadius * 0.07f;

        Gizmos.color = Color.red;
        Gizmos.DrawLine(arrowBase, arrowTip);

        Gizmos.DrawLine(
            arrowTip,
            arrowTip - windDirection * arrowHeadLength + right * arrowHeadWidth);

        Gizmos.DrawLine(
            arrowTip,
            arrowTip - windDirection * arrowHeadLength - right * arrowHeadWidth);

        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(centre, compassRadius * 0.025f);

#if UNITY_EDITOR
        UnityEditor.Handles.color = Color.white;

        UnityEditor.Handles.Label(
            centre + Vector3.forward * (compassRadius + markerLength),
            "N");

        UnityEditor.Handles.Label(
            centre + Vector3.right * (compassRadius + markerLength),
            "E");

        UnityEditor.Handles.Label(
            centre + Vector3.back * (compassRadius + markerLength),
            "S");

        UnityEditor.Handles.Label(
            centre + Vector3.left * (compassRadius + markerLength),
            "W");

        UnityEditor.Handles.Label(
            centre + windDirection * (arrowLength + markerLength),
            $"Wind: {Mathf.Repeat(WindAngle + 180f, 360f):F1}° | Strength: {WindStrength:F2}");
#endif
    }

    private void OnValidate()
    {
        defaultMinMaxWindSpeed.x = Mathf.Max(0f, defaultMinMaxWindSpeed.x);
        defaultMinMaxWindSpeed.y = Mathf.Max(
            defaultMinMaxWindSpeed.x,
            defaultMinMaxWindSpeed.y);

        minimumDirectionInterval = Mathf.Max(0f, minimumDirectionInterval);
        maximumDirectionInterval = Mathf.Max(
            minimumDirectionInterval,
            maximumDirectionInterval);

        minimumStrengthInterval = Mathf.Max(0f, minimumStrengthInterval);
        maximumStrengthInterval = Mathf.Max(
            minimumStrengthInterval,
            maximumStrengthInterval);

        minimumTransitionDuration = Mathf.Max(0f, minimumTransitionDuration);
        maximumTransitionDuration = Mathf.Max(
            minimumTransitionDuration,
            maximumTransitionDuration);
    }
}
