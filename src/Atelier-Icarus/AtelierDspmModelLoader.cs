using System;
using System.IO;
using System.Reflection;
using System.Text;
using DSPCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace AtelierIcarus
{
    /// <summary>
    /// Optional zero-AssetBundle model hook for Atelier-Icarus buildings. Reads the DSPM v1 binary
    /// (<c>Assets/Models/&lt;modelKey&gt;/&lt;modelKey&gt;.dspm</c>, with embedded-resource fallback) plus PBR PNGs
    /// (albedo sRGB, ms linear, normal linear, emission sRGB). When no model file exists it silently keeps the
    /// vanilla cloned prefab (2101 looked model, colliders, storage and power flags all untouched).
    /// </summary>
    public static class AtelierDspmModelLoader
    {
        public const string ResourcePrefix = "AtelierIcarus.Model.";
        private const uint ExpectedVersion = 1;
        private sealed class DspmMesh
        {
            public Mesh Mesh;
            public int[] MaterialSlots;
            public Bounds Bounds;
        }

        public static string LastStatus { get; private set; } = "not-run";

        public static bool TryApplyBuildingModel(PrefabDesc prefab, string modelKey)
        {
            if (prefab == null || string.IsNullOrEmpty(modelKey)) { LastStatus = "invalid-args"; return false; }
            Material fallbackTemplate = null;
            if (prefab.lodMaterials != null && prefab.lodMaterials.Length > 0 && prefab.lodMaterials[0] != null && prefab.lodMaterials[0].Length > 0)
                fallbackTemplate = prefab.lodMaterials[0][0];
            if (fallbackTemplate == null) { LastStatus = "no-template-material"; return false; }
            Material template = FindStaticPbrTemplate(fallbackTemplate);

            string dir = Path.Combine(PluginDirectory(), "Assets", "Models", modelKey);
            string path = Path.Combine(dir, modelKey + ".dspm");
            if (!File.Exists(path) && EmbeddedStream(ResourcePrefix + modelKey + ".dspm") == null)
            {
                LastStatus = "missing:" + modelKey;
                return false; // silent: keep the original 2101 model
            }
            try
            {
                DspmMesh dspm;
                if (File.Exists(path))
                {
                    using (FileStream fs = File.OpenRead(path)) dspm = ParseMesh(fs, modelKey);
                }
                else
                {
                    using (Stream rs = EmbeddedStream(ResourcePrefix + modelKey + ".dspm")) dspm = ParseMesh(rs, modelKey);
                }

                Texture2D albedo = LoadTexture(dir, modelKey, "albedo", false);
                Texture2D ms = LoadTexture(dir, modelKey, "ms", true);
                Texture2D normal = LoadTexture(dir, modelKey, "normal", true);
                Texture2D emission = LoadTexture(dir, modelKey, "emission", false);

                int submeshCount = Mathf.Max(1, dspm.MaterialSlots == null ? 1 : dspm.MaterialSlots.Length);
                var mats = new Material[submeshCount];
                var bySlot = new System.Collections.Generic.Dictionary<int, Material>();
                for (int i = 0; i < submeshCount; i++)
                {
                    int slot = dspm.MaterialSlots != null && i < dspm.MaterialSlots.Length ? dspm.MaterialSlots[i] : 0;
                    Material mat;
                    if (!bySlot.TryGetValue(slot, out mat))
                    {
                        mat = BuildMaterial(template, modelKey + "-mat" + slot, albedo, ms, normal, emission);
                        bySlot[slot] = mat;
                    }
                    mats[i] = mat;
                }

                // Replace only the visual payload; colliders, storage and power fields stay as configured by the clone.
                prefab.lodCount = 1;
                prefab.lodMeshes = new Mesh[4] { dspm.Mesh, null, null, null };
                prefab.lodMaterials = new Material[4][] { mats, null, null, null };
                prefab.lodBlueprintMaterials = new Material[4][] { mats, null, null, null };
                prefab.lodVertas = new VertaBuffer[4];
                prefab.mesh = dspm.Mesh;
                prefab.meshes = new Mesh[] { dspm.Mesh };
                prefab.materials = (Material[])mats.Clone();
                prefab.lodDistances = new float[] { 300f, 300f, 300f, 300f };
                prefab.lodSubmeshIgnores = new bool[4][] { new bool[submeshCount], null, null, null };
                prefab.cullingHeight = Mathf.Max(2.5f, dspm.Bounds.size.y * 1.15f);
                float roughWidth = Mathf.Max(dspm.Bounds.size.x, dspm.Bounds.size.z);
                prefab.roughWidth = roughWidth;
                prefab.roughHeight = dspm.Bounds.size.y;

                LastStatus = "applied:" + modelKey + ";vertices=" + dspm.Mesh.vertexCount + ";submeshes=" + submeshCount + ";bounds=" + dspm.Bounds.size.x.ToString("0.###") + "x" + dspm.Bounds.size.y.ToString("0.###") + "x" + dspm.Bounds.size.z.ToString("0.###");
                AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [DspmModelLoader] " + LastStatus);
                return true;
            }
            catch (Exception ex)
            {
                LastStatus = "error:" + modelKey + ":" + ex.GetType().Name + ":" + ex.Message;
                AtelierIcarusPlugin.RuntimeLog?.LogWarning("[Atelier-Icarus] [DspmModelLoader] failed, keeping vanilla 2101 model: " + LastStatus);
                return false;
            }
        }

        private static string PluginDirectory()
        {
            try
            {
                string loc = typeof(AtelierDspmModelLoader).Assembly.Location;
                if (!string.IsNullOrEmpty(loc)) return Path.GetDirectoryName(loc);
            }
            catch (Exception) { }
            return AppDomain.CurrentDomain.BaseDirectory;
        }

        private static DspmMesh ParseMesh(Stream stream, string meshName)
        {
            if (stream == null) throw new InvalidDataException("Missing DSPM stream for " + meshName);
            using (var br = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true))
            {
                byte[] magic = br.ReadBytes(4);
                if (magic.Length != 4 || magic[0] != 'D' || magic[1] != 'S' || magic[2] != 'P' || magic[3] != 'M')
                    throw new InvalidDataException("Invalid DSPM magic for " + meshName);
                uint version = br.ReadUInt32();
                if (version != ExpectedVersion) throw new InvalidDataException("Unsupported DSPM version " + version + " for " + meshName);
                uint lodCount = br.ReadUInt32();
                if (lodCount == 0) throw new InvalidDataException("DSPM has zero LODs: " + meshName);
                var bmin = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var bmax = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var bounds = new Bounds((bmin + bmax) * 0.5f, bmax - bmin);
                uint vertexCount = br.ReadUInt32();
                uint submeshCount = br.ReadUInt32();
                if (vertexCount == 0 || vertexCount > 2000000) throw new InvalidDataException("Invalid DSPM vertex count " + vertexCount);
                if (submeshCount == 0 || submeshCount > 1024) throw new InvalidDataException("Invalid DSPM submesh count " + submeshCount);

                var positions = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++) positions[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var normals = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++) normals[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var tangents = new Vector4[vertexCount];
                for (int i = 0; i < vertexCount; i++) tangents[i] = new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var uv0 = new Vector2[vertexCount];
                for (int i = 0; i < vertexCount; i++) uv0[i] = new Vector2(br.ReadSingle(), br.ReadSingle());

                var matSlots = new int[submeshCount];
                var subIndices = new int[submeshCount][];
                for (int sm = 0; sm < submeshCount; sm++)
                {
                    matSlots[sm] = (int)br.ReadUInt32();
                    uint idxCount = br.ReadUInt32();
                    if (idxCount > 30000000) throw new InvalidDataException("Invalid DSPM index count " + idxCount);
                    var tris = new int[idxCount];
                    for (int j = 0; j < idxCount; j++) tris[j] = (int)br.ReadUInt32();
                    subIndices[sm] = tris;
                }

                var mesh = new Mesh
                {
                    name = meshName,
                    indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                    vertices = positions,
                    normals = normals,
                    tangents = tangents,
                    uv = uv0,
                    subMeshCount = (int)submeshCount,
                };
                for (int sm = 0; sm < submeshCount; sm++) mesh.SetTriangles(subIndices[sm], sm, calculateBounds: false);
                mesh.RecalculateBounds();
                mesh.bounds = bounds;
                mesh.UploadMeshData(markNoLongerReadable: false);
                return new DspmMesh { Mesh = mesh, MaterialSlots = matSlots, Bounds = bounds };
            }
        }

        /// <summary>
        /// Finds a non-Storage "PBR Standard" material from a static (no Verta animation) vanilla model, so the
        /// cloned template renders with DSP's standard PBR shader instead of the storage-specific shader.
        /// Pass 1 prefers a material that also exposes _EmissionColor; pass 2 accepts any non-Storage PBR Standard
        /// material; the final fallback is the prefab's own material.
        /// </summary>
        private static Material FindStaticPbrTemplate(Material fallback)
        {
            if (LDB.models == null || LDB.models.dataArray == null) return fallback;
            int[] preferred = new[] { 44, 53, 52, 46, 65, 35 };
            for (int pass = 0; pass < 2; pass++)
            {
                bool requireEmissionColor = pass == 0;
                for (int p = 0; p < preferred.Length; p++)
                {
                    Material hit = ExtractStaticPbrMaterial(LDB.models.Select(preferred[p]), requireEmissionColor);
                    if (hit != null) return hit;
                }
                ModelProto[] arr = LDB.models.dataArray;
                for (int i = 0; i < arr.Length; i++)
                {
                    Material hit = ExtractStaticPbrMaterial(arr[i], requireEmissionColor);
                    if (hit != null) return hit;
                }
            }
            return fallback;
        }

        private static Material ExtractStaticPbrMaterial(ModelProto mp, bool requireEmissionColor)
        {
            if (mp == null || mp.prefabDesc == null) return null;
            PrefabDesc d = mp.prefabDesc;
            if (d.lodCount <= 0 || d.lodMaterials == null || d.lodMaterials.Length == 0 || d.lodMaterials[0] == null || d.lodMaterials[0].Length == 0) return null;
            if (d.lodVertas != null && d.lodVertas.Length > 0 && d.lodVertas[0] != null) return null;
            Material[] mats = d.lodMaterials[0];
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || m.shader == null) continue;
                if (m.shader.name.IndexOf("PBR Standard", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (m.shader.name.IndexOf("Storage", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (requireEmissionColor && !m.HasProperty("_EmissionColor")) continue;
                return m;
            }
            return null;
        }

        private static Material BuildMaterial(Material template, string name, Texture2D albedo, Texture2D ms, Texture2D normal, Texture2D emission)
        {
            // Clone keeps DSP's instanced shader setup (and _ENABLE_VFINST) rather than creating a new shader lookup.
            var mat = new Material(template) { name = name };
            if (albedo != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            if (ms != null && mat.HasProperty("_MS_Tex")) mat.SetTexture("_MS_Tex", ms);
            if (normal != null && mat.HasProperty("_NormalTex")) mat.SetTexture("_NormalTex", normal);
            if (emission != null && mat.HasProperty("_EmissionTex")) mat.SetTexture("_EmissionTex", emission);
            if (mat.HasProperty("_EmissionSwitch")) mat.SetFloat("_EmissionSwitch", emission != null ? 1f : 0f);
            if (mat.HasProperty("_EmissionMultiplier")) mat.SetFloat("_EmissionMultiplier", emission != null ? 2.2f : 1f);
            if (emission != null && mat.HasProperty("_EmissionMask")) mat.SetColor("_EmissionMask", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission != null ? new Color(2.2f, 2.2f, 2.2f, 1f) : Color.black);
            mat.DisableKeyword("ENABLE_VERTA");
            mat.EnableKeyword("_ENABLE_VFINST");
            if (emission != null) mat.EnableKeyword("_EMISSION");
            AtelierIcarusPlugin.RuntimeLog?.LogInfo("[Atelier-Icarus] [DspmModelLoader] mat=" + name + ";shader=" + (mat.shader != null ? mat.shader.name : "null") + ";hasColor=" + mat.HasProperty("_Color") + ";hasEmColor=" + mat.HasProperty("_EmissionColor") + ";hasEmSwitch=" + mat.HasProperty("_EmissionSwitch") + ";hasEmTex=" + mat.HasProperty("_EmissionTex") + ";hasNormal=" + mat.HasProperty("_NormalTex") + ";hasMs=" + mat.HasProperty("_MS_Tex"));
            return mat;
        }

        private static Texture2D LoadTexture(string dir, string modelKey, string name, bool linear)
        {
            string path = Path.Combine(dir, name + ".png");
            Texture2D tex = null;
            if (File.Exists(path))
            {
                tex = DecodeTexture(File.ReadAllBytes(path), name, linear);
            }
            else
            {
                using (Stream rs = EmbeddedStream(ResourcePrefix + modelKey + "." + name + ".png"))
                {
                    if (rs != null)
                    {
                        using (var ms = new MemoryStream())
                        {
                            rs.CopyTo(ms);
                            tex = DecodeTexture(ms.ToArray(), name, linear);
                        }
                    }
                }
            }
            if (tex != null) tex.name = modelKey + "-" + name;
            return tex;
        }

        private static Texture2D DecodeTexture(byte[] bytes, string name, bool linear)
        {
            // _MS_Tex and _NormalTex must be linear; albedo and emission are sRGB.
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true, linear: linear);
            tex.name = name;
            if (!ImageConversion.LoadImage(tex, bytes, markNonReadable: false))
            {
                UnityEngine.Object.Destroy(tex);
                throw new InvalidDataException("Failed to decode PNG texture: " + name);
            }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            if (name == "normal") { FixNormalForDsp(tex); return tex; }
            if (name == "ms") { FixMsForDsp(tex); return tex; }
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            return tex;
        }

        /// <summary>
        /// Unity DX11 UnpackNormal reads A as X and G as Y. The source normal textures carry
        /// R=X, G=Y, B=Z, A=1, so copy X into A while keeping R/G/B intact: AG, RG and RGB
        /// unpacking paths then all agree.
        /// </summary>
        private static void FixNormalForDsp(Texture2D tex)
        {
            Color32[] px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i].a = px[i].r;
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
        }

        /// <summary>
        /// _MS_Tex layout is R = Metallic, A = Smoothness; the source PNGs leave G/B as stray
        /// 247 values, so zero G and B while keeping R and A.
        /// </summary>
        private static void FixMsForDsp(Texture2D tex)
        {
            Color32[] px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++) { px[i].g = 0; px[i].b = 0; }
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
        }

        private static Stream EmbeddedStream(string resourceName)
        {
            try
            {
                Assembly asm = typeof(AtelierDspmModelLoader).Assembly;
                return asm.GetManifestResourceStream(resourceName);
            }
            catch (Exception) { return null; }
        }
    }
}
