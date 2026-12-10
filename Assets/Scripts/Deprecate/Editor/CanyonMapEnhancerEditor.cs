using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using FlameFighter.Deprecate.Environment;

namespace FlameFighter.Editor
{
    public class CanyonMapEnhancerEditor : EditorWindow
    {
        private const string k_BackupPath = "Assets/New Terrain_Backup.asset";
        private const string k_EnvRootName = "Canyon_Environment";
        private const string k_SkyboxMatPath = "Assets/Asset/Environment/Skybox/M_CanyonWildfireSkybox.mat";
        private const string k_GeneratedFolder = "Assets/Asset/Environment/CanyonGenerated";
        private const string k_DefaultTreePrefabPath = "Assets/Prefab/Canyon_Tree.prefab";

        private const string k_DirtLayerPath = "Assets/Asset/Environment/Terrain/Materials/Blockout_Dirt_A.terrainlayer";
        private const string k_RockLayerPath = "Assets/Asset/Environment/Terrain/Materials/Blockout_Rock_A.terrainlayer";
        private const string k_GrassLayerPath = "Assets/Asset/Environment/Terrain/Materials/Blockout_Grass_A.terrainlayer";
        private const string k_SandLayerPath = "Assets/Asset/Environment/Terrain/Materials/Blockout_Sand_A.terrainlayer";

        // Sculpt tuning
        private float m_TerraceStrength = 0.42f;
        private int m_StrataCount = 9;
        private float m_CliffRoughness = 0.012f;
        private float m_FloorDetail = 0.0018f;

        // Atmosphere tuning
        private Color m_FogColor = new Color(0.17f, 0.10f, 0.08f, 1f);
        private float m_FogDensity = 0.015f;

        // Prop scattering tuning
        private GameObject m_TreePrefab;
        private float m_PlayableRadius = 110f;
        private int m_TreeCount = 85;
        private int m_BoulderCount = 55;
        private int m_LogCount = 24;
        private int m_Seed = 1337;

        // Scene View Tree Prefab Brush
        private bool m_BrushActive = false;
        private float m_BrushRadius = 4f;
        private int m_BrushCountPerClick = 1;
        private float m_MinTreeScale = 0.85f;
        private float m_MaxTreeScale = 1.55f;

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            if (m_TreePrefab == null)
            {
                m_TreePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_DefaultTreePrefabPath);
            }
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            m_BrushActive = false;
        }

        [MenuItem("Flame Fighter/Canyon Map Enhancer", priority = 20)]
        public static void OpenWindow()
        {
            var win = GetWindow<CanyonMapEnhancerEditor>("Canyon Map Enhancer");
            win.minSize = new Vector2(400, 520);
            win.Show();
        }

        [MenuItem("Flame Fighter/1-Click Enhance Canyon Map", priority = 21)]
        public static void QuickEnhanceAll()
        {
            var tool = CreateInstance<CanyonMapEnhancerEditor>();
            tool.RunAllPasses();
            DestroyImmediate(tool);
        }

        [MenuItem("Flame Fighter/Fix Canyon Tree Prefab for Terrain Brush", priority = 22)]
        public static void FixTreePrefabMenu()
        {
            var tool = CreateInstance<CanyonMapEnhancerEditor>();
            GameObject prefab = tool.EnsureTreePrefab();
            Terrain terrain = FindActiveTerrain();
            if (terrain != null)
            {
                RegisterTreePrototypeOnTerrain(terrain, prefab);
                terrain.terrainData.RefreshPrototypes();
                terrain.Flush();
            }
            DestroyImmediate(tool);
            Debug.Log("<color=#81C784><b>[Canyon Map Enhancer]</b></color> Upgraded Canyon_Tree.prefab to a single root MeshRenderer (Terrain Paint Trees compatible)! Select Canyon_Tree in the Terrain Inspector and paint.");
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8);
            GUILayout.Label("Flame Fighter — Canyon Map Enhancer", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Enhances your existing Canyon Terrain in Map.unity without losing your sculpted layout. " +
                "Automatically backs up your TerrainData before sculpting.",
                MessageType.Info);

            Terrain terrain = FindActiveTerrain();
            if (terrain == null || terrain.terrainData == null)
            {
                EditorGUILayout.HelpBox("No active Terrain found in the open scene! Open Assets/Scenes/Map.unity first.", MessageType.Warning);
                return;
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("1. Canyon Sculpt & Strata", EditorStyles.boldLabel);
            m_TerraceStrength = EditorGUILayout.Slider("Cliff Terracing (Strata)", m_TerraceStrength, 0f, 0.85f);
            m_StrataCount = EditorGUILayout.IntSlider("Strata Layers", m_StrataCount, 4, 18);
            m_CliffRoughness = EditorGUILayout.Slider("Cliff Crag Roughness", m_CliffRoughness, 0f, 0.03f);
            m_FloorDetail = EditorGUILayout.Slider("Floor Micro-Undulation", m_FloorDetail, 0f, 0.005f);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("2. Wildfire Horror Atmosphere", EditorStyles.boldLabel);
            m_FogColor = EditorGUILayout.ColorField("Smoke Fog Color", m_FogColor);
            m_FogDensity = EditorGUILayout.Slider("Smoke Fog Density", m_FogDensity, 0.004f, 0.035f);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("3. Low-Poly Canyon Dressing", EditorStyles.boldLabel);
            m_TreePrefab = (GameObject)EditorGUILayout.ObjectField("Tree Prefab (optional)", m_TreePrefab, typeof(GameObject), false);
            m_PlayableRadius = EditorGUILayout.Slider("Scatter Radius (m)", m_PlayableRadius, 40f, 250f);
            m_TreeCount = EditorGUILayout.IntSlider("Low-Poly Trees", m_TreeCount, 0, 200);
            m_BoulderCount = EditorGUILayout.IntSlider("Cliff Boulders", m_BoulderCount, 0, 140);
            m_LogCount = EditorGUILayout.IntSlider("Fallen Logs", m_LogCount, 0, 60);
            m_Seed = EditorGUILayout.IntField("Random Seed", m_Seed);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("4. Paint Tree Prefabs Manually (Scene View)", EditorStyles.boldLabel);
            m_BrushRadius = EditorGUILayout.Slider("Brush Radius (m)", m_BrushRadius, 0.5f, 20f);
            m_BrushCountPerClick = EditorGUILayout.IntSlider("Trees Per Click", m_BrushCountPerClick, 1, 8);
            m_MinTreeScale = EditorGUILayout.Slider("Min Scale", m_MinTreeScale, 0.4f, 2.0f);
            m_MaxTreeScale = EditorGUILayout.Slider("Max Scale", m_MaxTreeScale, m_MinTreeScale, 2.5f);

            GUI.backgroundColor = m_BrushActive ? new Color(0.4f, 0.95f, 0.45f) : Color.white;
            if (GUILayout.Button(m_BrushActive ? "Painting Trees: ON (Click Terrain in Scene View)" : "Enable Tree Prefab Brush", GUILayout.Height(28)))
            {
                m_BrushActive = !m_BrushActive;
                if (m_BrushActive)
                {
                    EnsureTreePrefab();
                    SceneView.RepaintAll();
                }
            }
            GUI.backgroundColor = Color.white;
            if (m_BrushActive)
            {
                EditorGUILayout.HelpBox("Left-Click on Terrain to paint tree prefabs. Hold Shift + Left-Click to erase painted trees inside the green ring.", MessageType.None);
            }

            EditorGUILayout.Space(12);
            GUI.backgroundColor = new Color(1f, 0.62f, 0.35f);
            if (GUILayout.Button("Enhance Entire Canyon Map (All Passes)", GUILayout.Height(36)))
            {
                RunAllPasses();
            }
            GUI.backgroundColor = Color.white;

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Individual Passes:", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Sculpt Strata & Crags", GUILayout.Height(26)))
            {
                EnhanceCanyonHeightmap(terrain);
            }
            if (GUILayout.Button("Auto-Paint Canyon Layers", GUILayout.Height(26)))
            {
                AutoPaintCanyonLayers(terrain);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Apply Horror Atmosphere", GUILayout.Height(26)))
            {
                ApplyWildfireAtmosphere();
            }
            if (GUILayout.Button("Populate Props & VFX", GUILayout.Height(26)))
            {
                PopulateCanyonEnvironment(terrain);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Fix Player Spawn & Tilt", GUILayout.Height(24)))
            {
                FixPlayerSpawn(terrain);
            }
            if (GUILayout.Button("Clear Generated Props", GUILayout.Height(24)))
            {
                ClearGeneratedProps();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);
            GUI.enabled = File.Exists(k_BackupPath);
            if (GUILayout.Button("Restore Original Terrain Backup", GUILayout.Height(24)))
            {
                RestoreTerrainBackup(terrain);
            }
            GUI.enabled = true;
        }

        public void RunAllPasses()
        {
            Terrain terrain = FindActiveTerrain();
            if (terrain == null || terrain.terrainData == null)
            {
                Debug.LogWarning("[CanyonMapEnhancer] No Terrain found in the active scene.");
                return;
            }

            EnhanceCanyonHeightmap(terrain);
            AutoPaintCanyonLayers(terrain);
            ApplyWildfireAtmosphere();
            PopulateCanyonEnvironment(terrain);
            FixPlayerSpawn(terrain);

            Debug.Log("<color=#FF7043><b>[Canyon Map Enhancer]</b></color> All canyon enhancement passes complete! Save the scene (Ctrl+S) to keep your changes.");
        }

        // =========================================================================
        // 1. CANYON HEIGHTMAP ENHANCEMENT (STRATA TERRACING + CLIFF CRAGS)
        // =========================================================================
        private void EnhanceCanyonHeightmap(Terrain terrain)
        {
            TerrainData td = terrain.terrainData;
            EnsureTerrainBackup(td);
            Undo.RegisterCompleteObjectUndo(td, "Enhance Canyon Heightmap");

            int res = td.heightmapResolution;
            float[,] heights = td.GetHeights(0, 0, res, res);

            // Measure existing height range so we adapt to the user's exact canyon depth
            float minH = float.MaxValue;
            float maxH = float.MinValue;
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float h = heights[y, x];
                    if (h < minH) minH = h;
                    if (h > maxH) maxH = h;
                }
            }

            float range = Mathf.Max(0.0001f, maxH - minH);
            float[,] result = new float[res, res];

            for (int y = 0; y < res; y++)
            {
                float ny = (float)y / (res - 1);
                for (int x = 0; x < res; x++)
                {
                    float nx = (float)x / (res - 1);
                    float h = heights[y, x];
                    float hNorm = (h - minH) / range; // 0 = canyon floor, 1 = rim

                    // Steepness in degrees from existing TerrainData
                    float slope = td.GetSteepness(nx, ny);
                    float cliffMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 34f, slope));
                    float wallHeightMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.25f, hNorm));
                    float wallMask = Mathf.Max(cliffMask, wallHeightMask * 0.65f);

                    // 1) Canyon sandstone strata terracing on walls (smoothstepped ledges)
                    float strataPos = hNorm * m_StrataCount;
                    float strataFloor = Mathf.Floor(strataPos);
                    float strataFrac = strataPos - strataFloor;
                    // Sharpen the riser and flatten the shelf
                    float terracedFrac = Mathf.SmoothStep(0f, 1f, Mathf.SmoothStep(0f, 1f, strataFrac));
                    float terracedNorm = (strataFloor + terracedFrac) / m_StrataCount;
                    float terracedH = minH + terracedNorm * range;

                    float newH = Mathf.Lerp(h, terracedH, m_TerraceStrength * wallMask);

                    // 2) Ridged rock crag detail on steep canyon walls
                    float n1 = Mathf.PerlinNoise(nx * 28f + 13.7f, ny * 28f + 4.1f);
                    float n2 = Mathf.PerlinNoise(nx * 64f + 51.2f, ny * 64f + 19.8f);
                    float ridged = (1f - Mathf.Abs(n1 * 2f - 1f)) * 0.65f + (n2 - 0.5f) * 0.35f;
                    newH += (ridged - 0.45f) * m_CliffRoughness * cliffMask;

                    // 3) Subtle natural micro-undulation on walkable canyon floor
                    float floorMask = 1f - wallMask;
                    float floorNoise = (Mathf.PerlinNoise(nx * 22f + 3.1f, ny * 22f + 8.7f) - 0.5f);
                    newH += floorNoise * m_FloorDetail * floorMask;

                    result[y, x] = Mathf.Clamp01(newH);
                }
            }

            td.SetHeights(0, 0, result);
            EditorUtility.SetDirty(td);
            Debug.Log("<color=#FFB74D><b>[Canyon Map Enhancer]</b></color> Applied canyon strata terracing and cliff crag detail.");
        }

        // =========================================================================
        // 2. AUTO-PAINT CANYON TERRAIN LAYERS (ROCK / DIRT / GRASS / SAND)
        // =========================================================================
        private void AutoPaintCanyonLayers(Terrain terrain)
        {
            TerrainData td = terrain.terrainData;
            Undo.RegisterCompleteObjectUndo(td, "Auto-Paint Canyon Terrain Layers");

            TerrainLayer dirt = AssetDatabase.LoadAssetAtPath<TerrainLayer>(k_DirtLayerPath);
            TerrainLayer rock = AssetDatabase.LoadAssetAtPath<TerrainLayer>(k_RockLayerPath);
            TerrainLayer grass = AssetDatabase.LoadAssetAtPath<TerrainLayer>(k_GrassLayerPath);
            TerrainLayer sand = AssetDatabase.LoadAssetAtPath<TerrainLayer>(k_SandLayerPath);

            var layers = new List<TerrainLayer>();
            if (dirt != null) layers.Add(dirt);
            if (rock != null) layers.Add(rock);
            if (grass != null) layers.Add(grass);
            if (sand != null) layers.Add(sand);

            if (layers.Count == 0)
            {
                Debug.LogWarning("[CanyonMapEnhancer] Could not find Blockout TerrainLayers in Assets/Asset/Environment/Terrain/Materials/.");
                return;
            }

            // Tune rock tiling so canyon walls look crisp rather than stretched
            if (rock != null)
            {
                rock.tileSize = new Vector2(24f, 24f);
                rock.normalScale = 0.85f;
                EditorUtility.SetDirty(rock);
            }

            td.terrainLayers = layers.ToArray();

            int dirtIdx = layers.IndexOf(dirt);
            int rockIdx = layers.IndexOf(rock);
            int grassIdx = layers.IndexOf(grass);
            int sandIdx = layers.IndexOf(sand);

            int alphaW = td.alphamapWidth;
            int alphaH = td.alphamapHeight;
            int layerCount = layers.Count;
            float[,,] splat = new float[alphaH, alphaW, layerCount];

            // Measure height range
            float minH = float.MaxValue;
            float maxH = float.MinValue;
            for (int y = 0; y < alphaH; y += 2)
            {
                for (int x = 0; x < alphaW; x += 2)
                {
                    float h = td.GetInterpolatedHeight((float)x / (alphaW - 1), (float)y / (alphaH - 1));
                    if (h < minH) minH = h;
                    if (h > maxH) maxH = h;
                }
            }
            float hRange = Mathf.Max(0.1f, maxH - minH);

            for (int y = 0; y < alphaH; y++)
            {
                float ny = (float)y / (alphaH - 1);
                for (int x = 0; x < alphaW; x++)
                {
                    float nx = (float)x / (alphaW - 1);
                    float slope = td.GetSteepness(nx, ny);
                    float h = td.GetInterpolatedHeight(nx, ny);
                    float hNorm = Mathf.Clamp01((h - minH) / hRange);

                    float breakup = (Mathf.PerlinNoise(nx * 35f + 5.2f, ny * 35f + 9.4f) - 0.5f) * 0.25f;
                    float grassPatch = Mathf.PerlinNoise(nx * 18f + 21.1f, ny * 18f + 11.7f);

                    float[] weights = new float[layerCount];

                    // Rock on steep canyon walls (> 22 deg) and high rocky rims
                    float wRock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 34f, slope + breakup * 25f));
                    wRock = Mathf.Max(wRock, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.85f, hNorm + breakup)) * 0.85f);

                    // Sand / dry creek wash at the very bottom of the canyon
                    float wSand = (1f - wRock) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.02f, 0.14f, hNorm + breakup * 0.2f));

                    // Grass in patchy forest clearings on flat ground
                    float flatMask = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(12f, 24f, slope));
                    float wGrass = flatMask * (1f - wSand * 0.85f) * Mathf.SmoothStep(0.38f, 0.72f, grassPatch);

                    // Dirt fills the walkable trails & talus bases
                    float wDirt = Mathf.Max(0.05f, (1f - wRock) * (1f - wGrass * 0.7f) * (1f - wSand * 0.6f));

                    if (dirtIdx >= 0) weights[dirtIdx] = wDirt;
                    if (rockIdx >= 0) weights[rockIdx] = wRock;
                    if (grassIdx >= 0) weights[grassIdx] = wGrass;
                    if (sandIdx >= 0) weights[sandIdx] = wSand;

                    float sum = 0f;
                    for (int i = 0; i < layerCount; i++) sum += weights[i];
                    if (sum <= 0.0001f)
                    {
                        weights[0] = 1f;
                    }
                    else
                    {
                        for (int i = 0; i < layerCount; i++) weights[i] /= sum;
                    }

                    for (int i = 0; i < layerCount; i++)
                    {
                        splat[y, x, i] = weights[i];
                    }
                }
            }

            td.SetAlphamaps(0, 0, splat);
            EditorUtility.SetDirty(td);
            Debug.Log("<color=#81C784><b>[Canyon Map Enhancer]</b></color> Painted canyon terrain layers (Rock cliffs, Sand wash, Dirt trails, Grass clearings).");
        }

        // =========================================================================
        // 3. WILDFIRE HORROR ATMOSPHERE (FOG, SKYBOX, LIGHTING)
        // =========================================================================
        private void ApplyWildfireAtmosphere()
        {
            // Fog
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = m_FogColor;
            RenderSettings.fogDensity = m_FogDensity;

            // Dark moody ambient lighting (warm dusk horizon, cold dark shadows)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.11f, 0.12f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.14f, 0.09f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.06f, 0.06f, 1f);

            // Procedural Wildfire Skybox
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(k_SkyboxMatPath);
                if (skyMat == null)
                {
                    skyMat = new Material(skyShader);
                    AssetDatabase.CreateAsset(skyMat, k_SkyboxMatPath);
                }
                else
                {
                    skyMat.shader = skyShader;
                }

                skyMat.SetFloat("_SunDisk", 2f); // High quality sun
                skyMat.SetFloat("_SunSize", 0.06f);
                skyMat.SetFloat("_SunSizeConvergence", 5f);
                skyMat.SetFloat("_AtmosphereThickness", 2.4f); // Heavy smoky horizon glow
                skyMat.SetColor("_SkyTint", new Color(0.24f, 0.09f, 0.06f, 1f));
                skyMat.SetColor("_GroundColor", new Color(0.09f, 0.06f, 0.05f, 1f));
                skyMat.SetFloat("_Exposure", 0.72f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            // Tune Directional Light for low-angle smoky wildfire sunset casting long canyon shadows
            Light dirLight = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional)
                {
                    dirLight = l;
                    break;
                }
            }

            if (dirLight != null)
            {
                Undo.RecordObject(dirLight.transform, "Tune Canyon Sun Angle");
                Undo.RecordObject(dirLight, "Tune Canyon Sun Light");
                dirLight.transform.rotation = Quaternion.Euler(19f, -42f, 0f);
                dirLight.color = new Color(1.0f, 0.56f, 0.30f, 1f);
                dirLight.intensity = 0.85f;
                dirLight.shadows = LightShadows.Soft;
                dirLight.shadowStrength = 0.85f;
                RenderSettings.sun = dirLight;
            }

            DynamicGI.UpdateEnvironment();
            AssetDatabase.SaveAssets();
            Debug.Log("<color=#FF8A65><b>[Canyon Map Enhancer]</b></color> Applied wildfire horror fog, smoky red-horizon skybox, and low-angle canyon lighting.");
        }

        // =========================================================================
        // 4. LOW-POLY CANYON PROPS, WATER POND & AMBIENT VFX
        // =========================================================================
        private void PopulateCanyonEnvironment(Terrain terrain)
        {
            ClearGeneratedProps();

            EnsureDirectory(k_GeneratedFolder);
            Mesh boulderMesh = GetOrCreateBoulderMesh();
            Mesh trunkMesh = GetOrCreateCylinderMesh("LowPoly_Trunk", 6, 0.25f, 0.14f, 4.2f);

            Material rockMat = GetOrCreateColorMat("M_Canyon_Boulder", new Color(0.32f, 0.24f, 0.20f));
            Material trunkMat = GetOrCreateColorMat("M_Canyon_Bark", new Color(0.22f, 0.15f, 0.11f));
            Material waterMat = GetOrCreateColorMat("M_Canyon_PondWater", new Color(0.12f, 0.42f, 0.58f));

            GameObject root = new GameObject(k_EnvRootName);
            Undo.RegisterCreatedObjectUndo(root, "Create Canyon Environment");

            Transform bouldersRoot = new GameObject("Boulders").transform;
            bouldersRoot.SetParent(root.transform);
            Transform treesRoot = new GameObject("Trees").transform;
            treesRoot.SetParent(root.transform);
            Transform logsRoot = new GameObject("FallenLogs").transform;
            logsRoot.SetParent(root.transform);
            Transform vfxRoot = new GameObject("AmbientVFX").transform;
            vfxRoot.SetParent(root.transform);

            Vector3 center = FindFocusCenter(terrain);
            Random.InitState(m_Seed);

            // 1) Scatter cliff-base boulders (prefer medium slopes 12..38 deg)
            int placedBoulders = 0;
            for (int attempts = 0; attempts < m_BoulderCount * 10 && placedBoulders < m_BoulderCount; attempts++)
            {
                Vector3 pos = RandomPointInRadius(center, m_PlayableRadius, terrain, out float slope);
                if (slope < 10f || slope > 42f) continue;
                if (Vector3.Distance(pos, center) < 8f) continue;

                GameObject b = new GameObject($"Canyon_Boulder_{placedBoulders:00}");
                b.transform.SetParent(bouldersRoot);
                b.transform.position = pos + Vector3.down * 0.35f;
                b.transform.rotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), Random.Range(-15f, 15f));
                float s = Random.Range(1.2f, 3.8f);
                b.transform.localScale = new Vector3(s * Random.Range(0.8f, 1.3f), s * Random.Range(0.6f, 1.15f), s * Random.Range(0.8f, 1.3f));

                b.AddComponent<MeshFilter>().sharedMesh = boulderMesh;
                b.AddComponent<MeshRenderer>().sharedMaterial = rockMat;
                b.AddComponent<MeshCollider>().sharedMesh = boulderMesh;
                placedBoulders++;
            }

            // 2) Scatter low-poly forest trees from ONE shared prefab on flat canyon floor & ledges
            GameObject treePrefab = EnsureTreePrefab();
            RegisterTreePrototypeOnTerrain(terrain, treePrefab);

            int placedTrees = 0;
            for (int attempts = 0; attempts < m_TreeCount * 10 && placedTrees < m_TreeCount; attempts++)
            {
                Vector3 pos = RandomPointInRadius(center, m_PlayableRadius, terrain, out float slope);
                if (slope > 16f) continue;
                if (Vector3.Distance(pos, center) < 7f) continue;

                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab, treesRoot);
                tree.name = $"{treePrefab.name}_{placedTrees:00}";
                tree.transform.position = pos;
                tree.transform.rotation = Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f));
                float scale = Random.Range(m_MinTreeScale, m_MaxTreeScale);
                tree.transform.localScale = Vector3.one * scale;
                placedTrees++;
            }

            // 3) Scatter fallen logs on canyon floor
            int placedLogs = 0;
            for (int attempts = 0; attempts < m_LogCount * 10 && placedLogs < m_LogCount; attempts++)
            {
                Vector3 pos = RandomPointInRadius(center, m_PlayableRadius * 0.85f, terrain, out float slope);
                if (slope > 14f) continue;
                if (Vector3.Distance(pos, center) < 6f) continue;

                GameObject log = new GameObject($"Fallen_Log_{placedLogs:00}");
                log.transform.SetParent(logsRoot);
                log.transform.position = pos + Vector3.up * 0.18f;
                log.transform.rotation = Quaternion.Euler(Random.Range(82f, 98f), Random.Range(0f, 360f), 0f);
                log.transform.localScale = new Vector3(Random.Range(0.9f, 1.4f), Random.Range(0.7f, 1.3f), Random.Range(0.9f, 1.4f));
                log.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
                log.AddComponent<MeshRenderer>().sharedMaterial = trunkMat;
                log.AddComponent<CapsuleCollider>();
                placedLogs++;
            }

            // 4) Place a Canyon Water Pool (refill point) at a low flat spot near the player
            Vector3 pondPos = FindLowestFlatSpot(center, 12f, 36f, terrain);
            GameObject pond = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pond.name = "Canyon_WaterPond";
            pond.transform.SetParent(root.transform);
            pond.transform.position = pondPos + Vector3.up * 0.05f;
            pond.transform.localScale = new Vector3(6.5f, 0.08f, 5.2f);
            pond.GetComponent<MeshRenderer>().sharedMaterial = waterMat;
            pond.AddComponent<WaterSource>();

            // Ring of small rocks around the pond
            for (int i = 0; i < 9; i++)
            {
                float ang = (i / 9f) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                Vector3 rPos = pondPos + new Vector3(Mathf.Cos(ang) * 3.1f, 0f, Mathf.Sin(ang) * 2.5f);
                rPos.y = SampleTerrainY(terrain, rPos);
                GameObject r = new GameObject($"PondRock_{i}");
                r.transform.SetParent(pond.transform);
                r.transform.position = rPos;
                r.transform.rotation = Random.rotation;
                r.transform.localScale = Vector3.one * Random.Range(0.55f, 1.15f);
                r.AddComponent<MeshFilter>().sharedMesh = boulderMesh;
                r.AddComponent<MeshRenderer>().sharedMaterial = rockMat;
            }

            InstantiateVfxPrefab("Assets/VFX/Prefabs/VFX_WaterSource_Indicator.prefab", pond.transform, pondPos + Vector3.up * 0.18f);

            // 5) Place Ambient Horror Smoke & Drifting Embers across the canyon floor
            Vector3[] vfxOffsets =
            {
                new Vector3(0f, 1.5f, 12f),
                new Vector3(-24f, 1.5f, 36f),
                new Vector3(26f, 1.5f, 40f),
                new Vector3(0f, 1.5f, -24f),
            };
            foreach (var off in vfxOffsets)
            {
                Vector3 p = center + off;
                p.y = SampleTerrainY(terrain, p) + 1.5f;
                InstantiateVfxPrefab("Assets/VFX/Prefabs/VFX_Ambient_ForestSmoke.prefab", vfxRoot, p);
                InstantiateVfxPrefab("Assets/VFX/Prefabs/VFX_Ambient_EmbersWind.prefab", vfxRoot, p + Vector3.up * 2f);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"<color=#4FC3F7><b>[Canyon Map Enhancer]</b></color> Populated {placedTrees} low-poly trees, {placedBoulders} cliff boulders, {placedLogs} fallen logs, 1 canyon water pond, and ambient wildfire VFX.");
        }

        // =========================================================================
        // 5. FIX PLAYER SPAWN TILT & SNAP TO CANYON FLOOR
        // =========================================================================
        private void FixPlayerSpawn(Terrain terrain)
        {
            GameObject player = GameObject.Find("Player_FlameFighter") ?? GameObject.FindWithTag("Player");
            if (player == null) return;

            Undo.RecordObject(player.transform, "Fix Player Spawn Rotation & Height");
            Vector3 pos = player.transform.position;
            pos.y = SampleTerrainY(terrain, pos) + 0.15f;
            player.transform.position = pos;

            // Keep yaw only, remove accidental pitch/roll tilt (e.g. X=53.41 deg)
            Vector3 euler = player.transform.eulerAngles;
            player.transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
            Debug.Log("<color=#81D4FA><b>[Canyon Map Enhancer]</b></color> Reset Player_FlameFighter tilt to upright and snapped cleanly onto the canyon floor.");
        }

        private void ClearGeneratedProps()
        {
            GameObject existing = GameObject.Find(k_EnvRootName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }
        }

        // =========================================================================
        // SINGLE TREE PREFAB & SCENE VIEW TREE PAINTING BRUSH
        // =========================================================================
        private GameObject EnsureTreePrefab()
        {
            if (m_TreePrefab != null && m_TreePrefab.GetComponent<MeshRenderer>() != null)
            {
                return m_TreePrefab;
            }

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(k_DefaultTreePrefabPath);
            if (existing != null && existing.GetComponent<MeshRenderer>() != null)
            {
                m_TreePrefab = existing;
                return existing;
            }

            EnsureDirectory("Assets/Prefab");
            EnsureDirectory(k_GeneratedFolder);

            Mesh combinedTreeMesh = GetOrCreateCombinedTreeMesh();
            Material trunkMat = GetOrCreateColorMat("M_Canyon_Bark", new Color(0.22f, 0.15f, 0.11f));
            Material foliageMat = GetOrCreateColorMat("M_Canyon_Pine", new Color(0.12f, 0.22f, 0.13f));

            GameObject tempTree = new GameObject("Canyon_Tree");
            tempTree.AddComponent<MeshFilter>().sharedMesh = combinedTreeMesh;
            tempTree.AddComponent<MeshRenderer>().sharedMaterials = new[] { trunkMat, foliageMat };

            CapsuleCollider col = tempTree.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 2.5f, 0f);
            col.radius = 0.45f;
            col.height = 5.0f;

            // Overwrites existing prefab in place (preserving GUID so Terrain & Scene instances stay linked)
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempTree, k_DefaultTreePrefabPath);
            DestroyImmediate(tempTree);
            AssetDatabase.SaveAssets();

            m_TreePrefab = savedPrefab;
            Debug.Log($"<color=#81C784><b>[Canyon Map Enhancer]</b></color> Built Terrain-compatible single-mesh tree prefab at {k_DefaultTreePrefabPath}");
            return savedPrefab;
        }

        private static Mesh GetOrCreateCombinedTreeMesh()
        {
            string path = $"{k_GeneratedFolder}/LowPoly_Tree_Combined.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            Mesh trunkMesh = GetOrCreateCylinderMesh("LowPoly_Trunk", 6, 0.25f, 0.14f, 4.2f);
            Mesh canopyMesh = GetOrCreateConeMesh("LowPoly_Canopy", 6, 1.55f, 4.8f);

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var trunkTris = new List<int>();
            var canopyTris = new List<int>();

            // Submesh 0: Trunk
            AppendMeshTransformed(trunkMesh, Matrix4x4.identity, verts, normals, trunkTris);

            // Submesh 1: Two stacked pine canopy tiers
            for (int tier = 0; tier < 2; tier++)
            {
                Matrix4x4 mtx = Matrix4x4.TRS(
                    new Vector3(0f, 1.9f + tier * 1.75f, 0f),
                    Quaternion.Euler(0f, tier * 30f, 0f),
                    Vector3.one * (1f - tier * 0.28f)
                );
                AppendMeshTransformed(canopyMesh, mtx, verts, normals, canopyTris);
            }

            Mesh combined = new Mesh
            {
                name = "LowPoly_Tree_Combined",
                subMeshCount = 2
            };
            combined.SetVertices(verts);
            combined.SetNormals(normals);
            combined.SetTriangles(trunkTris, 0);
            combined.SetTriangles(canopyTris, 1);
            combined.RecalculateBounds();

            AssetDatabase.CreateAsset(combined, path);
            return combined;
        }

        private static void AppendMeshTransformed(Mesh src, Matrix4x4 mtx, List<Vector3> outVerts, List<Vector3> outNormals, List<int> outTris)
        {
            int baseIdx = outVerts.Count;
            Vector3[] sv = src.vertices;
            Vector3[] sn = src.normals;
            for (int i = 0; i < sv.Length; i++)
            {
                outVerts.Add(mtx.MultiplyPoint3x4(sv[i]));
                outNormals.Add(mtx.MultiplyVector(sn[i]).normalized);
            }
            int[] st = src.triangles;
            for (int i = 0; i < st.Length; i++)
            {
                outTris.Add(baseIdx + st[i]);
            }
        }

        private static void RegisterTreePrototypeOnTerrain(Terrain terrain, GameObject treePrefab)
        {
            if (terrain == null || terrain.terrainData == null || treePrefab == null) return;

            TerrainData td = terrain.terrainData;
            var prototypes = new List<TreePrototype>(td.treePrototypes);
            bool found = false;
            foreach (var p in prototypes)
            {
                if (p.prefab == treePrefab)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                prototypes.Add(new TreePrototype { prefab = treePrefab, bendFactor = 0.5f });
                td.treePrototypes = prototypes.ToArray();
            }

            td.RefreshPrototypes();
            terrain.Flush();
            EditorUtility.SetDirty(td);
        }

        private static Transform GetOrCreateTreesParent()
        {
            GameObject root = GameObject.Find(k_EnvRootName);
            if (root == null)
            {
                root = new GameObject(k_EnvRootName);
                Undo.RegisterCreatedObjectUndo(root, "Create Canyon Environment Root");
            }

            Transform trees = root.transform.Find("Trees");
            if (trees == null)
            {
                GameObject treesObj = new GameObject("Trees");
                Undo.RegisterCreatedObjectUndo(treesObj, "Create Trees Container");
                treesObj.transform.SetParent(root.transform);
                trees = treesObj.transform;
            }
            return trees;
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (!m_BrushActive) return;

            Terrain terrain = FindActiveTerrain();
            if (terrain == null) return;

            Event e = Event.current;
            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            TerrainCollider tc = terrain.GetComponent<TerrainCollider>();
            if (tc == null || !tc.Raycast(ray, out RaycastHit hit, 2000f)) return;

            bool eraseMode = e.shift;
            Handles.color = eraseMode ? new Color(1f, 0.3f, 0.25f, 0.9f) : new Color(0.3f, 1f, 0.45f, 0.9f);
            Handles.DrawWireDisc(hit.point + Vector3.up * 0.1f, hit.normal, m_BrushRadius);
            Handles.DrawWireDisc(hit.point + Vector3.up * 0.1f, hit.normal, 0.25f);

            int controlId = GUIUtility.GetControlID(FocusType.Passive);
            HandleUtility.AddDefaultControl(controlId);

            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
            {
                if (eraseMode)
                {
                    ErasePaintedTreesAt(hit.point, m_BrushRadius);
                }
                else
                {
                    PaintTreePrefabsAt(terrain, hit.point);
                }
                e.Use();
            }

            sceneView.Repaint();
        }

        private void PaintTreePrefabsAt(Terrain terrain, Vector3 centerPoint)
        {
            GameObject prefab = EnsureTreePrefab();
            Transform treesParent = GetOrCreateTreesParent();

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Paint Tree Prefabs");

            for (int i = 0; i < m_BrushCountPerClick; i++)
            {
                Vector2 offset = (m_BrushCountPerClick == 1) ? Vector2.zero : Random.insideUnitCircle * m_BrushRadius;
                Vector3 pos = new Vector3(centerPoint.x + offset.x, 0f, centerPoint.z + offset.y);
                pos.y = SampleTerrainY(terrain, pos);

                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, treesParent);
                Undo.RegisterCreatedObjectUndo(tree, "Paint Tree Prefab");
                tree.name = $"{prefab.name}_Painted";
                tree.transform.position = pos;
                tree.transform.rotation = Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f));
                tree.transform.localScale = Vector3.one * Random.Range(m_MinTreeScale, m_MaxTreeScale);
            }
        }

        private static void ErasePaintedTreesAt(Vector3 centerPoint, float radius)
        {
            GameObject root = GameObject.Find(k_EnvRootName);
            if (root == null) return;
            Transform treesParent = root.transform.Find("Trees");
            if (treesParent == null) return;

            var toDelete = new List<GameObject>();
            for (int i = 0; i < treesParent.childCount; i++)
            {
                Transform child = treesParent.GetChild(i);
                Vector3 a = new Vector3(child.position.x, 0f, child.position.z);
                Vector3 b = new Vector3(centerPoint.x, 0f, centerPoint.z);
                if (Vector3.Distance(a, b) <= radius)
                {
                    toDelete.Add(child.gameObject);
                }
            }

            foreach (var go in toDelete)
            {
                Undo.DestroyObjectImmediate(go);
            }
        }

        // =========================================================================
        // BACKUP & RESTORE
        // =========================================================================
        private void EnsureTerrainBackup(TerrainData td)
        {
            if (File.Exists(k_BackupPath)) return;
            string srcPath = AssetDatabase.GetAssetPath(td);
            if (!string.IsNullOrEmpty(srcPath))
            {
                AssetDatabase.CopyAsset(srcPath, k_BackupPath);
                AssetDatabase.Refresh();
                Debug.Log($"<color=#AED581><b>[Canyon Map Enhancer]</b></color> Backed up original terrain to {k_BackupPath}");
            }
        }

        private void RestoreTerrainBackup(Terrain terrain)
        {
            TerrainData backup = AssetDatabase.LoadAssetAtPath<TerrainData>(k_BackupPath);
            if (backup == null) return;

            TerrainData td = terrain.terrainData;
            Undo.RegisterCompleteObjectUndo(td, "Restore Original Canyon Terrain");
            int res = backup.heightmapResolution;
            td.SetHeights(0, 0, backup.GetHeights(0, 0, res, res));
            EditorUtility.SetDirty(td);
            Debug.Log("<color=#AED581><b>[Canyon Map Enhancer]</b></color> Restored original terrain heightmap from backup.");
        }

        // =========================================================================
        // HELPERS & PROCEDURAL LOW-POLY MESHES
        // =========================================================================
        private static Terrain FindActiveTerrain()
        {
            return Terrain.activeTerrain ?? Object.FindFirstObjectByType<Terrain>();
        }

        private static Vector3 FindFocusCenter(Terrain terrain)
        {
            GameObject player = GameObject.Find("Player_FlameFighter") ?? GameObject.FindWithTag("Player");
            if (player != null) return player.transform.position;
            Vector3 size = terrain.terrainData.size;
            return terrain.transform.position + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
        }

        private static float SampleTerrainY(Terrain terrain, Vector3 worldPos)
        {
            return terrain.SampleHeight(worldPos) + terrain.transform.position.y;
        }

        private static Vector3 RandomPointInRadius(Vector3 center, float radius, Terrain terrain, out float slope)
        {
            Vector2 rnd = Random.insideUnitCircle * radius;
            Vector3 p = new Vector3(center.x + rnd.x, 0f, center.z + rnd.y);
            Vector3 tPos = terrain.transform.position;
            Vector3 tSize = terrain.terrainData.size;
            float nx = Mathf.Clamp01((p.x - tPos.x) / tSize.x);
            float nz = Mathf.Clamp01((p.z - tPos.z) / tSize.z);
            slope = terrain.terrainData.GetSteepness(nx, nz);
            p.y = SampleTerrainY(terrain, p);
            return p;
        }

        private static Vector3 FindLowestFlatSpot(Vector3 center, float minDist, float maxDist, Terrain terrain)
        {
            Vector3 best = center + new Vector3(14f, 0f, 10f);
            best.y = SampleTerrainY(terrain, best);
            float bestY = float.MaxValue;

            for (int i = 0; i < 80; i++)
            {
                Vector3 p = RandomPointInRadius(center, maxDist, terrain, out float slope);
                if (Vector3.Distance(p, center) < minDist || slope > 9f) continue;
                if (p.y < bestY)
                {
                    bestY = p.y;
                    best = p;
                }
            }
            return best;
        }

        private static void InstantiateVfxPrefab(string assetPath, Transform parent, Vector3 worldPos)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst != null) inst.transform.position = worldPos;
        }

        private static void EnsureDirectory(string path)
        {
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
                AssetDatabase.Refresh();
            }
        }

        private static Material GetOrCreateColorMat(string name, Color color)
        {
            string path = $"{k_GeneratedFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            // Prefer Standard if Built-in RP is active
            if (GraphicsSettings.currentRenderPipeline == null)
            {
                shader = Shader.Find("Standard") ?? shader;
            }
            mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.12f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.12f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Mesh GetOrCreateBoulderMesh()
        {
            string path = $"{k_GeneratedFolder}/LowPoly_Boulder.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            // Faceted icosahedron displaced into a chunky low-poly canyon boulder
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] baseVerts =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < baseVerts.Length; i++)
            {
                Vector3 v = baseVerts[i].normalized;
                float n = 0.78f + 0.38f * Mathf.PerlinNoise(v.x * 2.3f + 4f, v.z * 2.3f + v.y * 1.7f + 2f);
                baseVerts[i] = new Vector3(v.x * n, v.y * n * 0.78f, v.z * n);
            }

            int[] idx =
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };

            return SaveFlatShadedMesh(path, "LowPoly_Boulder", baseVerts, idx);
        }

        private static Mesh GetOrCreateConeMesh(string name, int sides, float radius, float height)
        {
            string path = $"{k_GeneratedFolder}/{name}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            var verts = new List<Vector3> { new Vector3(0, height, 0), Vector3.zero };
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                int cur = 2 + i;
                int nxt = 2 + ((i + 1) % sides);
                tris.Add(0); tris.Add(nxt); tris.Add(cur);
                tris.Add(1); tris.Add(cur); tris.Add(nxt);
            }
            return SaveFlatShadedMesh(path, name, verts.ToArray(), tris.ToArray());
        }

        private static Mesh GetOrCreateCylinderMesh(string name, int sides, float rBot, float rTop, float height)
        {
            string path = $"{k_GeneratedFolder}/{name}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            var verts = new List<Vector3>();
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * rBot, 0f, Mathf.Sin(a) * rBot));
                verts.Add(new Vector3(Mathf.Cos(a) * rTop, height, Mathf.Sin(a) * rTop));
            }
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                int b0 = i * 2;
                int t0 = b0 + 1;
                int b1 = ((i + 1) % sides) * 2;
                int t1 = b1 + 1;
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
            }
            return SaveFlatShadedMesh(path, name, verts.ToArray(), tris.ToArray());
        }

        private static Mesh SaveFlatShadedMesh(string path, string name, Vector3[] srcVerts, int[] srcTris)
        {
            Vector3[] flatVerts = new Vector3[srcTris.Length];
            int[] flatTris = new int[srcTris.Length];
            for (int i = 0; i < srcTris.Length; i++)
            {
                flatVerts[i] = srcVerts[srcTris[i]];
                flatTris[i] = i;
            }
            Mesh mesh = new Mesh { name = name, vertices = flatVerts, triangles = flatTris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
