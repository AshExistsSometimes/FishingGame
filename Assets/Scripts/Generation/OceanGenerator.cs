using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates ocean tiles around the player.
/// </summary>
public class OceanGenerator : MonoBehaviour
{
    [Header("Generation")]
    [SerializeField]
    [Min(1)]
    private int oceanRadius = 5;

    [SerializeField]
    private float oceanHeight = 0f;

    [SerializeField]
    [Min(0.1f)]
    private float tileSize = 10f;

    [Header("References")]
    [SerializeField]
    private Transform player;

    [SerializeField]
    private GameObject tilePrefab;

    [Header("Gizmos")]
    [SerializeField]
    private bool showRadius = true;

    [SerializeField]
    private bool showGrid = true;

    [Header("Debug")]
    [SerializeField]
    private int tilesLoaded;

    private readonly Dictionary<Vector2Int, GameObject> loadedTiles = new();

    private Vector2Int currentPlayerTile;

    /// <summary>
    /// Number of loaded tiles.
    /// </summary>
    public int TilesLoaded => loadedTiles.Count;

    private void Start()
    {
        Initialize();
    }

    /// <summary>
    /// Initializes the generator.
    /// </summary>
    public void Initialize()
    {
        if (player == null)
        {
            Debug.LogError("OceanGenerator: Player reference missing.");
            enabled = false;
            return;
        }

        if (tilePrefab == null)
        {
            Debug.LogError("OceanGenerator: Tile Prefab reference missing.");
            enabled = false;
            return;
        }

        currentPlayerTile = WorldToTile(player.position);

        GenerateTiles();

        Debug.Log($"Ocean initialized. Spawned {loadedTiles.Count} tiles.");
    }

    private void Update()
    {
        Vector2Int newTile = WorldToTile(player.position);

        if (newTile == currentPlayerTile)
            return;

        currentPlayerTile = newTile;

        GenerateTiles();
        RemoveDistantTiles();
    }

    /// <summary>
    /// Converts world position into tile coordinates.
    /// </summary>
    private Vector2Int WorldToTile(Vector3 worldPosition)
    {
        return new Vector2Int(
            Mathf.RoundToInt(worldPosition.x / tileSize),
            Mathf.RoundToInt(worldPosition.z / tileSize));
    }

    /// <summary>
    /// Generates all required tiles.
    /// </summary>
    private void GenerateTiles()
    {
        for (int x = -oceanRadius; x <= oceanRadius; x++)
        {
            for (int z = -oceanRadius; z <= oceanRadius; z++)
            {
                float distance = Mathf.Sqrt((x * x) + (z * z));

                if (distance > oceanRadius)
                    continue;

                Vector2Int coord = new Vector2Int(
                    currentPlayerTile.x + x,
                    currentPlayerTile.y + z);

                if (loadedTiles.ContainsKey(coord))
                    continue;

                SpawnTile(coord);
            }
        }

        tilesLoaded = loadedTiles.Count;
    }

    /// <summary>
    /// Removes tiles outside radius.
    /// </summary>
    private void RemoveDistantTiles()
    {
        List<Vector2Int> toRemove = new();

        foreach (var pair in loadedTiles)
        {
            Vector2Int coord = pair.Key;

            int dx = coord.x - currentPlayerTile.x;
            int dz = coord.y - currentPlayerTile.y;

            float distance = Mathf.Sqrt(
                (dx * dx) +
                (dz * dz));

            if (distance > oceanRadius)
            {
                toRemove.Add(coord);
            }
        }

        foreach (Vector2Int coord in toRemove)
        {
            Destroy(loadedTiles[coord]);
            loadedTiles.Remove(coord);
        }

        tilesLoaded = loadedTiles.Count;
    }

    /// <summary>
    /// Spawns a tile.
    /// </summary>
    private void SpawnTile(Vector2Int coord)
    {
        Vector3 position = new Vector3(
            coord.x * tileSize,
            oceanHeight,
            coord.y * tileSize);

        GameObject tile = Instantiate(
            tilePrefab,
            position,
            Quaternion.identity,
            transform);

        loadedTiles.Add(coord, tile);
    }

    /// <summary>
    /// Draws generation gizmos.
    /// </summary>
    private void OnDrawGizmosSelected()
    {
        if (player == null)
            return;

        Vector3 center = new Vector3(
            player.position.x,
            oceanHeight,
            player.position.z);

        Gizmos.color = Color.blue;

        if (showRadius)
        {
            DrawCircle(
                center,
                oceanRadius * tileSize,
                64);
        }

        if (!showGrid)
            return;

        Vector2Int playerTile = WorldToTile(player.position);

        for (int x = -oceanRadius; x <= oceanRadius; x++)
        {
            for (int z = -oceanRadius; z <= oceanRadius; z++)
            {
                float distance = Mathf.Sqrt((x * x) + (z * z));

                if (distance > oceanRadius)
                    continue;

                Vector3 tilePosition = new Vector3(
                    (playerTile.x + x) * tileSize,
                    oceanHeight,
                    (playerTile.y + z) * tileSize);

                Gizmos.DrawWireCube(
                    tilePosition,
                    new Vector3(tileSize, 0.1f, tileSize));
            }
        }
    }

    private void DrawCircle(
    Vector3 center,
    float radius,
    int segments)
    {
        float angleStep = 360f / segments;

        Vector3 previousPoint = center + new Vector3(radius, 0f, 0f);

        for (int i = 1; i <= segments; i++)
        {
            float angle = angleStep * i * Mathf.Deg2Rad;

            Vector3 nextPoint = center + new Vector3(
                Mathf.Cos(angle) * radius,
                0f,
                Mathf.Sin(angle) * radius);

            Gizmos.DrawLine(previousPoint, nextPoint);

            previousPoint = nextPoint;
        }
    }
}