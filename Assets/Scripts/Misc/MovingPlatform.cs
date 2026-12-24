using UnityEngine;

public class MovingPlatform : MonoBehaviour
{
    private Vector3 previousPosition;
    private Quaternion previousRotation;

    private void Awake()
    {
        previousPosition = transform.position;
        previousRotation = transform.rotation;
    }

    // Stores the platform transform after all Update methods have run
    private void LateUpdate()
    {
        previousPosition = transform.position;
        previousRotation = transform.rotation;
    }

    // Calculates where a world position would be after the platform's current movement
    public Vector3 GetPositionAfterDelta(Vector3 worldPosition)
    {
        Vector3 localPosition =
            Quaternion.Inverse(previousRotation) *
            (worldPosition - previousPosition);

        return transform.position +
               transform.rotation * localPosition;
    }

    // Calculates the rotation a world rotation would have after the platform turns
    public Quaternion GetRotationAfterDelta(Quaternion worldRotation)
    {
        Quaternion rotationDelta =
            transform.rotation * Quaternion.Inverse(previousRotation);

        return rotationDelta * worldRotation;
    }
}