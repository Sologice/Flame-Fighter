using System.Collections.Generic;
using UnityEngine;

namespace FlameFighter.Fire
{
    public class FireVFXManager : MonoBehaviour
    {
        public static FireVFXManager Instance { get; private set; }

        private struct DetectedTreeInfo
        {
            public int treeInstanceId;
            public Vector3 fireCenterWorldPos;
            public float scaleY;
            public Bounds treeWorldBounds;
        }

        [Header("Tree Detection Settings")]
        [Tooltip("Pilih Layer yang digunakan oleh prefab pohon (misal: Tree).")]
        [SerializeField] private LayerMask treeLayerMask;
        [Tooltip("Tinggi area deteksi collider pohon di atas permukaan grid.")]
        [SerializeField] private float treeDetectionHeight = 4f;
        [Tooltip("Radius toleransi agar pohon yang berdiri di perbatasan 2 grid tetap terdeteksi.")]
        [SerializeField] private float treeOverlapRadius = 1.0f;

        [Header("Fire Position & Scale on Tree")]
        [Tooltip("Ketinggian dasar tengah pohon saat skala pohon = 1. Akan otomatis dikalikan skala Y pohon.")]
        [SerializeField] private float baseTreeFireYOffset = 1.5f;
        [Tooltip("Jika true, menggunakan titik tengah vertikal Collider pohon secara otomatis (mengabaikan Base Tree Fire Y Offset).")]
        [SerializeField] private bool useColliderCenterY = false;
        [Tooltip("Pengali ukuran khusus untuk VFX_Fire_Flame yang muncul di pohon (default 2 = 2x lebih besar).")]
        [SerializeField] private float treeFlameScaleMultiplier = 2f;
        [Tooltip("Jika true, skala VFX api ikut menyesuaikan ukuran acak pohon.")]
        [SerializeField] private bool scaleVfxWithTree = true;
        [Tooltip("Offset tambahan sumbu Y saat VFX muncul di tanah kosong tanpa pohon.")]
        [SerializeField] private float groundFireYOffset = 0.02f;

        [Header("Core Fire Prefabs")]
        [SerializeField] private GameObject vfxFireFlame;
        [SerializeField] private GameObject vfxFireFlareUp;
        [SerializeField] private GameObject vfxFireGrassSmall;
        [SerializeField] private GameObject vfxFireEmbers;

        [Header("Ambient & Aftermath Prefabs")]
        [SerializeField] private GameObject vfxAmbientForestSmoke;
        [SerializeField] private GameObject vfxAmbientEmbersWind;
        [Tooltip("Opsional: VFX uap/asap singkat saat api dipadamkan air.")]
        [SerializeField] private GameObject vfxFireSteam;

        [Header("Empty Ground & Duration Settings")]
        [Tooltip("Jika true, VFX_Fire_Flame tetap muncul di tengah tanah meski tidak ada pohon (bersama GrassSmall).")]
        [SerializeField] private bool spawnFlameOnEmptyGround = true;
        [Tooltip("Skala VFX_Fire_Flame jika muncul di tanah kosong (tanpa pohon).")]
        [SerializeField] private float groundFlameScale = 0.65f;
        [Tooltip("Durasi VFX_Fire_FlareUp saat api pertama menyala.")]
        [SerializeField] private float flareUpDuration = 2.5f;
        [Tooltip("Durasi singkat VFX_Fire_Embers saat petak mati (Extinguished / BurnedOut).")]
        [SerializeField] private float residualEmbersDuration = 3.5f;

        [Header("Dynamic Grid Collider Settings")]
        [Tooltip("Jika true, BoxCollider grid akan membesar mengikuti ukuran pohon saat terbakar.")]
        [SerializeField] private bool resizeGridColliderToTree = true;
        [Tooltip("Pengali ukuran collider terhadap ukuran pohon (misal 1.1 = 10% lebih lebar agar mudah disiram).")]
        [SerializeField] private float treeColliderPaddingMultiplier = 1.1f;

        // VFX loop untuk petak tanah tanpa pohon
        private readonly Dictionary<Vector2Int, List<GameObject>> activeGroundLoops = new Dictionary<Vector2Int, List<GameObject>>();

        // VFX loop untuk masing-masing pohon berdasarkan InstanceID (mencegah VFX ganda jika menyentuh 2 grid)
        private readonly Dictionary<int, List<GameObject>> activeTreeLoops = new Dictionary<int, List<GameObject>>();

        // Cache hasil deteksi pohon statis per koordinat grid
        private readonly Dictionary<Vector2Int, List<DetectedTreeInfo>> cachedTreesOnTile = new Dictionary<Vector2Int, List<DetectedTreeInfo>>();

        // Menyimpan daftar pohon yang terbakar pada tiap petak (untuk event Extinguished & BurnedOut)
        private readonly Dictionary<Vector2Int, List<DetectedTreeInfo>> tileBurningTrees = new Dictionary<Vector2Int, List<DetectedTreeInfo>>();

        // Menyimpan ukuran asli BoxCollider tiap petak sebelum di-resize
        private readonly Dictionary<Transform, Vector3> originalColliderSizes = new Dictionary<Transform, Vector3>();

        private GameObject globalEmbersWindInstance;
        private int totalBurningTiles = 0;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        /// <summary>
        /// Dipanggil saat grid pertama kali terbakar (Ignited).
        /// </summary>
        public void PlayIgniteVFX(Vector2Int gridPos, Vector3 tileCenterWorld, float tileSize, Transform parentTile)
        {
            ClearTileGroundVFX(gridPos);

            totalBurningTiles++;
            UpdateGlobalWindEmbers(tileCenterWorld);

            List<DetectedTreeInfo> trees = DetectTreesOnTile(gridPos, tileCenterWorld, tileSize);
            tileBurningTrees[gridPos] = trees;

            if (trees.Count > 0)
            {
                if (resizeGridColliderToTree && parentTile != null)
                {
                    ResizeTileColliderToTrees(parentTile, trees);
                }

                for (int i = 0; i < trees.Count; i++)
                {
                    DetectedTreeInfo tree = trees[i];

                    // Lewati jika pohon ini sudah terbakar karena petak sebelahnya terbakar lebih dulu
                    if (activeTreeLoops.ContainsKey(tree.treeInstanceId))
                        continue;

                    float baseTreeScale = scaleVfxWithTree ? Mathf.Clamp(tree.scaleY, 0.5f, 2.5f) : 1f;
                    List<GameObject> treeVfxList = new List<GameObject>();

                    SpawnOneShotVFX(vfxFireFlareUp, tree.fireCenterWorldPos, transform, flareUpDuration, baseTreeScale);

                    // VFX_Fire_Flame dikalikan dengan treeFlameScaleMultiplier
                    GameObject flame = SpawnLoopVFX(vfxFireFlame, tree.fireCenterWorldPos, transform, baseTreeScale * treeFlameScaleMultiplier);
                    if (flame != null) treeVfxList.Add(flame);

                    GameObject embers = SpawnLoopVFX(vfxFireEmbers, tree.fireCenterWorldPos, transform, baseTreeScale);
                    if (embers != null) treeVfxList.Add(embers);

                    GameObject smoke = SpawnLoopVFX(vfxAmbientForestSmoke, tree.fireCenterWorldPos, transform, baseTreeScale);
                    if (smoke != null) treeVfxList.Add(smoke);

                    activeTreeLoops[tree.treeInstanceId] = treeVfxList;
                }
            }
            else
            {
                // Tanah kosong tanpa pohon: munculkan di tengah petak
                Vector3 groundCenterPos = tileCenterWorld + Vector3.up * groundFireYOffset;
                List<GameObject> groundVfxList = new List<GameObject>();

                SpawnOneShotVFX(vfxFireFlareUp, groundCenterPos, parentTile, flareUpDuration);

                GameObject grassFire = SpawnLoopVFX(vfxFireGrassSmall, groundCenterPos, parentTile);
                if (grassFire != null) groundVfxList.Add(grassFire);

                if (spawnFlameOnEmptyGround)
                {
                    GameObject groundFlame = SpawnLoopVFX(vfxFireFlame, groundCenterPos, parentTile, groundFlameScale);
                    if (groundFlame != null) groundVfxList.Add(groundFlame);
                }

                GameObject embers = SpawnLoopVFX(vfxFireEmbers, groundCenterPos, parentTile);
                if (embers != null) groundVfxList.Add(embers);

                GameObject smoke = SpawnLoopVFX(vfxAmbientForestSmoke, groundCenterPos, parentTile);
                if (smoke != null) groundVfxList.Add(smoke);

                activeGroundLoops[gridPos] = groundVfxList;
            }
        }

        /// <summary>
        /// Dipanggil saat api pada grid dipadamkan oleh air (Extinguished).
        /// </summary>
        public void PlayExtinguishedVFX(Vector2Int gridPos, Vector3 tileCenterWorld, Transform parentTile)
        {
            ClearTileGroundVFX(gridPos);
            totalBurningTiles = Mathf.Max(0, totalBurningTiles - 1);
            UpdateGlobalWindEmbers(tileCenterWorld);

            if (tileBurningTrees.TryGetValue(gridPos, out List<DetectedTreeInfo> trees) && trees.Count > 0)
            {
                if (resizeGridColliderToTree && parentTile != null)
                {
                    ResetTileCollider(parentTile);
                }

                for (int i = 0; i < trees.Count; i++)
                {
                    DetectedTreeInfo tree = trees[i];
                    ClearTreeVFX(tree.treeInstanceId);

                    SpawnOneShotVFX(vfxFireEmbers, tree.fireCenterWorldPos, transform, residualEmbersDuration);
                    SpawnOneShotVFX(vfxFireSteam, tree.fireCenterWorldPos, transform, 2.5f);
                }
                tileBurningTrees.Remove(gridPos);
            }
            else
            {
                Vector3 spawnPos = tileCenterWorld + Vector3.up * groundFireYOffset;
                SpawnOneShotVFX(vfxFireEmbers, spawnPos, parentTile, residualEmbersDuration);
                SpawnOneShotVFX(vfxFireSteam, spawnPos, parentTile, 2.5f);
            }
        }

        /// <summary>
        /// Dipanggil saat fuel grid habis dan menjadi arang/abu (BurnedOut).
        /// </summary>
        public void PlayBurnedOutVFX(Vector2Int gridPos, Vector3 tileCenterWorld, Transform parentTile)
        {
            ClearTileGroundVFX(gridPos);
            totalBurningTiles = Mathf.Max(0, totalBurningTiles - 1);
            UpdateGlobalWindEmbers(tileCenterWorld);

            if (tileBurningTrees.TryGetValue(gridPos, out List<DetectedTreeInfo> trees) && trees.Count > 0)
            {
                if (resizeGridColliderToTree && parentTile != null)
                {
                    ResetTileCollider(parentTile);
                }

                for (int i = 0; i < trees.Count; i++)
                {
                    DetectedTreeInfo tree = trees[i];
                    ClearTreeVFX(tree.treeInstanceId);

                    SpawnOneShotVFX(vfxFireEmbers, tree.fireCenterWorldPos, transform, residualEmbersDuration);

                    GameObject aftermathSmoke = SpawnLoopVFX(vfxAmbientForestSmoke, tree.fireCenterWorldPos, transform);
                    if (aftermathSmoke != null)
                    {
                        activeTreeLoops[tree.treeInstanceId] = new List<GameObject> { aftermathSmoke };
                    }
                }
                tileBurningTrees.Remove(gridPos);
            }
            else
            {
                Vector3 spawnPos = tileCenterWorld + Vector3.up * groundFireYOffset;
                SpawnOneShotVFX(vfxFireEmbers, spawnPos, parentTile, residualEmbersDuration);

                GameObject aftermathSmoke = SpawnLoopVFX(vfxAmbientForestSmoke, spawnPos, parentTile);
                if (aftermathSmoke != null)
                {
                    activeGroundLoops[gridPos] = new List<GameObject> { aftermathSmoke };
                }
            }
        }

        #region Physics Tree Detection & Helpers

        private List<DetectedTreeInfo> DetectTreesOnTile(Vector2Int gridPos, Vector3 tileCenterWorld, float tileSize)
        {
            if (cachedTreesOnTile.TryGetValue(gridPos, out List<DetectedTreeInfo> cachedList))
            {
                return cachedList;
            }

            List<DetectedTreeInfo> foundTrees = new List<DetectedTreeInfo>();
            HashSet<int> processedIds = new HashSet<int>();

            float halfExtentXZ = (tileSize * 0.5f) + treeOverlapRadius;
            float halfHeight = treeDetectionHeight * 0.5f;
            Vector3 boxCenter = tileCenterWorld + Vector3.up * halfHeight;
            Vector3 halfExtents = new Vector3(halfExtentXZ, halfHeight, halfExtentXZ);

            Collider[] hits = Physics.OverlapBox(boxCenter, halfExtents, Quaternion.identity, treeLayerMask);

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                Transform treeTransform = GetTreeRootTransform(col.transform);
                int id = treeTransform.GetInstanceID();

                if (processedIds.Contains(id)) continue;
                processedIds.Add(id);

                Bounds fullBounds = GetCombinedTreeBounds(treeTransform, col.bounds);

                float scaleY = treeTransform.lossyScale.y;
                float targetY = useColliderCenterY
                    ? fullBounds.center.y
                    : treeTransform.position.y + (baseTreeFireYOffset * scaleY);

                Vector3 firePos = new Vector3(treeTransform.position.x, targetY, treeTransform.position.z);

                foundTrees.Add(new DetectedTreeInfo
                {
                    treeInstanceId = id,
                    fireCenterWorldPos = firePos,
                    scaleY = scaleY,
                    treeWorldBounds = fullBounds
                });
            }

            cachedTreesOnTile[gridPos] = foundTrees;
            return foundTrees;
        }

        private Bounds GetCombinedTreeBounds(Transform treeRoot, Bounds fallbackBounds)
        {
            Collider[] allColliders = treeRoot.GetComponentsInChildren<Collider>();
            if (allColliders.Length == 0) return fallbackBounds;

            Bounds combined = allColliders[0].bounds;
            for (int i = 1; i < allColliders.Length; i++)
            {
                combined.Encapsulate(allColliders[i].bounds);
            }
            return combined;
        }

        private Transform GetTreeRootTransform(Transform hitTransform)
        {
            if (hitTransform.parent != null && hitTransform.parent.GetComponent<Terrain>() == null)
            {
                if (hitTransform.parent.position != Vector3.zero || hitTransform.parent.childCount <= 5)
                {
                    return hitTransform.parent;
                }
            }
            return hitTransform;
        }

        private GameObject SpawnLoopVFX(GameObject prefab, Vector3 position, Transform parent, float scaleMultiplier = 1f)
        {
            if (prefab == null) return null;
            GameObject instance = Instantiate(prefab, position, prefab.transform.rotation, parent);
            if (!Mathf.Approximately(scaleMultiplier, 1f))
            {
                instance.transform.localScale *= scaleMultiplier;
            }
            return instance;
        }

        private void SpawnOneShotVFX(GameObject prefab, Vector3 position, Transform parent, float destroyAfterSeconds, float scaleMultiplier = 1f)
        {
            if (prefab == null) return;
            GameObject instance = Instantiate(prefab, position, prefab.transform.rotation, parent);
            if (!Mathf.Approximately(scaleMultiplier, 1f))
            {
                instance.transform.localScale *= scaleMultiplier;
            }
            Destroy(instance, destroyAfterSeconds);
        }

        private void ClearTileGroundVFX(Vector2Int gridPos)
        {
            if (!activeGroundLoops.TryGetValue(gridPos, out List<GameObject> vfxList)) return;

            for (int i = 0; i < vfxList.Count; i++)
            {
                if (vfxList[i] != null) Destroy(vfxList[i]);
            }
            vfxList.Clear();
            activeGroundLoops.Remove(gridPos);
        }

        private void ClearTreeVFX(int treeInstanceId)
        {
            if (!activeTreeLoops.TryGetValue(treeInstanceId, out List<GameObject> vfxList)) return;

            for (int i = 0; i < vfxList.Count; i++)
            {
                if (vfxList[i] != null) Destroy(vfxList[i]);
            }
            vfxList.Clear();
            activeTreeLoops.Remove(treeInstanceId);
        }

        private void UpdateGlobalWindEmbers(Vector3 fallbackPosition)
        {
            if (vfxAmbientEmbersWind == null) return;

            if (totalBurningTiles > 0)
            {
                if (globalEmbersWindInstance == null)
                {
                    Vector3 spawnPos = new Vector3(transform.position.x, fallbackPosition.y, transform.position.z);
                    globalEmbersWindInstance = Instantiate(vfxAmbientEmbersWind, spawnPos, vfxAmbientEmbersWind.transform.rotation, transform);
                }
            }
            else
            {
                if (globalEmbersWindInstance != null)
                {
                    Destroy(globalEmbersWindInstance);
                    globalEmbersWindInstance = null;
                }
            }
        }

        private void ResizeTileColliderToTrees(Transform parentTile, List<DetectedTreeInfo> trees)
        {
            BoxCollider box = parentTile.GetComponent<BoxCollider>();
            if (box == null || trees.Count == 0) return;

            if (!originalColliderSizes.ContainsKey(parentTile))
            {
                originalColliderSizes[parentTile] = box.size;
            }

            Bounds combined = trees[0].treeWorldBounds;
            for (int i = 1; i < trees.Count; i++)
            {
                combined.Encapsulate(trees[i].treeWorldBounds);
            }

            box.center = parentTile.InverseTransformPoint(combined.center);
            box.size = combined.size * treeColliderPaddingMultiplier;
        }

        private void ResetTileCollider(Transform parentTile)
        {
            BoxCollider box = parentTile.GetComponent<BoxCollider>();
            if (box == null) return;

            box.center = Vector3.zero;
            if (originalColliderSizes.TryGetValue(parentTile, out Vector3 origSize))
            {
                box.size = origSize;
            }
        }

        #endregion
    }
}