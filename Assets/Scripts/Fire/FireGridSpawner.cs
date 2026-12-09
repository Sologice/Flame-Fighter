using System.Collections.Generic;
using UnityEngine;
using FlameFighter.Fire;

public class FireGridSpawner : MonoBehaviour
{
    private struct TileCellData
    {
        public Vector3 worldPosition;
        public BurnState state;
        public float cooldownRemaining;
        public GameObject activeTileObject;
    }

    [Header("Grid & Terrain Configuration")]
    [SerializeField] private Terrain targetTerrain;
    [SerializeField] private int gridWidth = 100;
    [SerializeField] private int gridHeight = 100;
    [SerializeField] private float tileSize = 1f;
    [SerializeField] private float tileColliderHeight = 0.5f;
    [SerializeField] private float fallbackYOffset = 0f;
    [SerializeField] private bool centerGrid = true;
    [SerializeField] private string tileLayerName = "Tile";
    [SerializeField] private string burnedTileLayerName = "TileBurned";

    [Header("Object Pooling Settings")]
    [Tooltip("Jumlah awal GameObject tile yang disiapkan di pool (sesuaikan dengan initialBurnCount).")]
    [SerializeField] private int initialPoolSize = 150;
    [Tooltip("Durasi basah sebelum petak yang dipadamkan bisa terbakar kembali.")]
    [SerializeField] private float reignitionCooldown = 6f;

    [Header("Spawner & Spread Settings")]
    [SerializeField] private int initialBurnCount = 100;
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

    // Grid data murni (tanpa GameObject untuk petak yang tidak terbakar)
    private TileCellData[,] gridData;

    // Object Pool untuk petak yang sedang terbakar
    private readonly Queue<GameObject> tilePool = new Queue<GameObject>();
    private readonly Dictionary<Flammable, Vector2Int> flammableToCoord = new Dictionary<Flammable, Vector2Int>();
    private readonly Dictionary<GameObject, Flammable> objectToFlammable = new Dictionary<GameObject, Flammable>();
    private readonly Dictionary<GameObject, BoxCollider> objectToCollider = new Dictionary<GameObject, BoxCollider>();

    // Struktur data O(1) untuk tracking state tanpa scan 100x100
    private readonly HashSet<Vector2Int> activeBurningCoords = new HashSet<Vector2Int>();
    private readonly List<Vector2Int> coolingDownCoords = new List<Vector2Int>();
    private readonly List<Vector2Int> validIgnitableCoords = new List<Vector2Int>();
    private readonly Dictionary<Vector2Int, int> validCoordIndexMap = new Dictionary<Vector2Int, int>();
    private readonly List<Vector2Int> tickSnapshotBuffer = new List<Vector2Int>();

    private float intervalTimer;
    private int cachedTileLayer = -1;
    private int cachedBurnedTileLayer = -1;
    private Vector3 defaultTileColliderSize;
    private int totalCreatedPoolObjects = 0;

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
    public int ActiveBurningCount => activeBurningCoords.Count;

    private void Start()
    {
        if (targetTerrain == null)
        {
            targetTerrain = Terrain.activeTerrain;
        }

        InitializeGridData();
        PrewarmPool(Mathf.Max(initialPoolSize, initialBurnCount));
        SpawnInitialFires();
    }

    private void Update()
    {
        UpdateCooldowns();
        UpdateStressDirector();

        if (!isSpawnerActive) return;

        intervalTimer += Time.deltaTime;
        if (intervalTimer >= checkInterval)
        {
            intervalTimer = 0f;
            ExecuteFiveSecondTick();
        }
    }

    #region Data Grid & Object Pool Setup

    public void InitializeGridData()
    {
        // Kembalikan semua tile aktif jika grid di-generate ulang
        if (gridData != null)
        {
            tickSnapshotBuffer.Clear();
            foreach (Vector2Int coord in activeBurningCoords)
            {
                tickSnapshotBuffer.Add(coord);
            }
            for (int i = 0; i < tickSnapshotBuffer.Count; i++)
            {
                Vector2Int c = tickSnapshotBuffer[i];
                ReturnTileToPool(gridData[c.x, c.y].activeTileObject);
            }
        }

        activeBurningCoords.Clear();
        coolingDownCoords.Clear();
        validIgnitableCoords.Clear();
        validCoordIndexMap.Clear();

        gridData = new TileCellData[gridWidth, gridHeight];
        cachedTileLayer = LayerMask.NameToLayer(tileLayerName);
        cachedBurnedTileLayer = LayerMask.NameToLayer(burnedTileLayerName);
        defaultTileColliderSize = new Vector3(tileSize, tileColliderHeight, tileSize);

        Vector3 boundsOffset = centerGrid
            ? new Vector3((gridWidth * tileSize) * 0.5f, 0f, (gridHeight * tileSize) * 0.5f)
            : Vector3.zero;

        bool hasTerrain = targetTerrain != null;
        float terrainBaseY = hasTerrain ? targetTerrain.transform.position.y : 0f;

        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                float localCenterX = (x + 0.5f) * tileSize - boundsOffset.x;
                float localCenterZ = (y + 0.5f) * tileSize - boundsOffset.z;
                Vector3 worldCenter = transform.TransformPoint(new Vector3(localCenterX, fallbackYOffset, localCenterZ));

                float terrainHeight = hasTerrain
                    ? targetTerrain.SampleHeight(worldCenter) + terrainBaseY
                    : fallbackYOffset;

                worldCenter.y = terrainHeight;

                gridData[x, y] = new TileCellData
                {
                    worldPosition = worldCenter,
                    state = BurnState.Unlit,
                    cooldownRemaining = 0f,
                    activeTileObject = null
                };

                AddValidCoord(new Vector2Int(x, y));
            }
        }

        activeBurningCount = 0;
    }

    private void PrewarmPool(int count)
    {
        while (totalCreatedPoolObjects < count)
        {
            GameObject pooledObj = CreateNewPooledTileObject();
            pooledObj.SetActive(false);
            tilePool.Enqueue(pooledObj);
        }
    }

    private GameObject CreateNewPooledTileObject()
    {
        totalCreatedPoolObjects++;
        GameObject obj = new GameObject($"PooledFireTile_{totalCreatedPoolObjects}");
        obj.transform.SetParent(transform, false);

        if (cachedTileLayer >= 0)
        {
            obj.layer = cachedTileLayer;
        }

        BoxCollider box = obj.AddComponent<BoxCollider>();
        box.size = defaultTileColliderSize;
        box.center = Vector3.zero;

        Flammable flammable = obj.AddComponent<Flammable>();
        flammable.Initialize(BurnState.Unlit);

        // Subscribe event sekali saja seumur hidup object pool (Zero GC allocation)
        flammable.OnExtinguished += HandlePooledTileExtinguished;
        flammable.OnBurnedOut += HandlePooledTileBurnedOut;

        objectToFlammable[obj] = flammable;
        objectToCollider[obj] = box;

        return obj;
    }

    private GameObject GetTileFromPool(Vector2Int coord, Vector3 worldPos)
    {
        GameObject obj = tilePool.Count > 0 ? tilePool.Dequeue() : CreateNewPooledTileObject();

        obj.name = $"ActiveTile_X:{coord.x}_Y:{coord.y}";
        obj.transform.position = worldPos;

        if (cachedBurnedTileLayer >= 0)
        {
            obj.layer = cachedBurnedTileLayer;
        }

        if (objectToCollider.TryGetValue(obj, out BoxCollider box))
        {
            box.center = Vector3.zero;
            box.size = defaultTileColliderSize;
        }

        obj.SetActive(true);
        return obj;
    }

    private void ReturnTileToPool(GameObject obj)
    {
        if (obj == null) return;

        if (objectToFlammable.TryGetValue(obj, out Flammable flammable))
        {
            flammableToCoord.Remove(flammable);
        }

        if (objectToCollider.TryGetValue(obj, out BoxCollider box))
        {
            box.center = Vector3.zero;
            box.size = defaultTileColliderSize;
        }

        if (cachedTileLayer >= 0)
        {
            obj.layer = cachedTileLayer;
        }

        obj.SetActive(false);
        tilePool.Enqueue(obj);
    }

    #endregion

    #region O(1) Cooldown & Stress Director

    private void UpdateCooldowns()
    {
        if (coolingDownCoords.Count == 0) return;

        float dt = Time.deltaTime;
        for (int i = coolingDownCoords.Count - 1; i >= 0; i--)
        {
            Vector2Int coord = coolingDownCoords[i];
            gridData[coord.x, coord.y].cooldownRemaining -= dt;

            if (gridData[coord.x, coord.y].cooldownRemaining <= 0f)
            {
                gridData[coord.x, coord.y].cooldownRemaining = 0f;
                gridData[coord.x, coord.y].state = BurnState.Unlit;

                // Swap-back remove dari coolingDownCoords
                int lastIdx = coolingDownCoords.Count - 1;
                coolingDownCoords[i] = coolingDownCoords[lastIdx];
                coolingDownCoords.RemoveAt(lastIdx);

                // Petak kembali valid untuk dibakar
                AddValidCoord(coord);
            }
        }
    }

    private void UpdateStressDirector()
    {
        activeBurningCount = activeBurningCoords.Count;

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
        SpawnRandomNewFires(initialBurnCount);
    }

    private void ExecuteFiveSecondTick()
    {
        if (activeBurningCoords.Count > 0)
        {
            SpreadFireFromActiveTiles();
        }

        // Syarat utama memunculkan api baru: tidak ada api yang menyala di grid manapun saat itu
        if (activeBurningCoords.Count == 0)
        {
            SpawnRandomNewFires(newFireSpawnCount);
        }
    }

    private void SpreadFireFromActiveTiles()
    {
        // Salin ke buffer agar api yang baru menyebar tidak ikut menyebar di tick yang sama
        tickSnapshotBuffer.Clear();
        foreach (Vector2Int coord in activeBurningCoords)
        {
            tickSnapshotBuffer.Add(coord);
        }

        Vector2Int[] directions = spreadDiagonally ? AllDirections : CardinalDirections;

        for (int i = 0; i < tickSnapshotBuffer.Count; i++)
        {
            Vector2Int source = tickSnapshotBuffer[i];
            if (gridData[source.x, source.y].state != BurnState.Burning)
                continue;

            if (Random.value > spreadChancePerTile)
                continue;

            // Pilih acak hingga maxSpreadNeighborsPerTile tanpa alokasi List baru
            int validFound = 0;
            Vector2Int chosenNeighbor = Vector2Int.zero;

            for (int d = 0; d < directions.Length; d++)
            {
                int nx = source.x + directions[d].x;
                int ny = source.y + directions[d].y;

                if (IsTileValidToIgnite(nx, ny))
                {
                    validFound++;
                    // Reservoir sampling agar pemilihan tetangga merata tanpa alokasi memori
                    if (Random.Range(0, validFound) == 0)
                    {
                        chosenNeighbor = new Vector2Int(nx, ny);
                    }
                }
            }

            if (validFound > 0)
            {
                IgniteTile(chosenNeighbor.x, chosenNeighbor.y);

                // Jika maxSpreadNeighborsPerTile > 1, lakukan iterasi tambahan jika diperlukan
                if (maxSpreadNeighborsPerTile > 1)
                {
                    int extraSpreads = 1;
                    for (int d = 0; d < directions.Length && extraSpreads < maxSpreadNeighborsPerTile; d++)
                    {
                        int nx = source.x + directions[d].x;
                        int ny = source.y + directions[d].y;
                        if (IsTileValidToIgnite(nx, ny))
                        {
                            IgniteTile(nx, ny);
                            extraSpreads++;
                        }
                    }
                }
            }
        }
    }

    private void SpawnRandomNewFires(int count)
    {
        int spawnAmount = Mathf.Min(count, validIgnitableCoords.Count);

        for (int i = 0; i < spawnAmount; i++)
        {
            if (validIgnitableCoords.Count == 0) break;

            int randIdx = Random.Range(0, validIgnitableCoords.Count);
            Vector2Int chosen = validIgnitableCoords[randIdx];
            IgniteTile(chosen.x, chosen.y);
        }
    }

    public bool IgniteTile(int x, int y)
    {
        if (!IsTileValidToIgnite(x, y))
            return false;

        Vector2Int coord = new Vector2Int(x, y);
        Vector3 tileWorldPos = gridData[x, y].worldPosition;

        // Ambil tile object dari pool
        GameObject tileObj = GetTileFromPool(coord, tileWorldPos);
        Flammable flammable = objectToFlammable[tileObj];

        flammableToCoord[flammable] = coord;
        gridData[x, y].state = BurnState.Burning;
        gridData[x, y].activeTileObject = tileObj;

        RemoveValidCoord(coord);
        activeBurningCoords.Add(coord);
        activeBurningCount = activeBurningCoords.Count;

        // Reset status Flammable ke Unlit lalu nyalakan
        flammable.Initialize(BurnState.Unlit);
        flammable.Ignite();

        if (FireVFXManager.Instance != null)
        {
            FireVFXManager.Instance.PlayIgniteVFX(coord, tileWorldPos, tileSize, tileObj.transform);
        }

        return true;
    }

    #endregion

    #region Pooled Event Handlers & O(1) Index Helpers

    private void HandlePooledTileExtinguished(Flammable flammable)
    {
        if (!flammableToCoord.TryGetValue(flammable, out Vector2Int coord))
            return;

        GameObject tileObj = gridData[coord.x, coord.y].activeTileObject;
        Vector3 tileWorldPos = gridData[coord.x, coord.y].worldPosition;

        activeBurningCoords.Remove(coord);
        activeBurningCount = activeBurningCoords.Count;
        currentStressLevel = Mathf.Max(0f, currentStressLevel - stressDecreaseOnExtinguish);

        gridData[coord.x, coord.y].state = BurnState.Extinguished;
        gridData[coord.x, coord.y].cooldownRemaining = reignitionCooldown;
        gridData[coord.x, coord.y].activeTileObject = null;
        coolingDownCoords.Add(coord);

        if (FireVFXManager.Instance != null)
        {
            FireVFXManager.Instance.PlayExtinguishedVFX(coord, tileWorldPos, tileObj != null ? tileObj.transform : null);
        }

        ReturnTileToPool(tileObj);
    }

    private void HandlePooledTileBurnedOut(Flammable flammable)
    {
        if (!flammableToCoord.TryGetValue(flammable, out Vector2Int coord))
            return;

        GameObject tileObj = gridData[coord.x, coord.y].activeTileObject;
        Vector3 tileWorldPos = gridData[coord.x, coord.y].worldPosition;

        activeBurningCoords.Remove(coord);
        activeBurningCount = activeBurningCoords.Count;

        // Permanen BurnedOut: tidak dimasukkan kembali ke validIgnitableCoords
        gridData[coord.x, coord.y].state = BurnState.BurnedOut;
        gridData[coord.x, coord.y].activeTileObject = null;

        if (FireVFXManager.Instance != null)
        {
            FireVFXManager.Instance.PlayBurnedOutVFX(coord, tileWorldPos, tileObj != null ? tileObj.transform : null);
        }

        ReturnTileToPool(tileObj);
    }

    private void AddValidCoord(Vector2Int coord)
    {
        if (validCoordIndexMap.ContainsKey(coord)) return;

        validCoordIndexMap[coord] = validIgnitableCoords.Count;
        validIgnitableCoords.Add(coord);
    }

    private void RemoveValidCoord(Vector2Int coord)
    {
        if (!validCoordIndexMap.TryGetValue(coord, out int index)) return;

        int lastIdx = validIgnitableCoords.Count - 1;
        Vector2Int lastCoord = validIgnitableCoords[lastIdx];

        validIgnitableCoords[index] = lastCoord;
        validCoordIndexMap[lastCoord] = index;

        validIgnitableCoords.RemoveAt(lastIdx);
        validCoordIndexMap.Remove(coord);
    }

    public bool IsTileValidToIgnite(int x, int y)
    {
        if (x < 0 || x >= gridWidth || y < 0 || y >= gridHeight)
            return false;

        return gridData[x, y].state == BurnState.Unlit;
    }

    #endregion
}