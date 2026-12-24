using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
[DefaultExecutionOrder(-100)]
public class BoatController : NetworkBehaviour
{
    [Header("Movement")]
    [Min(0f)]
    [SerializeField] private float maximumSpeed = 8f;

    [Min(0f)]
    [SerializeField] private float acceleration = 3f;

    [Min(0f)]
    [SerializeField] private float turnSpeed = 35f;

    [Header("Wind Influence")]
    [Tooltip("Maximum percentage change to boat speed at maximum wind strength")]
    [Range(0f, 1f)]
    [SerializeField] private float windSpeedInfluence = 0.2f;

    [Tooltip("Maximum percentage change to acceleration at maximum wind strength")]
    [Range(0f, 1f)]
    [SerializeField] private float windAccelerationInfluence = 0.2f;

    [Header("Rocking")]
    [SerializeField] private WeatherController weatherController;

    [Min(0f)]
    [SerializeField] private float baseRockAngle = 1f;

    [Min(0f)]
    [SerializeField] private float waveRockMultiplier = 4f;

    [Min(0f)]
    [SerializeField] private float rockSpeed = 1f;

    private Vector2 helmInput;

    private float currentSpeed;
    private float currentYaw;

    private void Awake()
    {
        currentYaw = transform.eulerAngles.y;

        if (weatherController == null)
            weatherController = WeatherController.Instance;

        if (weatherController == null)
            weatherController = FindObjectOfType<WeatherController>();
    }

    private void Update()
    {
        if (!IsServer || !IsSpawned)
            return;

        HandleBoatMovement();
    }

    // Receives steering and throttle input from the helm
    public void SetHelmInput(Vector2 input)
    {
        if (!IsServer)
            return;

        helmInput = Vector2.ClampMagnitude(input, 1f);
    }

    // Handles movement, wind influence and weather-dependent rocking
    private void HandleBoatMovement()
    {
        currentYaw +=
            helmInput.x * turnSpeed * Time.deltaTime;

        Quaternion yawRotation =
            Quaternion.Euler(0f, currentYaw, 0f);

        Vector3 forward =
            yawRotation * Vector3.forward;

        float windDot = GetWindAlignment(forward);

        float effectiveMaximumSpeed =
            maximumSpeed *
            Mathf.Max(
                0.1f,
                1f + windDot * windSpeedInfluence);

        float effectiveAcceleration =
            acceleration *
            Mathf.Max(
                0.1f,
                1f + windDot * windAccelerationInfluence);

        float targetSpeed =
            helmInput.y * effectiveMaximumSpeed;

        currentSpeed = Mathf.MoveTowards(
            currentSpeed,
            targetSpeed,
            effectiveAcceleration * Time.deltaTime);

        currentSpeed = Mathf.Clamp(
            currentSpeed,
            -effectiveMaximumSpeed,
            effectiveMaximumSpeed);

        transform.position +=
            forward * currentSpeed * Time.deltaTime;

        float waveHeight = weatherController != null
            ? weatherController.CurrentWaveHeight
            : 0.75f;

        float rockAmount =
            baseRockAngle +
            Mathf.Max(0f, waveHeight) * waveRockMultiplier;

        float time = Time.time * rockSpeed;

        float pitch =
            Mathf.Sin(time) * rockAmount;

        float roll =
            Mathf.Sin(time * 0.8f + 1.2f) * rockAmount;

        Quaternion rockingRotation =
            Quaternion.Euler(pitch, 0f, roll);

        transform.rotation =
            yawRotation * rockingRotation;
    }

    // Returns how closely the boat's travel direction aligns with the wind
    private float GetWindAlignment(Vector3 boatForward)
    {
        WindManager windManager = WindManager.Instance;

        if (windManager == null ||
            windManager.WindStrength <= 0f)
            return 0f;

        float maximumWindStrength =
            windManager.MaximumWindStrength;

        if (maximumWindStrength <= 0f)
            return 0f;

        Vector2 windVector = windManager.WindVector2;

        if (windVector.sqrMagnitude <= 0.0001f)
            return 0f;

        Vector3 windDirection = new Vector3(
            windVector.x,
            0f,
            windVector.y).normalized;

        float travelDirectionSign = Mathf.Abs(helmInput.y) > 0.001f
            ? Mathf.Sign(helmInput.y)
            : Mathf.Sign(currentSpeed);

        if (Mathf.Approximately(travelDirectionSign, 0f))
            return 0f;

        Vector3 travelDirection =
            boatForward * travelDirectionSign;

        float windStrengthFactor = Mathf.Clamp01(
            windManager.WindStrength / maximumWindStrength);

        return -Vector3.Dot(
            travelDirection,
            windDirection) * windStrengthFactor;
    }
}