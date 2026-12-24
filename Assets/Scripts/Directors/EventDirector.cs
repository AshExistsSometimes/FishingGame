
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

public class EventDirector : MonoBehaviour
{
    [Serializable]
    public class WeatherEntry
    {
        [Header("Weather")]
        public string WeatherName;
        public WeatherPreset Preset;

        [Header("Weather Events")]
        public UnityEvent OnWeatherStart = new UnityEvent();
        public UnityEvent OnWeatherStop = new UnityEvent();

        [Header("Probability")]
        [Range(0f, 100f)]
        public float TriggerChance = 0f;

        [Header("Availability")]
        public bool IsDefault;
        public bool CanHappenInDaytime = true;
        public bool CanHappenAtNight = true;
    }

    [Header("References")]
    [SerializeField] private WeatherController weatherController;

    [Header("Weather Timing")]
    [Min(0f)] public float MinimumWeatherInterval = 120f;
    [Min(0f)] public float MaximumWeatherInterval = 300f;

    [Tooltip("Time remaining until the next automatic weather selection.")]
    [SerializeField] private float timeUntilNextSwitch;

    public float TimeUntilNextSwitch => timeUntilNextSwitch;

    [Header("Current Weather")]
    [SerializeField] private string currentWeatherName = "None";

    public string CurrentWeatherName => currentWeatherName;

    [Header("Weather Probability")]
    [SerializeField] private List<WeatherEntry> weatherEntries = new List<WeatherEntry>();

    [Header("Probability Debug")]
    [SerializeField, HideInInspector] private float daytimeTotal;
    [SerializeField, HideInInspector] private float nighttimeTotal;
    [SerializeField, HideInInspector] private bool percentagesValid;

    public float DaytimeTotal => daytimeTotal;
    public float NighttimeTotal => nighttimeTotal;
    public bool PercentagesValid => percentagesValid;

    public bool IsNight { get; private set; }

    public WeatherEntry CurrentEntry { get; private set; }

    public int CurrentWeatherIndex
    {
        get
        {
            if (CurrentEntry == null)
                return -1;

            return weatherEntries.IndexOf(CurrentEntry);
        }
    }

    private Coroutine weatherRoutine;
    private float nextSwitchTime = -1f;

    private void OnValidate()
    {
        MinimumWeatherInterval = Mathf.Max(0f, MinimumWeatherInterval);
        MaximumWeatherInterval = Mathf.Max(
            MinimumWeatherInterval,
            MaximumWeatherInterval);

        if (weatherEntries == null)
            return;

        daytimeTotal = 0f;
        nighttimeTotal = 0f;

        foreach (WeatherEntry entry in weatherEntries)
        {
            if (entry == null)
                continue;

            entry.TriggerChance = Mathf.Clamp(entry.TriggerChance, 0f, 100f);

            if (entry.CanHappenInDaytime)
                daytimeTotal += entry.TriggerChance;

            if (entry.CanHappenAtNight)
                nighttimeTotal += entry.TriggerChance;
        }

        bool daytimeValid = Mathf.Abs(daytimeTotal - 100f) <= 0.01f;
        bool nighttimeValid = Mathf.Abs(nighttimeTotal - 100f) <= 0.01f;

        percentagesValid = daytimeValid && nighttimeValid;
    }

    private void Start()
    {
        if (weatherController == null)
            weatherController = WeatherController.Instance;

        if (weatherController == null)
        {
            Debug.LogError("EventDirector could not find a WeatherController.", this);
            return;
        }

        if (!IsServerAuthority())
            return;

        IsNight = weatherController.IsNight;

        WeatherEntry defaultEntry = GetDefaultEntry();

        if (defaultEntry == null)
        {
            Debug.LogError("EventDirector has no valid default weather entry.", this);
            return;
        }

        ApplyWeather(defaultEntry);

        weatherRoutine = StartCoroutine(WeatherRoutine());
    }

    private void Update()
    {
        if (weatherController == null)
            return;

        if (!IsServerAuthority())
            return;

        UpdateCountdown();
        SetIsNight(weatherController.IsNight);
    }

    private void OnDestroy()
    {
        if (weatherRoutine != null)
            StopCoroutine(weatherRoutine);
    }

    // Determines whether this instance is allowed to select weather
    private bool IsServerAuthority()
    {
        if (NetworkManager.Singleton == null)
            return true;

        return NetworkManager.Singleton.IsServer;
    }

    // Updates the Inspector countdown using the next scheduled switch time
    private void UpdateCountdown()
    {
        if (nextSwitchTime < 0f)
        {
            timeUntilNextSwitch = 0f;
            return;
        }

        timeUntilNextSwitch = Mathf.Max(0f, nextSwitchTime - Time.time);
    }

    // Repeatedly waits for a random interval and selects weather
    private IEnumerator WeatherRoutine()
    {
        while (true)
        {
            float waitTime = UnityEngine.Random.Range(
                MinimumWeatherInterval,
                MaximumWeatherInterval);

            nextSwitchTime = Time.time + waitTime;

            yield return new WaitForSeconds(waitTime);

            nextSwitchTime = -1f;
            timeUntilNextSwitch = 0f;

            if (!PercentagesValid)
            {
                Debug.LogWarning(
                    "Weather probabilities do not total 100% for both day and night.",
                    this);

                continue;
            }

            WeatherEntry selectedWeather = SelectRandomWeather();

            if (selectedWeather != null)
                ApplyWeather(selectedWeather);
        }
    }

    // Selects weather using the current daytime/nighttime probabilities
    private WeatherEntry SelectRandomWeather()
    {
        List<WeatherEntry> eligibleEntries = GetEligibleEntries();

        float totalChance = 0f;

        foreach (WeatherEntry entry in eligibleEntries)
            totalChance += entry.TriggerChance;

        if (totalChance <= 0f)
            return GetDefaultEntry();

        float roll = UnityEngine.Random.Range(0f, totalChance);
        float cumulativeChance = 0f;

        foreach (WeatherEntry entry in eligibleEntries)
        {
            cumulativeChance += entry.TriggerChance;

            if (roll < cumulativeChance)
                return entry;
        }

        return GetDefaultEntry();
    }

    // Returns all weather entries permitted at the current time
    private List<WeatherEntry> GetEligibleEntries()
    {
        List<WeatherEntry> eligibleEntries = new List<WeatherEntry>();

        foreach (WeatherEntry entry in weatherEntries)
        {
            if (entry == null || entry.Preset == null)
                continue;

            bool allowed = IsNight
                ? entry.CanHappenAtNight
                : entry.CanHappenInDaytime;

            if (allowed)
                eligibleEntries.Add(entry);
        }

        return eligibleEntries;
    }

    // Finds the default weather entry permitted at the current time
    private WeatherEntry GetDefaultEntry()
    {
        foreach (WeatherEntry entry in weatherEntries)
        {
            if (entry == null || !entry.IsDefault || entry.Preset == null)
                continue;

            bool allowed = IsNight
                ? entry.CanHappenAtNight
                : entry.CanHappenInDaytime;

            if (allowed)
                return entry;
        }

        return null;
    }

    // Applies a selected weather entry on the server
    private void ApplyWeather(WeatherEntry entry)
    {
        if (!IsServerAuthority())
            return;

        if (entry == null || entry.Preset == null || weatherController == null)
            return;

        if (CurrentEntry == entry)
            return;

        if (CurrentEntry != null)
            CurrentEntry.OnWeatherStop?.Invoke();

        CurrentEntry = entry;

        currentWeatherName = string.IsNullOrEmpty(entry.WeatherName)
            ? entry.Preset.name
            : entry.WeatherName;

        weatherController.SwitchToWeather(entry.Preset);

        CurrentEntry.OnWeatherStart?.Invoke();
    }

    // Applies a weather entry received from the server
    public void ApplyNetworkWeatherIndex(int index, bool instant)
    {
        if (IsServerAuthority())
            return;

        if (index < 0 || index >= weatherEntries.Count)
        {
            Debug.LogWarning(
                $"Received invalid weather entry index: {index}.",
                this);

            return;
        }

        WeatherEntry entry = weatherEntries[index];

        if (entry == null || entry.Preset == null || weatherController == null)
            return;

        if (CurrentEntry == entry)
            return;

        if (CurrentEntry != null)
            CurrentEntry.OnWeatherStop?.Invoke();

        CurrentEntry = entry;

        currentWeatherName = string.IsNullOrEmpty(entry.WeatherName)
            ? entry.Preset.name
            : entry.WeatherName;

        IsNight = weatherController.IsNight;

        weatherController.ApplyNetworkWeather(entry.Preset, instant);

        CurrentEntry.OnWeatherStart?.Invoke();
    }

    public void SetIsNight(bool isNight)
    {
        if (!IsServerAuthority())
            return;

        if (IsNight == isNight)
            return;

        IsNight = isNight;

        if (CurrentEntry != null)
        {
            bool currentWeatherAllowed = IsNight
                ? CurrentEntry.CanHappenAtNight
                : CurrentEntry.CanHappenInDaytime;

            if (currentWeatherAllowed)
                return;
        }

        WeatherEntry replacement = GetDefaultEntry();

        if (replacement == null)
            replacement = SelectRandomWeather();

        if (replacement != null)
            ApplyWeather(replacement);
        else
            Debug.LogWarning(
                "No eligible weather was found for the current time.",
                this);
    }

    public void SetTimeOfDay(float timeOfDay)
    {
        if (!IsServerAuthority())
            return;

        if (weatherController != null)
            weatherController.SetTimeOfDay(timeOfDay);
    }

    public void SwitchToWeather(WeatherPreset preset)
    {
        if (!IsServerAuthority())
            return;

        if (preset == null || weatherController == null)
            return;

        WeatherEntry matchingEntry = null;

        foreach (WeatherEntry entry in weatherEntries)
        {
            if (entry != null && entry.Preset == preset)
            {
                matchingEntry = entry;
                break;
            }
        }

        if (weatherController.CurrentWeather == preset)
            return;

        if (CurrentEntry != null)
            CurrentEntry.OnWeatherStop?.Invoke();

        CurrentEntry = matchingEntry;

        currentWeatherName = matchingEntry != null
            ? (string.IsNullOrEmpty(matchingEntry.WeatherName)
                ? preset.name
                : matchingEntry.WeatherName)
            : preset.name;

        weatherController.SwitchToWeather(preset);

        CurrentEntry?.OnWeatherStart?.Invoke();
    }
}
