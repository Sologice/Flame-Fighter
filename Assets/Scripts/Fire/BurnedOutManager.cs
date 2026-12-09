using System.Collections.Generic;
using UnityEngine;

namespace FlameFighter.Fire
{
    public class BurnedOutManager : MonoBehaviour
    {
        public static BurnedOutManager Instance { get; private set; }

        [Header("Terrain Burned Texture Settings")]
        [Tooltip("Masukkan objek Terrain dari scene. Jika kosong, otomatis mengambil Terrain.activeTerrain.")]
        [SerializeField] private Terrain targetTerrain;
        [Tooltip("Index Terrain Layer (tekstur gosong) pada komponen Terrain Paint Texture (dimulai dari 0).")]
        [SerializeField] private int burnedTerrainLayerIndex = 1;
        [Tooltip("Kekuatan blending tekstur gosong (0.0 - 1.0). 1.0 = menutup penuh tekstur rumput/tanah.")]
        [Range(0f, 1f)]
        [SerializeField] private float scorchOpacity = 0.9f;
        [Tooltip("Radius tambahan di luar kotak petak agar pinggiran tanah gosong terlihat lebih natural.")]
        [SerializeField] private float scorchMargin = 0.25f;

        [Header("Burned Tree Replacement Settings")]
        [Tooltip("Prefab pohon gosong/hangus pengganti pohon yang terbakar habis.")]
        [SerializeField] private GameObject burnedTreePrefab;
        [Tooltip("Pilih Layer yang digunakan oleh prefab pohon asli (misal: Tree).")]
        [SerializeField] private LayerMask treeLayerMask;
        [Tooltip("Tinggi area deteksi collider pohon di atas petak.")]
        [SerializeField] private float treeDetectionHeight = 4f;
        [Tooltip("Radius toleransi agar pohon di batas 2 grid tetap terdeteksi.")]
        [SerializeField] private float treeOverlapRadius = 1.0f;

        private TerrainData terrainData;
        private int alphamapWidth;
        private int alphamapHeight;
        private int numTerrainLayers;
        private float[,,] originalAlphamaps;
        private bool hasAlphamapBackup = false;

        // Melacak InstanceID pohon asli yang sudah diganti agar tidak duplikat jika pohon menyentuh 2 grid
        private readonly HashSet<int> replacedTreeIds = new HashSet<int>();
        private readonly List<GameObject> spawnedBurnedTrees = new List<GameObject>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (targetTerrain == null)
            {
                targetTerrain = Terrain.activeTerrain;
            }

            BackupTerrainAlphamaps();
        }

        private void OnDestroy()
        {
            RestoreTerrainAlphamaps();
        }

        /// <summary>
        /// Dipanggil saat petak grid memasuki state BurnedOut.
        /// </summary>
        public void ApplyBurnedOutState(Vector3 tileCenterWorld, float tileSize)
        {
            PaintScorchedTerrain(tileCenterWorld, tileSize);
            ReplaceTreesWithBurnedPrefab(tileCenterWorld, tileSize);
        }

        #region Terrain Alphamap Painting

        private void BackupTerrainAlphamaps()
        {
            if (targetTerrain == null || targetTerrain.terrainData == null) return;

            terrainData = targetTerrain.terrainData;
            alphamapWidth = terrainData.alphamapWidth;
            alphamapHeight = terrainData.alphamapHeight;
            numTerrainLayers = terrainData.alphamapLayers;

            if (burnedTerrainLayerIndex < 0 || burnedTerrainLayerIndex >= numTerrainLayers)
            {
                Debug.LogWarning($"[BurnedOutManager] burnedTerrainLayerIndex ({burnedTerrainLayerIndex}) di luar jumlah Terrain Layer ({numTerrainLayers}).");
                return;
            }

            // Simpan salinan penuh tekstur terrain sebelum diubah
            originalAlphamaps = terrainData.GetAlphamaps(0, 0, alphamapWidth, alphamapHeight);
            hasAlphamapBackup = true;
        }

        private void RestoreTerrainAlphamaps()
        {
            if (!hasAlphamapBackup || terrainData == null || originalAlphamaps == null) return;

            terrainData.SetAlphamaps(0, 0, originalAlphamaps);
            hasAlphamapBackup = false;
        }

        private void PaintScorchedTerrain(Vector3 tileCenterWorld, float tileSize)
        {
            if (!hasAlphamapBackup || terrainData == null) return;

            Vector3 terrainPos = targetTerrain.transform.position;
            Vector3 terrainSize = terrainData.size;

            float halfExtent = (tileSize * 0.5f) + scorchMargin;

            // Konversi batas World XZ petak ke koordinat piksel Alphamap Terrain
            float normMinX = Mathf.Clamp01((tileCenterWorld.x - halfExtent - terrainPos.x) / terrainSize.x);
            float normMaxX = Mathf.Clamp01((tileCenterWorld.x + halfExtent - terrainPos.x) / terrainSize.x);
            float normMinZ = Mathf.Clamp01((tileCenterWorld.z - halfExtent - terrainPos.z) / terrainSize.z);
            float normMaxZ = Mathf.Clamp01((tileCenterWorld.z + halfExtent - terrainPos.z) / terrainSize.z);

            int startX = Mathf.FloorToInt(normMinX * (alphamapWidth - 1));
            int endX = Mathf.CeilToInt(normMaxX * (alphamapWidth - 1));
            int startZ = Mathf.FloorToInt(normMinZ * (alphamapHeight - 1));
            int endZ = Mathf.CeilToInt(normMaxZ * (alphamapHeight - 1));

            int width = Mathf.Max(1, endX - startX + 1);
            int height = Mathf.Max(1, endZ - startZ + 1);

            if (startX + width > alphamapWidth) width = alphamapWidth - startX;
            if (startZ + height > alphamapHeight) height = alphamapHeight - startZ;

            float[,,] mapPatch = terrainData.GetAlphamaps(startX, startZ, width, height);

            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    // Kurangi bobot layer tekstur lain secara proporsional lalu naikkan layer tekstur gosong
                    float currentBurnWeight = mapPatch[z, x, burnedTerrainLayerIndex];
                    float targetBurnWeight = Mathf.Max(currentBurnWeight, scorchOpacity);
                    float remainingWeight = 1f - targetBurnWeight;
                    float oldOtherSum = 1f - currentBurnWeight;

                    for (int layer = 0; layer < numTerrainLayers; layer++)
                    {
                        if (layer == burnedTerrainLayerIndex)
                        {
                            mapPatch[z, x, layer] = targetBurnWeight;
                        }
                        else if (oldOtherSum > 0.0001f)
                        {
                            mapPatch[z, x, layer] = (mapPatch[z, x, layer] / oldOtherSum) * remainingWeight;
                        }
                        else
                        {
                            mapPatch[z, x, layer] = 0f;
                        }
                    }
                }
            }

            terrainData.SetAlphamaps(startX, startZ, mapPatch);
        }

        #endregion

        #region Tree Replacement

        private void ReplaceTreesWithBurnedPrefab(Vector3 tileCenterWorld, float tileSize)
        {
            if (burnedTreePrefab == null) return;

            float halfExtentXZ = (tileSize * 0.5f) + treeOverlapRadius;
            float halfHeight = treeDetectionHeight * 0.5f;
            Vector3 boxCenter = tileCenterWorld + Vector3.up * halfHeight;
            Vector3 halfExtents = new Vector3(halfExtentXZ, halfHeight, halfExtentXZ);

            Collider[] hits = Physics.OverlapBox(boxCenter, halfExtents, Quaternion.identity, treeLayerMask);

            for (int i = 0; i < hits.Length; i++)
            {
                Transform treeRoot = GetTreeRootTransform(hits[i].transform);
                int id = treeRoot.GetInstanceID();

                if (replacedTreeIds.Contains(id)) continue;
                replacedTreeIds.Add(id);

                // Spawn prefab pohon gosong dengan posisi, rotasi, dan skala acak yang sama persis
                GameObject burnedTree = Instantiate(
                    burnedTreePrefab,
                    treeRoot.position,
                    treeRoot.rotation,
                    transform
                );
                burnedTree.transform.localScale = treeRoot.localScale;
                spawnedBurnedTrees.Add(burnedTree);

                // Nonaktifkan pohon asli (lebih aman daripada Destroy jika dibutuhkan saat reset)
                treeRoot.gameObject.SetActive(false);
            }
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

        #endregion
    }
}
