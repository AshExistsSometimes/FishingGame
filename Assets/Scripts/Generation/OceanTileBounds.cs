using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
public class OceanTileBounds : MonoBehaviour
{
    [Header("Culling Buffer")]
    [Tooltip("Extra bounds added around the plane to delay frustum culling.")]
    [SerializeField] private Vector3 boundsExpansion = new Vector3(20f, 5f, 20f);

    private void Awake()
    {
        ExpandBounds();
    }

    private void ExpandBounds()
    {
        MeshFilter meshFilter = GetComponent<MeshFilter>();
        Mesh mesh = meshFilter.mesh;

        Bounds bounds = mesh.bounds;
        bounds.Expand(boundsExpansion);
        mesh.bounds = bounds;
    }
}