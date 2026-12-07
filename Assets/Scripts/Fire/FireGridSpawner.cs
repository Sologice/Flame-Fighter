using System.Collections.Generic;
using UnityEngine;
using FlameFighter.Fire;

public class FireGridSpawner : MonoBehaviour
{
    [Header("Grid & Terrain Configuration")]
    [SerializeField] private Terrain targetTerrain;
    [SerializeField] private int gridWidth = 10;
    [SerializeField] private int gridHeight = 10;
    [SerializeField] private float tileSize = 1f;
    [SerializeField] private float tileColliderHeight = 0.5f;
    [SerializeField] private float fallbackYOffset = 0f;
    [SerializeField] private bool centerGrid = true;
    [SerializeField] private string tileLayerName = "Tile";
    [SerializeField] private string burnedTileLayerName = "TileBurned";

    [Header("Spawner & Spread Settings")]
    [SerializeField] private int initialBurnCount = 5;
    [SerializeField] private float checkInterval = 5f;
    [SerializeField] private int newFireSpawnCount = 1;

    [Tooltip("Peluang setiap petak yang terbakar menyebarkan api ke tetangganya tiap interval (0 - 1).")]
    [Range(0f, 1f)]
    [SerializeField] private float spreadChancePerTile = 0.5f;
    [Tooltip("Jika true, menyebar ke 8 arah (termasuk diagonal). Jika false, hanya 4 arah (atas, bawah, kiri, kanan).")]
    [SerializeField] private bool spreadDiagonally = false;
    [Tooltip("Maksimal tetangga baru yang terbakar per sumber api dalam 1x pengecekan.")]
    [SerializeField] private int maxSpreadNeighborsPerTile = 1;

    [Header("L4D2 Stress Director Settings")]
    [SerializeField] private float maxStressLevel = 100f;
    [SerializeField] private float resumeStressThreshold = 50f;
    [SerializeField] private float stressIncreasePerBurningTilePerSec = 1.5f;
    [SerializeField] private float stressDecreaseOnExtinguish = 10f;
    [SerializeField] private float stressDecayPerSecWhenPaused = 4f;

    [Header("Runtime Status (Read-Only)")]
    [SerializeField] private float currentStressLevel = 0f;
    [SerializeField] private bool isSpawnerActive = true;
    [SerializeField] private int activeBurningCount = 0;

    private GameObject[,] tiles;
    private Flammable[,] flammables;

    private float intervalTimer;
    private int cachedTileLayer = -1;
    private int cachedBurnedTileLayer = -1;

    private static readonly Vector2Int[] CardinalDirections =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    private static readonly Vector2Int[] AllDirections =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right,
        new Vector2Int(1, 1),
        new Vector2Int(1, -1),
        new Vector2Int(-1, 1),
        new Vector2Int(-1, -1)
    };

    public float CurrentStressLevel => currentStressLevel;
    public float MaxStressLevel => maxStressLevel;
    public bool IsSpawnerActive => isSpawnerActive;
    public int ActiveBurningCount => activeBurningCount;

    private void Start()
    {
        if (targetTerrain == null)
        {
            targetTerrain = Terrain.activeTerrain;
        }

        GenerateGrid();
        SpawnInitialFires();
    }

    private void Update()
    {
        UpdateStressDirector();

        if (!isSpawnerActive) return;

        intervalTimer += Time.deltaTime;
        if (intervalTimer >= checkInterval)
        {
            intervalTimer = 0f;
            ExecuteFiveSecondTick();
        }
    }

    #region Procedural Grid Generation

    public void GenerateGrid()
    {
        ClearExistingGrid();

        tiles = new GameObject[gridWidth, gridHeight];
        flammables = new Flammable[gridWidth, gridHeight];

        cachedTileLayer = LayerMask.NameToLayer(tileLayerName);
        cachedBurnedTileLayer = LayerMask.NameToLayer(burnedTileLayerName);
        Vector3 boundsOffset = centerGrid
            ? new Vector3((gridWidth * tileSize) * 0.5f, 0f, (gridHeight * tileSize) * 0.5f)
            : Vector3.zero;

        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                tiles[x, y] = GenerateSingleTile(x, y, boundsOffset);
            }
        }
    }

    private GameObject GenerateSingleTile(int x, int y, Vector3 boundsOffset)
    {
        GameObject tileObject = new GameObject($"Tile_X:{x}_Y:{y}");
        tileObject.transform.SetParent(transform, false);

        float localCenterX = (x + 0.5f) * tileSize - boundsOffset.x;
        float localCenterZ = (y + 0.5f) * tileSize - boundsOffset.z;
        Vector3 worldCenter = transform.TransformPoint(new Vector3(localCenterX, fallbackYOffset, localCenterZ));

        float terrainHeight = fallbackYOffset;
        if (targetTerrain != null)
        {
            terrainHeight = targetTerrain.SampleHeight(worldCenter) + targetTerrain.transform.position.y;
        }

        tileObject.transform.position = new Vector3(worldCenter.x, terrainHeight, worldCenter.z);

        if (cachedTileLayer >= 0)
        {
            tileObject.layer = cachedTileLayer;
        }

        BoxCollider boxCollider = tileObject.AddComponent<BoxCollider>();
        boxCollider.size = new Vector3(tileSize, tileColliderHeight, tileSize);
        boxCollider.center = Vector3.zero;

        return tileObject;
    }

    private void ClearExistingGrid()
    {
        if (tiles == null) return;

        for (int x = 0; x < tiles.GetLength(0); x++)
        {
            for (int y = 0; y < tiles.GetLength(1); y++)
            {
                if (tiles[x, y] != null)
                {
                    Destroy(tiles[x, y]);
                }
            }
        }

        activeBurningCount = 0;
    }

    #endregion

    #region L4D2 Stress Director Logic

    private void UpdateStressDirector()
    {
        activeBurningCount = CountBurningTiles();

        if (isSpawnerActive)
        {
            if (activeBurningCount > 0)
            {
                currentStressLevel += activeBurningCount * stressIncreasePerBurningTilePerSec * Time.deltaTime;
                currentStressLevel = Mathf.Clamp(currentStressLevel, 0f, maxStressLevel);
            }

            if (currentStressLevel >= maxStressLevel)
            {
                isSpawnerActive = false;
                intervalTimer = 0f;
            }
        }
        else
        {
            currentStressLevel -= stressDecayPerSecWhenPaused * Time.deltaTime;
            currentStressLevel = Mathf.Clamp(currentStressLevel, 0f, maxStressLevel);

            if (currentStressLevel <= resumeStressThreshold)
            {
                isSpawnerActive = true;
                intervalTimer = 0f;
            }
        }
    }

    #endregion

    #region Fire Spawning & Spreading

    private void SpawnInitialFires()
    {
        List<Vector2Int> validTiles = GetAllValidTiles();
        int countToSpawn = Mathf.Min(initialBurnCount, validTiles.Count);

        for (int i = 0; i < countToSpawn; i++)
        {
            int randomIndex = Random.Range(0, validTiles.Count);
            Vector2Int chosen = validTiles[randomIndex];
            validTiles.RemoveAt(randomIndex);

            IgniteTile(chosen.x, chosen.y);
        }
    }

    private void ExecuteFiveSecondTick()
    {
        List<Vector2Int> currentBurningTiles = GetCurrentlyBurningTiles();

        if (currentBurningTiles.Count > 0)
        {
            SpreadFireFromTiles(currentBurningTiles);
        }

        if (CountBurningTiles() == 0)
        {
            SpawnRandomNewFires(newFireSpawnCount);
        }
    }

    private void SpreadFireFromTiles(List<Vector2Int> burningSources)
    {
        Vector2Int[] directions = spreadDiagonally ? AllDirections : CardinalDirections;

        foreach (Vector2Int source in burningSources)
        {
            if (flammables[source.x, source.y] == null || !flammables[source.x, source.y].IsBurning)
                continue;

            if (Random.value > spreadChancePerTile)
                continue;

            List<Vector2Int> validNeighbors = new List<Vector2Int>();
            foreach (Vector2Int dir in directions)
            {
                int nx = source.x + dir.x;
                int ny = source.y + dir.y;

                if (IsInsideGrid(nx, ny) && IsTileValidToIgnite(nx, ny))
                {
                    validNeighbors.Add(new Vector2Int(nx, ny));
                }
            }

            if (validNeighbors.Count == 0) continue;

            int spreadCount = Mathf.Min(maxSpreadNeighborsPerTile, validNeighbors.Count);
            for (int i = 0; i < spreadCount; i++)
            {
                int randIdx = Random.Range(0, validNeighbors.Count);
                Vector2Int target = validNeighbors[randIdx];
                validNeighbors.RemoveAt(randIdx);

                IgniteTile(target.x, target.y);
            }
        }
    }

    private void SpawnRandomNewFires(int count)
    {
        List<Vector2Int> validTiles = GetAllValidTiles();
        int spawnAmount = Mathf.Min(count, validTiles.Count);

        for (int i = 0; i < spawnAmount; i++)
        {
            int randIdx = Random.Range(0, validTiles.Count);
            Vector2Int chosen = validTiles[randIdx];
            validTiles.RemoveAt(randIdx);

            IgniteTile(chosen.x, chosen.y);
        }
    }

    public bool IgniteTile(int x, int y)
    {
        if (!IsInsideGrid(x, y) || !IsTileValidToIgnite(x, y))
            return false;

        Flammable flammable = flammables[x, y];

        if (flammable == null)
        {
            flammable = tiles[x, y].AddComponent<Flammable>();
            flammable.Initialize(BurnState.Unlit);
            flammables[x, y] = flammable;

            int tileX = x;
            int tileY = y;
            flammable.OnIgnited += _ => HandleTileIgnited(tileX, tileY);
            flammable.OnExtinguished += _ => HandleTileExtinguished(tileX, tileY);
            flammable.OnBurnedOut += _ => HandleTileBurnedOut(tileX, tileY);
        }

        return flammable.Ignite();
    }

    #endregion

    #region Event Handlers & Helpers

    private void HandleTileIgnited(int x, int y)
    {
        if (cachedBurnedTileLayer >= 0)
        {
            tiles[x, y].layer = cachedBurnedTileLayer;
        }

        Vector3 tileCenter = tiles[x, y].transform.position;
        if (FireVFXManager.Instance != null)
        {
            FireVFXManager.Instance.PlayIgniteVFX(new Vector2Int(x, y), tileCenter, tileSize, tiles[x, y].transform);
        }

        activeBurningCount = CountBurningTiles();
    }

    private void HandleTileExtinguished(int x, int y)
    {
        if (cachedTileLayer >= 0)
        {
            tiles[x, y].layer = cachedTileLayer;
        }

        currentStressLevel = Mathf.Max(0f, currentStressLevel - stressDecreaseOnExtinguish);

        Vector3 tileCenter = tiles[x, y].transform.position;
        if (FireVFXManager.Instance != null)
        {
            FireVFXManager.Instance.PlayExtinguishedVFX(new Vector2Int(x, y), tileCenter, tiles[x, y].transform);
        }

        activeBurningCount = CountBurningTiles();
    }

    private void HandleTileBurnedOut(int x, int y)
    {
        if (cachedTileLayer >= 0)
        {
            tiles[x, y].layer = cachedTileLayer;
        }

        Vector3 tileCenter = tiles[x, y].transform.position;
        if (FireVFXManager.Instance != null)
        {
            FireVFXManager.Instance.PlayBurnedOutVFX(new Vector2Int(x, y), tileCenter, tiles[x, y].transform);
        }

        activeBurningCount = CountBurningTiles();
    }

    public bool IsTileValidToIgnite(int x, int y)
    {
        if (!IsInsideGrid(x, y)) return false;

        Flammable flammable = flammables[x, y];
        if (flammable == null) return true;

        return flammable.CanIgnite;
    }

    private List<Vector2Int> GetAllValidTiles()
    {
        List<Vector2Int> valid = new List<Vector2Int>();
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                if (IsTileValidToIgnite(x, y))
                {
                    valid.Add(new Vector2Int(x, y));
                }
            }
        }
        return valid;
    }

    private List<Vector2Int> GetCurrentlyBurningTiles()
    {
        List<Vector2Int> burning = new List<Vector2Int>();
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                if (flammables[x, y] != null && flammables[x, y].IsBurning)
                {
                    burning.Add(new Vector2Int(x, y));
                }
            }
        }
        return burning;
    }

    private int CountBurningTiles()
    {
        int count = 0;
        if (flammables == null) return 0;

        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                if (flammables[x, y] != null && flammables[x, y].IsBurning)
                {
                    count++;
                }
            }
        }
        return count;
    }

    private bool IsInsideGrid(int x, int y)
    {
        return x >= 0 && x < gridWidth && y >= 0 && y < gridHeight;
    }

    #endregion
}