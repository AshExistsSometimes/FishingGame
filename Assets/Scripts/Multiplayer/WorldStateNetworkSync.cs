
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Replicates authoritative world state from the server to all clients.
/// </summary>
public class WorldStateNetworkSync : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private WeatherController weatherController;
    [SerializeField] private WindManager windManager;
    [SerializeField] private EventDirector eventDirector;

    [Header("Replication Intervals")]
    [Min(0.05f)]
    [SerializeField] private float timeUpdateInterval = 0.25f;

    [Min(0.05f)]
    [SerializeField] private float windUpdateInterval = 0.1f;

    private readonly NetworkVariable<float> networkTimeOfDay = new(
        12f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<bool> networkCyclePaused = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<int> networkWeatherIndex = new(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<float> networkWindAngle = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<float> networkWindStrength = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<Vector2> networkWindRange = new(
        Vector2.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private readonly NetworkVariable<bool> networkWindOverride = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private float timeUpdateTimer;
    private float windUpdateTimer;

    private int lastPublishedWeatherIndex = -1;

    private void Awake()
    {
        if (weatherController == null)
            weatherController = WeatherController.Instance;

        if (windManager == null)
            windManager = WindManager.Instance;

        if (eventDirector == null)
            eventDirector = FindObjectOfType<EventDirector>();
    }

    public override void OnNetworkSpawn()
    {
        if (weatherController == null)
            weatherController = WeatherController.Instance;

        if (windManager == null)
            windManager = WindManager.Instance;

        if (eventDirector == null)
            eventDirector = FindObjectOfType<EventDirector>();

        if (weatherController != null)
            weatherController.SetNetworkTimeAuthority(true);

        if (IsServer)
        {
            PublishTime();
            PublishWind();
            PublishWeather();
        }
        else
        {
            networkTimeOfDay.OnValueChanged += OnTimeChanged;
            networkCyclePaused.OnValueChanged += OnCyclePauseChanged;
            networkWeatherIndex.OnValueChanged += OnWeatherChanged;

            networkWindAngle.OnValueChanged += OnWindChanged;
            networkWindStrength.OnValueChanged += OnWindChanged;
            networkWindRange.OnValueChanged += OnWindRangeChanged;
            networkWindOverride.OnValueChanged += OnWindOverrideChanged;

            ApplyInitialState();
        }
    }

    private void Update()
    {
        if (!IsSpawned)
            return;

        if (IsServer)
            UpdateServerReplication();
    }

    // Periodically publishes the server's current world state
    private void UpdateServerReplication()
    {
        timeUpdateTimer += Time.deltaTime;
        windUpdateTimer += Time.deltaTime;

        if (timeUpdateTimer >= timeUpdateInterval)
        {
            timeUpdateTimer = 0f;
            PublishTime();
        }

        if (windUpdateTimer >= windUpdateInterval)
        {
            windUpdateTimer = 0f;
            PublishWind();
        }

        PublishWeather();
    }

    // Publishes the current time and cycle pause state
    private void PublishTime()
    {
        if (weatherController == null)
            return;

        networkTimeOfDay.Value = weatherController.TimeOfDay;
        networkCyclePaused.Value = weatherController.CyclePaused;
    }

    // Publishes the current wind state
    private void PublishWind()
    {
        if (windManager == null)
            return;

        networkWindAngle.Value = windManager.WindAngle;
        networkWindStrength.Value = windManager.WindStrength;
        networkWindRange.Value = windManager.MinMaxWindSpeed;
        networkWindOverride.Value = windManager.HasDirectionOverride;
    }

    // Publishes the active EventDirector weather entry
    private void PublishWeather()
    {
        if (eventDirector == null)
            return;

        int weatherIndex = eventDirector.CurrentWeatherIndex;

        if (weatherIndex == lastPublishedWeatherIndex)
            return;

        lastPublishedWeatherIndex = weatherIndex;
        networkWeatherIndex.Value = weatherIndex;
    }

    // Applies the latest replicated state when a client joins
    private void ApplyInitialState()
    {
        if (weatherController != null)
        {
            weatherController.SetTimeOfDay(networkTimeOfDay.Value);
            weatherController.SetCyclePaused(networkCyclePaused.Value);
        }

        ApplyWindState();

        if (eventDirector != null && networkWeatherIndex.Value >= 0)
        {
            eventDirector.ApplyNetworkWeatherIndex(
                networkWeatherIndex.Value,
                true);
        }
    }

    private void OnTimeChanged(float previousValue, float newValue)
    {
        if (weatherController != null)
            weatherController.SetTimeOfDay(newValue);
    }

    private void OnCyclePauseChanged(bool previousValue, bool newValue)
    {
        if (weatherController != null)
            weatherController.SetCyclePaused(newValue);
    }

    private void OnWeatherChanged(int previousValue, int newValue)
    {
        if (eventDirector == null || newValue < 0)
            return;

        eventDirector.ApplyNetworkWeatherIndex(newValue, false);
    }

    private void OnWindChanged(float previousValue, float newValue)
    {
        ApplyWindState();
    }

    private void OnWindRangeChanged(Vector2 previousValue, Vector2 newValue)
    {
        ApplyWindState();
    }

    private void OnWindOverrideChanged(bool previousValue, bool newValue)
    {
        ApplyWindState();
    }

    // Applies all replicated wind values together
    private void ApplyWindState()
    {
        if (windManager == null)
            return;

        windManager.ApplyNetworkState(
            networkWindAngle.Value,
            networkWindStrength.Value,
            networkWindRange.Value,
            networkWindOverride.Value);
    }

    public override void OnNetworkDespawn()
    {
        if (weatherController != null)
            weatherController.SetNetworkTimeAuthority(false);

        if (!IsServer)
        {
            networkTimeOfDay.OnValueChanged -= OnTimeChanged;
            networkCyclePaused.OnValueChanged -= OnCyclePauseChanged;
            networkWeatherIndex.OnValueChanged -= OnWeatherChanged;

            networkWindAngle.OnValueChanged -= OnWindChanged;
            networkWindStrength.OnValueChanged -= OnWindChanged;
            networkWindRange.OnValueChanged -= OnWindRangeChanged;
            networkWindOverride.OnValueChanged -= OnWindOverrideChanged;
        }
    }

    // Allows server-side systems to request an immediate time update
    public void ForceTimeReplication()
    {
        if (IsServer)
            PublishTime();
    }

    // Allows server-side systems to request an immediate wind update
    public void ForceWindReplication()
    {
        if (IsServer)
            PublishWind();
    }
}
