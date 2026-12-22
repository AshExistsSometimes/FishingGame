
using UnityEngine;

public class WindSock : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Optional WindManager reference. Uses the WindManager singleton if left empty.")]
    [SerializeField] private WindManager windManager;

    [Header("Orientation")]
    [Tooltip("Additional rotation to correct the model's local forward axis.")]
    [SerializeField] private float directionOffset;

    private void Awake()
    {
        if (windManager == null)
            windManager = WindManager.Instance;

        if (windManager == null)
            Debug.LogWarning("WindSock could not find a WindManager.", this);
    }

    private void LateUpdate()
    {
        if (windManager == null)
            windManager = WindManager.Instance;

        if (windManager == null)
            return;

        UpdateDirection();
    }

    /// <summary>
    /// Points the wind sock in the direction the wind is travelling.
    /// </summary>
    private void UpdateDirection()
    {
        float radians = windManager.WindAngle * Mathf.Deg2Rad;

        Vector3 windDirection = new Vector3(
            -Mathf.Cos(radians),
            0f,
            Mathf.Sin(radians));

        Quaternion targetRotation = Quaternion.LookRotation(
            windDirection,
            Vector3.up);

        transform.rotation = targetRotation * Quaternion.Euler(
            0f,
            directionOffset,
            0f);
    }
}
