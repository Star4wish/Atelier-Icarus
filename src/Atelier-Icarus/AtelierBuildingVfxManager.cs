using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;

namespace AtelierIcarus
{
    /// <summary>
    /// Lightweight procedural 3D VFX for the two Atelier buildings (#9658 calibration cauldron and #9905 alchemy workshop).
    /// Scope is the local planet factory only; rigs farther than 180 m from Camera.main (falling back to the mecha
    /// position) are destroyed. Every object is built from cached procedural meshes and shared unlit materials, with a
    /// shader fallback chain that never selects Unity's magenta InternalError shader. Visual state is derived read-only
    /// from the live building components, so this manager never mutates gameplay, inventory or save data.
    /// </summary>
    public static class AtelierBuildingVfxManager
    {
        private const float CullDistance = 180f;
        private const float CullDistanceSqr = CullDistance * CullDistance;
        private const int OrbCount = 8;
        private const int SparkCount = 8;
        private const int ShardCount = 3;
        private const int CornerCount = 4;

        private sealed class Rig
        {
            public int EntityId;
            public bool IsWorkshop;
            public GameObject Root;
            public Transform Ring;
            public Renderer RingRenderer;
            public Transform[] Orbs;
            public Renderer[] OrbRenderers;
            public Transform[] Shards;
            public Renderer[] ShardRenderers;
            public Transform GroundPivot;
            public Renderer[] GroundRenderers;
            public Transform[] Corners;
            public Renderer[] CornerRenderers;
            public Transform[] CornerHalos;
            public Renderer[] CornerHaloRenderers;
            public float Time;
            public float RingAngle;
            public float OrbitAngle;
        }

        private static readonly Dictionary<int, Rig> Rigs = new Dictionary<int, Rig>();
        private static readonly List<int> RemoveBuffer = new List<int>();
        private static readonly HashSet<int> AliveCalibration = new HashSet<int>();
        private static readonly HashSet<int> AliveWorkshop = new HashSet<int>();
        private static readonly HashSet<int> ForcedVisibleEntities = new HashSet<int>();
        private static readonly Color[] SparkTints =
        {
            new Color(0.45f, 0.95f, 1f, 0.9f),
            new Color(1f, 0.82f, 0.35f, 0.9f),
            new Color(0.72f, 0.45f, 1f, 0.9f),
            new Color(0.35f, 1f, 0.62f, 0.9f),
        };

        private static GameObject _sceneRoot;
        private static Shader _shader;
        private static string _shaderName = "none";
        private static bool _initialized;
        private static MaterialPropertyBlock _mpb;
        private static string _colorProperty;
        private static int _colorPropertyId;
        private static Dictionary<string, Material> _materials;
        private static Mesh _calRingMesh;
        private static Mesh _calGroundOuterMesh;
        private static Mesh _calGroundInnerMesh;
        private static Mesh _wsHaloMesh;
        private static Mesh _sphereMesh;
        private static Mesh _octaMesh;

        /// <summary>Number of rigs currently alive (a destroyed rig is removed from the table immediately).</summary>
        public static int ActiveRigCount
        {
            get
            {
                int count = 0;
                foreach (KeyValuePair<int, Rig> kv in Rigs)
                    if (kv.Value != null && kv.Value.Root != null) count++;
                return count;
            }
        }

        /// <summary>Name of the shader chosen once at first initialization; "none" before init or when no shader is usable.</summary>
        public static string ActiveShaderName { get { return _shaderName ?? "none"; } }

        /// <summary>
        /// Per-frame driver called from Plugin.Update. When disabled or when the game is not running every rig is
        /// destroyed and no work is done. Any exception is caught by the caller so VFX can never break gameplay.
        /// </summary>
        public static void Update(bool enableBuildingVfx, ManualLogSource logger)
        {
            if (!enableBuildingVfx)
            {
                if (Rigs.Count > 0 || _sceneRoot != null) ClearAll();
                return;
            }
            if (!GameMain.isRunning)
            {
                if (Rigs.Count > 0 || _sceneRoot != null) ClearAll();
                return;
            }
            PlanetData planet = GameMain.localPlanet;
            PlanetFactory factory = planet == null ? null : planet.factory;
            if (factory == null || factory.entityPool == null)
            {
                if (Rigs.Count > 0 || _sceneRoot != null) ClearAll();
                return;
            }

            EnsureInitialized(logger);
            if (_shader == null)
            {
                if (Rigs.Count > 0 || _sceneRoot != null) ClearAll();
                return;
            }

            Vector3 viewPosition;
            bool hasViewPosition = TryGetViewPosition(out viewPosition);
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);

            AliveCalibration.Clear();
            AliveWorkshop.Clear();

            CalibrationStationComponent[] stations = CalibrationStationComponent.AllActiveSnapshot();
            for (int i = 0; i < stations.Length; i++)
            {
                CalibrationStationComponent station = stations[i];
                if (station == null || !ReferenceEquals(station.Factory, factory)) continue;
                EntityData entity;
                if (!TryGetEntity(factory, station.EntityId, out entity)) continue;
                AliveCalibration.Add(station.EntityId);
                Rig rig;
                if (Rigs.TryGetValue(station.EntityId, out rig))
                {
                    if (rig == null || rig.Root == null || rig.IsWorkshop)
                    {
                        RemoveRig(station.EntityId);
                        rig = null;
                    }
                }
                if (rig == null)
                {
                    if (hasViewPosition && !ForcedVisibleEntities.Contains(station.EntityId) && (entity.pos - viewPosition).sqrMagnitude > CullDistanceSqr) continue;
                    rig = CreateCalibrationRig(station.EntityId, entity);
                    if (rig == null) continue;
                    Rigs[station.EntityId] = rig;
                }
                UpdateCalibrationRig(rig, station, dt);
            }

            AlchemyWorkshopComponent[] workshops = AlchemyWorkshopComponent.ActiveSnapshotForFactory(factory);
            for (int i = 0; i < workshops.Length; i++)
            {
                AlchemyWorkshopComponent workshop = workshops[i];
                if (workshop == null) continue;
                EntityData entity;
                if (!TryGetEntity(factory, workshop.EntityId, out entity)) continue;
                AliveWorkshop.Add(workshop.EntityId);
                Rig rig;
                if (Rigs.TryGetValue(workshop.EntityId, out rig))
                {
                    if (rig == null || rig.Root == null || !rig.IsWorkshop)
                    {
                        RemoveRig(workshop.EntityId);
                        rig = null;
                    }
                }
                if (rig == null)
                {
                    if (hasViewPosition && !ForcedVisibleEntities.Contains(workshop.EntityId) && (entity.pos - viewPosition).sqrMagnitude > CullDistanceSqr) continue;
                    rig = CreateWorkshopRig(workshop.EntityId, entity);
                    if (rig == null) continue;
                    Rigs[workshop.EntityId] = rig;
                }
                UpdateWorkshopRig(rig, workshop, dt);
            }

            // Drop rigs whose building disappeared, whose entity was removed or that moved out of draw range.
            RemoveBuffer.Clear();
            foreach (KeyValuePair<int, Rig> kv in Rigs)
            {
                Rig rig = kv.Value;
                if (rig == null || rig.Root == null)
                {
                    RemoveBuffer.Add(kv.Key);
                    continue;
                }
                bool alive = rig.IsWorkshop ? AliveWorkshop.Contains(kv.Key) : AliveCalibration.Contains(kv.Key);
                if (!alive)
                {
                    RemoveBuffer.Add(kv.Key);
                    continue;
                }
                if (hasViewPosition && !ForcedVisibleEntities.Contains(kv.Key) && (rig.Root.transform.position - viewPosition).sqrMagnitude > CullDistanceSqr)
                    RemoveBuffer.Add(kv.Key);
            }
            for (int i = 0; i < RemoveBuffer.Count; i++) RemoveRig(RemoveBuffer[i]);
            RemoveBuffer.Clear();
        }

        /// <summary>Removes rigs whose source entity/component is already gone. Used after preview cleanup so the
        /// measured rig count reflects the cleanup in the same frame.</summary>
        public static void PruneDeadRigs()
        {
            if (Rigs.Count == 0) return;
            PlanetFactory factory = GameMain.localPlanet == null ? null : GameMain.localPlanet.factory;
            RemoveBuffer.Clear();
            foreach (KeyValuePair<int, Rig> kv in Rigs)
            {
                Rig rig = kv.Value;
                if (rig == null || rig.Root == null)
                {
                    RemoveBuffer.Add(kv.Key);
                    continue;
                }
                EntityData entity;
                if (!TryGetEntity(factory, kv.Key, out entity))
                {
                    RemoveBuffer.Add(kv.Key);
                    continue;
                }
                if (rig.IsWorkshop)
                {
                    AlchemyWorkshopComponent component;
                    if (!AlchemyWorkshopComponent.TryGetForEntity(factory, kv.Key, out component) || component == null)
                        RemoveBuffer.Add(kv.Key);
                }
                else
                {
                    CalibrationStationComponent component;
                    if (!CalibrationStationComponent.TryGetForEntity(factory, kv.Key, out component) || component == null)
                        RemoveBuffer.Add(kv.Key);
                }
            }
            for (int i = 0; i < RemoveBuffer.Count; i++) RemoveRig(RemoveBuffer[i]);
            RemoveBuffer.Clear();
        }

        /// <summary>Overrides distance culling for one entity (used by offscreen preview captures).</summary>
        public static void SetForcedVisible(int entityId, bool forced)
        {
            if (entityId <= 0) return;
            if (forced) ForcedVisibleEntities.Add(entityId);
            else ForcedVisibleEntities.Remove(entityId);
        }

        /// <summary>Destroys every live rig and the shared scene root. Meshes/materials stay cached for reuse.</summary>
        public static void ClearAll()
        {
            foreach (KeyValuePair<int, Rig> kv in Rigs)
            {
                Rig rig = kv.Value;
                if (rig != null && rig.Root != null) UnityEngine.Object.Destroy(rig.Root);
            }
            Rigs.Clear();
            RemoveBuffer.Clear();
            AliveCalibration.Clear();
            AliveWorkshop.Clear();
            ForcedVisibleEntities.Clear();
            if (_sceneRoot != null) UnityEngine.Object.Destroy(_sceneRoot);
            _sceneRoot = null;
        }

        private static void EnsureInitialized(ManualLogSource logger)
        {
            if (_initialized) return;
            _initialized = true;
            _shader = FindSupportedShader();
            if (_shader == null)
            {
                _shaderName = "none";
                logger?.LogWarning("[Atelier-Icarus] [BuildingVfx] no supported shader found; 3D building VFX disabled");
                return;
            }
            _shaderName = _shader.name;
            logger?.LogInfo("[Atelier-Icarus] [BuildingVfx] init shader=" + _shader.name);
            _materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            _materials["cyan"] = CreateSharedMaterial("cyan", new Color(0.45f, 0.90f, 1.0f, 0.9f));
            _materials["gold"] = CreateSharedMaterial("gold", new Color(1.0f, 0.82f, 0.35f, 0.9f));
            _materials["violet"] = CreateSharedMaterial("violet", new Color(0.72f, 0.45f, 1.0f, 0.9f));
            _materials["emerald"] = CreateSharedMaterial("emerald", new Color(0.35f, 1.0f, 0.62f, 0.9f));
            _materials["amber"] = CreateSharedMaterial("amber", new Color(1.0f, 0.32f, 0.08f, 0.9f));
            _colorProperty = DetectColorProperty(_materials["cyan"]);
            if (_colorProperty != null) _colorPropertyId = Shader.PropertyToID(_colorProperty);
            _mpb = new MaterialPropertyBlock();
            BuildMeshes();
        }

        /// <summary>Shader.Find chain followed by a guarded scan of every loaded shader. Never returns the magenta error shader.</summary>
        private static Shader FindSupportedShader()
        {
            string[] exact = { "Sprites/Default", "UI/Default", "Unlit/Color" };
            for (int i = 0; i < exact.Length; i++)
            {
                Shader found = Shader.Find(exact[i]);
                if (IsSupportedShader(found)) return found;
            }
            string[] tokens = { "Sprites/Default", "UI/Default", "Unlit/Color", "Additive", "Standard" };
            Shader[] all = Resources.FindObjectsOfTypeAll<Shader>();
            if (all == null) return null;
            for (int i = 0; i < tokens.Length; i++)
            {
                for (int j = 0; j < all.Length; j++)
                {
                    Shader candidate = all[j];
                    if (!IsSupportedShader(candidate)) continue;
                    string name = candidate.name ?? string.Empty;
                    if (name.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0) return candidate;
                }
            }
            return null;
        }

        private static bool IsSupportedShader(Shader shader)
        {
            if (shader == null) return false;
            if (!shader.isSupported) return false;
            string name = shader.name ?? string.Empty;
            if (name.IndexOf("InternalError", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (name.StartsWith("Hidden/", StringComparison.OrdinalIgnoreCase)
                && name.IndexOf("Additive", StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }

        private static Material CreateSharedMaterial(string key, Color color)
        {
            Material material = new Material(_shader);
            material.name = "AtelierVfx_" + key;
            material.hideFlags = HideFlags.HideAndDontSave;
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", Texture2D.whiteTexture);
            SafeSetMaterialColor(material, color);
            return material;
        }

        private static void SafeSetMaterialColor(Material material, Color color)
        {
            if (material == null) return;
            if (material.HasProperty("_Color")) { material.SetColor("_Color", color); return; }
            if (material.HasProperty("_TintColor")) { material.SetColor("_TintColor", color); return; }
            if (material.HasProperty("_BaseColor")) { material.SetColor("_BaseColor", color); return; }
            try { material.color = color; }
            catch (Exception) { }
        }

        private static string DetectColorProperty(Material material)
        {
            if (material == null) return null;
            if (material.HasProperty("_Color")) return "_Color";
            if (material.HasProperty("_TintColor")) return "_TintColor";
            if (material.HasProperty("_BaseColor")) return "_BaseColor";
            return null;
        }

        private static void ApplyColor(Renderer renderer, Color color)
        {
            if (renderer == null || _mpb == null || _colorProperty == null) return;
            _mpb.Clear();
            _mpb.SetColor(_colorPropertyId, color);
            renderer.SetPropertyBlock(_mpb);
        }

        private static void BuildMeshes()
        {
            _calRingMesh = BuildTorusMesh("AtelierVfxCalRing", 0.68f, 0.035f, 48, 8);
            _wsHaloMesh = BuildTorusMesh("AtelierVfxWsHalo", 0.95f, 0.025f, 56, 8);
            _calGroundOuterMesh = BuildFlatRingMesh("AtelierVfxRuneOuter", 1.18f, 1.10f, 64);
            _calGroundInnerMesh = BuildFlatRingMesh("AtelierVfxRuneInner", 0.92f, 0.89f, 48);
            _sphereMesh = BuildSphereMesh("AtelierVfxSphere", 5, 8);
            _octaMesh = BuildOctahedronMesh("AtelierVfxOctahedron");
        }

        private static Mesh BuildTorusMesh(string name, float majorRadius, float tubeRadius, int majorSegments, int tubeSegments)
        {
            int ringCount = tubeSegments + 1;
            Vector3[] vertices = new Vector3[(majorSegments + 1) * ringCount];
            Vector3[] normals = new Vector3[vertices.Length];
            Vector2[] uvs = new Vector2[vertices.Length];
            int[] triangles = new int[majorSegments * tubeSegments * 6];
            int vi = 0;
            for (int i = 0; i <= majorSegments; i++)
            {
                float u = (float)i / majorSegments;
                float theta = u * Mathf.PI * 2f;
                float cosTheta = Mathf.Cos(theta);
                float sinTheta = Mathf.Sin(theta);
                Vector3 center = new Vector3(cosTheta * majorRadius, 0f, sinTheta * majorRadius);
                Vector3 radial = new Vector3(cosTheta, 0f, sinTheta);
                for (int j = 0; j <= tubeSegments; j++)
                {
                    float v = (float)j / tubeSegments;
                    float phi = v * Mathf.PI * 2f;
                    Vector3 normal = radial * Mathf.Cos(phi) + Vector3.up * Mathf.Sin(phi);
                    vertices[vi] = center + normal * tubeRadius;
                    normals[vi] = normal;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }
            int ti = 0;
            for (int i = 0; i < majorSegments; i++)
            {
                for (int j = 0; j < tubeSegments; j++)
                {
                    int a = i * ringCount + j;
                    int b = (i + 1) * ringCount + j;
                    int c = b + 1;
                    int d = a + 1;
                    triangles[ti++] = a; triangles[ti++] = b; triangles[ti++] = c;
                    triangles[ti++] = a; triangles[ti++] = c; triangles[ti++] = d;
                }
            }
            Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildFlatRingMesh(string name, float outerRadius, float innerRadius, int segments)
        {
            Vector3[] vertices = new Vector3[(segments + 1) * 2];
            Vector3[] normals = new Vector3[vertices.Length];
            int[] triangles = new int[segments * 12];
            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                vertices[i * 2] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
                vertices[i * 2 + 1] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);
                normals[i * 2] = Vector3.up;
                normals[i * 2 + 1] = Vector3.up;
            }
            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                int b = (i + 1) * 2;
                int c = b + 1;
                int d = a + 1;
                // Front face plus reversed winding: the ring stays visible even under the Standard fallback shader.
                triangles[ti++] = a; triangles[ti++] = b; triangles[ti++] = c;
                triangles[ti++] = a; triangles[ti++] = c; triangles[ti++] = d;
                triangles[ti++] = a; triangles[ti++] = c; triangles[ti++] = b;
                triangles[ti++] = a; triangles[ti++] = d; triangles[ti++] = c;
            }
            Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSphereMesh(string name, int latitudeSegments, int longitudeSegments)
        {
            Vector3[] vertices = new Vector3[(latitudeSegments + 1) * (longitudeSegments + 1)];
            Vector3[] normals = new Vector3[vertices.Length];
            int[] triangles = new int[latitudeSegments * longitudeSegments * 6];
            int vi = 0;
            for (int lat = 0; lat <= latitudeSegments; lat++)
            {
                float theta = (float)lat / latitudeSegments * Mathf.PI;
                float y = Mathf.Cos(theta);
                float ringRadius = Mathf.Sin(theta);
                for (int lon = 0; lon <= longitudeSegments; lon++)
                {
                    float phi = (float)lon / longitudeSegments * Mathf.PI * 2f;
                    Vector3 normal = new Vector3(Mathf.Cos(phi) * ringRadius, y, Mathf.Sin(phi) * ringRadius);
                    vertices[vi] = normal;
                    normals[vi] = normal;
                    vi++;
                }
            }
            int ti = 0;
            int row = longitudeSegments + 1;
            for (int lat = 0; lat < latitudeSegments; lat++)
            {
                for (int lon = 0; lon < longitudeSegments; lon++)
                {
                    int a = lat * row + lon;
                    int b = (lat + 1) * row + lon;
                    int c = b + 1;
                    int d = a + 1;
                    if (lat != 0) { triangles[ti++] = a; triangles[ti++] = c; triangles[ti++] = b; }
                    if (lat != latitudeSegments - 1) { triangles[ti++] = a; triangles[ti++] = d; triangles[ti++] = c; }
                }
            }
            if (ti != triangles.Length) Array.Resize(ref triangles, ti);
            Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildOctahedronMesh(string name)
        {
            Vector3[] vertices =
            {
                new Vector3(0f, 1f, 0f),
                new Vector3(0f, -1f, 0f),
                new Vector3(1f, 0f, 0f),
                new Vector3(0f, 0f, 1f),
                new Vector3(-1f, 0f, 0f),
                new Vector3(0f, 0f, -1f),
            };
            int[] triangles =
            {
                0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 2,
                1, 3, 2, 1, 4, 3, 1, 5, 4, 1, 2, 5,
            };
            Vector3[] normals = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++) normals[i] = vertices[i].normalized;
            Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Transform GetSceneRoot()
        {
            if (_sceneRoot == null)
            {
                _sceneRoot = new GameObject("AtelierBuildingVfx");
                UnityEngine.Object.DontDestroyOnLoad(_sceneRoot);
            }
            return _sceneRoot.transform;
        }

        private static GameObject CreateRigRoot(string name, EntityData entity)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(GetSceneRoot(), false);
            Vector3 up = entity.pos.sqrMagnitude > 1e-6f ? entity.pos.normalized : Vector3.up;
            Vector3 forward = Vector3.ProjectOnPlane(entity.rot * Vector3.forward, up);
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.Cross(up, Vector3.right);
            root.transform.position = entity.pos;
            root.transform.rotation = Quaternion.LookRotation(forward.normalized, up); // local +Y = planet surface normal
            return root;
        }

        /// <summary>Creates a procedural mesh renderer under the rig root. No primitive helper is used, and any
        /// collider (defensive check) is destroyed immediately, so VFX never contributes physics colliders.</summary>
        private static Renderer CreateMeshObject(string name, Transform parent, Mesh mesh, string materialKey,
            Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = localScale;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.Destroy(collider);
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            Material material;
            if (_materials != null && _materials.TryGetValue(materialKey, out material)) renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        private static Rig CreateCalibrationRig(int entityId, EntityData entity)
        {
            GameObject root = CreateRigRoot("AtelierCalibrationVfx_" + entityId, entity);
            Rig rig = new Rig { EntityId = entityId, IsWorkshop = false, Root = root };
            Transform rt = root.transform;
            rig.RingRenderer = CreateMeshObject("AstrolabeRing", rt, _calRingMesh, "gold",
                new Vector3(0f, 2.38f, 0f), Quaternion.Euler(16f, 0f, 9f), Vector3.one);
            rig.Ring = rig.RingRenderer.transform;

            rig.Orbs = new Transform[OrbCount];
            rig.OrbRenderers = new Renderer[OrbCount];
            for (int i = 0; i < OrbCount; i++)
            {
                Renderer orb = CreateMeshObject("ArcaneOrb" + i, rt, _sphereMesh, "cyan",
                    new Vector3(0f, 1.35f, 0f), Quaternion.identity, Vector3.one * 0.07f);
                rig.OrbRenderers[i] = orb;
                rig.Orbs[i] = orb.transform;
            }

            GameObject ground = new GameObject("GroundRune");
            ground.transform.SetParent(rt, false);
            ground.transform.localPosition = new Vector3(0f, 0.07f, 0f);
            rig.GroundPivot = ground.transform;
            rig.GroundRenderers = new Renderer[2];
            rig.GroundRenderers[0] = CreateMeshObject("RuneOuter", rig.GroundPivot, _calGroundOuterMesh, "cyan",
                Vector3.zero, Quaternion.identity, Vector3.one);
            rig.GroundRenderers[1] = CreateMeshObject("RuneInner", rig.GroundPivot, _calGroundInnerMesh, "cyan",
                Vector3.zero, Quaternion.identity, Vector3.one);
            return rig;
        }

        private static Rig CreateWorkshopRig(int entityId, EntityData entity)
        {
            GameObject root = CreateRigRoot("AtelierWorkshopVfx_" + entityId, entity);
            Rig rig = new Rig { EntityId = entityId, IsWorkshop = true, Root = root };
            Transform rt = root.transform;
            rig.RingRenderer = CreateMeshObject("StarlightHalo", rt, _wsHaloMesh, "cyan",
                new Vector3(0f, 2.48f, 0f), Quaternion.Euler(14f, 0f, -9f), Vector3.one);
            rig.Ring = rig.RingRenderer.transform;

            rig.Shards = new Transform[ShardCount];
            rig.ShardRenderers = new Renderer[ShardCount];
            for (int i = 0; i < ShardCount; i++)
            {
                string key = i == 0 ? "cyan" : (i == 1 ? "gold" : "violet");
                Renderer shard = CreateMeshObject("SynthesisShard" + i, rt, _octaMesh, key,
                    new Vector3(0f, 2.48f, 0.58f), Quaternion.identity, new Vector3(0.075f, 0.19f, 0.075f));
                rig.ShardRenderers[i] = shard;
                rig.Shards[i] = shard.transform;
            }

            rig.Orbs = new Transform[SparkCount];
            rig.OrbRenderers = new Renderer[SparkCount];
            string[] sparkKeys = { "cyan", "gold", "violet", "emerald" };
            for (int i = 0; i < SparkCount; i++)
            {
                Renderer spark = CreateMeshObject("ElementalSpark" + i, rt, _sphereMesh, sparkKeys[i % sparkKeys.Length],
                    new Vector3(0f, 1.18f, 0f), Quaternion.identity, Vector3.one * 0.04f);
                rig.OrbRenderers[i] = spark;
                rig.Orbs[i] = spark.transform;
            }

            rig.Corners = new Transform[CornerCount];
            rig.CornerRenderers = new Renderer[CornerCount];
            rig.CornerHalos = new Transform[CornerCount];
            rig.CornerHaloRenderers = new Renderer[CornerCount];
            for (int i = 0; i < CornerCount; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f;
                float sz = (i & 2) == 0 ? -1f : 1f;
                Vector3 cornerPosition = new Vector3(sx * 0.82f, 1.98f, sz * 0.82f);
                string key = (i & 1) == 0 ? "gold" : "cyan";
                Renderer crystal = CreateMeshObject("CornerCrystal" + i, rt, _octaMesh, key,
                    cornerPosition, Quaternion.identity, new Vector3(0.065f, 0.10f, 0.065f));
                rig.CornerRenderers[i] = crystal;
                rig.Corners[i] = crystal.transform;
                Renderer halo = CreateMeshObject("CornerHalo" + i, rt, _sphereMesh, key,
                    cornerPosition, Quaternion.identity, Vector3.one * 0.16f);
                rig.CornerHaloRenderers[i] = halo;
                rig.CornerHalos[i] = halo.transform;
            }
            return rig;
        }

        private static void UpdateCalibrationRig(Rig rig, CalibrationStationComponent station, float dt)
        {
            rig.Time += dt;
            float t = rig.Time;
            bool working = station.LastPowered && station.ProgressTicks > 0;
            bool blocked = station.OutputBlocked;

            rig.RingAngle = Mathf.Repeat(rig.RingAngle + dt * (working ? 100f : 16f), 360f);
            float bob = working ? Mathf.Sin(t * 2.3f) * 0.04f : 0f;
            if (rig.Ring != null)
            {
                rig.Ring.localPosition = new Vector3(0f, 2.38f + bob, 0f);
                rig.Ring.localRotation = Quaternion.Euler(16f, rig.RingAngle, 9f);
            }
            Color ringColor = working
                ? Color.Lerp(new Color(0.45f, 0.95f, 1f, 0.95f), new Color(1f, 0.82f, 0.35f, 0.95f), 0.5f + 0.5f * Mathf.Sin(t * 1.6f))
                : new Color(0.42f, 0.82f, 1f, 0.62f);
            ringColor.a = working ? 0.95f : 0.62f;
            ApplyColor(rig.RingRenderer, ringColor);

            for (int i = 0; i < rig.Orbs.Length; i++)
            {
                float cycle = Mathf.Repeat(t * (working ? 0.30f : 0.18f) + i / (float)rig.Orbs.Length, 1f);
                float y = Mathf.Lerp(1.35f, 2.45f, cycle);
                float radius = 0.40f + 0.12f * (0.5f + 0.5f * Mathf.Sin(t * 0.9f + i * 1.7f));
                float angle = (i * (360f / rig.Orbs.Length) + t * (working ? 70f : 26f)) * Mathf.Deg2Rad;
                rig.Orbs[i].localPosition = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                float fade = Mathf.Sin(cycle * Mathf.PI);
                rig.Orbs[i].localScale = Vector3.one * ((working ? 0.085f : 0.07f) * (0.8f + 0.25f * fade));
                Color orbColor = working
                    ? (i % 2 == 0 ? new Color(1f, 0.82f, 0.35f, 1f) : new Color(0.45f, 0.95f, 1f, 1f))
                    : new Color(0.42f, 0.82f, 1f, 0.62f);
                orbColor.a = (working ? 0.95f : 0.60f) * (0.25f + 0.75f * fade);
                ApplyColor(rig.OrbRenderers[i], orbColor);
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(t * (blocked ? 6.5f : 2.0f));
            if (rig.GroundPivot != null)
            {
                float scale = 1f + (blocked ? 0.05f : 0.025f) * pulse;
                rig.GroundPivot.localPosition = new Vector3(0f, 0.07f, 0f);
                rig.GroundPivot.localScale = new Vector3(scale, 1f, scale);
            }
            Color runeColor;
            if (blocked)
            {
                runeColor = new Color(1f, 0.32f, 0.08f, 0.55f + 0.4f * pulse);
            }
            else
            {
                runeColor = Color.Lerp(new Color(0.42f, 0.82f, 1f, 0.62f), new Color(1f, 0.80f, 0.4f, 0.65f), 0.5f + 0.5f * Mathf.Sin(t * 0.9f));
                runeColor.a = 0.55f + 0.3f * pulse;
            }
            for (int i = 0; i < rig.GroundRenderers.Length; i++)
            {
                Color color = runeColor;
                if (i == 1) color.a *= 0.55f;
                ApplyColor(rig.GroundRenderers[i], color);
            }
        }

        private static void UpdateWorkshopRig(Rig rig, AlchemyWorkshopComponent workshop, float dt)
        {
            rig.Time += dt;
            float t = rig.Time;
            bool active = workshop.HasAutoScheme && workshop.LastPowered;

            rig.OrbitAngle = Mathf.Repeat(rig.OrbitAngle + dt * (active ? 115f : 22f), 360f);
            if (rig.Ring != null)
            {
                rig.Ring.localPosition = new Vector3(0f, 2.48f + Mathf.Sin(t * 1.4f) * 0.03f, 0f);
                rig.Ring.localRotation = Quaternion.Euler(14f, rig.OrbitAngle * 0.8f, -9f);
            }
            Color haloColor = Color.Lerp(new Color(0.62f, 0.82f, 1f, 0.95f), new Color(1f, 0.82f, 0.35f, 0.95f), 0.35f + 0.35f * Mathf.Sin(t * 1.3f));
            haloColor.a = active ? 0.95f : 0.55f;
            ApplyColor(rig.RingRenderer, haloColor);

            for (int i = 0; i < rig.Shards.Length; i++)
            {
                float angle = (rig.OrbitAngle + i * (360f / rig.Shards.Length)) * Mathf.Deg2Rad;
                float y = 2.48f + Mathf.Sin(t * 1.6f + i * 2.1f) * 0.11f;
                rig.Shards[i].localPosition = new Vector3(Mathf.Cos(angle) * 0.58f, y, Mathf.Sin(angle) * 0.58f);
                rig.Shards[i].localRotation = Quaternion.Euler(0f, -rig.OrbitAngle * 2f + i * 40f, 25f * Mathf.Sin(t + i));
                float pulse = 0.9f + 0.12f * Mathf.Sin(t * 2.4f + i * 1.4f);
                rig.Shards[i].localScale = new Vector3(0.075f, 0.19f, 0.075f) * pulse;
                Color shardColor = i == 0 ? new Color(0.45f, 0.95f, 1f, 1f) : (i == 1 ? new Color(1f, 0.82f, 0.35f, 1f) : new Color(0.72f, 0.45f, 1f, 1f));
                shardColor.a = active ? 0.98f : 0.62f;
                ApplyColor(rig.ShardRenderers[i], shardColor);
            }

            for (int i = 0; i < rig.Orbs.Length; i++)
            {
                float cycle = Mathf.Repeat(t * (active ? 0.32f : 0.20f) + i / (float)rig.Orbs.Length, 1f);
                float y = Mathf.Lerp(1.18f, 2.25f, cycle);
                float radius = 0.44f + 0.14f * (0.5f + 0.5f * Mathf.Sin(t * 0.8f + i * 2.0f));
                float angle = (i * (360f / rig.Orbs.Length) + t * (active ? 60f : 22f)) * Mathf.Deg2Rad;
                rig.Orbs[i].localPosition = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                float fade = Mathf.Sin(cycle * Mathf.PI);
                rig.Orbs[i].localScale = Vector3.one * ((0.032f + 0.022f * fade) * (active ? 1.15f : 1f));
                Color sparkColor = SparkTints[i % SparkTints.Length];
                sparkColor.a = (active ? 0.9f : 0.6f) * (0.2f + 0.8f * fade);
                ApplyColor(rig.OrbRenderers[i], sparkColor);
            }

            for (int i = 0; i < rig.Corners.Length; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f;
                float sz = (i & 2) == 0 ? -1f : 1f;
                Vector3 cornerPosition = new Vector3(sx * 0.82f, 1.98f, sz * 0.82f);
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 1.8f + i * 1.35f);
                rig.Corners[i].localPosition = cornerPosition;
                rig.Corners[i].localScale = new Vector3(0.065f, 0.10f, 0.065f) * (0.85f + 0.25f * pulse);
                rig.Corners[i].localRotation = Quaternion.Euler(0f, t * 25f + i * 50f, 0f);
                Color crystalColor = (i & 1) == 0 ? new Color(1f, 0.82f, 0.35f, 1f) : new Color(0.45f, 0.95f, 1f, 1f);
                crystalColor.a = Mathf.Clamp01((active ? 0.85f : 0.6f) + 0.15f * pulse);
                ApplyColor(rig.CornerRenderers[i], crystalColor);
                if (rig.CornerHalos[i] != null)
                {
                    rig.CornerHalos[i].localPosition = cornerPosition;
                    rig.CornerHalos[i].localScale = Vector3.one * (0.14f + 0.05f * pulse);
                }
                Color halo = crystalColor;
                halo.a = Mathf.Clamp01((active ? 0.22f : 0.14f) + 0.08f * pulse);
                ApplyColor(rig.CornerHaloRenderers[i], halo);
            }
        }

        private static bool TryGetViewPosition(out Vector3 position)
        {
            Camera camera = Camera.main;
            if (camera != null)
            {
                position = camera.transform.position;
                return true;
            }
            if (GameMain.mainPlayer != null)
            {
                position = GameMain.mainPlayer.position;
                return true;
            }
            position = Vector3.zero;
            return false;
        }

        private static bool TryGetEntity(PlanetFactory factory, int entityId, out EntityData entity)
        {
            entity = default(EntityData);
            if (factory == null || factory.entityPool == null || entityId <= 0 || entityId >= factory.entityPool.Length) return false;
            EntityData data = factory.entityPool[entityId];
            if (data.id != entityId) return false;
            entity = data;
            return true;
        }

        private static void RemoveRig(int entityId)
        {
            Rig rig;
            if (!Rigs.TryGetValue(entityId, out rig)) return;
            Rigs.Remove(entityId);
            if (rig != null && rig.Root != null) UnityEngine.Object.Destroy(rig.Root);
        }
    }
}
