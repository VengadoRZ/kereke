using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace StarterAssets.EditorTools
{
    /// <summary>
    /// Importa Assets/FX/timeframe_explosion.glb a una textura, material URP Unlit,
    /// 12 mallas nativas de Unity y el prefab Assets/Resources/FX/HE_Explosion.prefab.
    /// </summary>
    public static class ImportExplosionGlb
    {
        private const string GlbPath = "Assets/FX/timeframe_explosion.glb";
        private const string OutFolder = "Assets/Resources/FX";
        private const string MeshFolder = "Assets/Resources/FX/Meshes";
        private const string TexAssetPath = "Assets/Resources/FX/Explosion_Tex.png";
        private const string MatAssetPath = "Assets/Resources/FX/Explosion_Mat.mat";
        private const string PrefabAssetPath = "Assets/Resources/FX/HE_Explosion.prefab";

        [Serializable]
        private class GlbRoot
        {
            public GlbNode[] nodes;
            public GlbMesh[] meshes;
            public GlbAccessor[] accessors;
            public GlbBufferView[] bufferViews;
            public GlbImage[] images;
        }

        [Serializable]
        private class GlbNode
        {
            public string name;
            public int[] children;
            public float[] matrix;
            public float[] translation;
            public float[] rotation;
            public float[] scale;
            public int mesh = -1;
        }

        [Serializable]
        private class GlbMesh
        {
            public string name;
            public GlbPrimitive[] primitives;
        }

        [Serializable]
        private class GlbPrimitive
        {
            public GlbAttributes attributes;
            public int indices = -1;
        }

        [Serializable]
        private class GlbAttributes
        {
            public int POSITION = -1;
            public int NORMAL = -1;
            public int TEXCOORD_0 = -1;
        }

        [Serializable]
        private class GlbAccessor
        {
            public int bufferView = -1;
            public int byteOffset = 0;
            public int componentType = 0;
            public int count = 0;
            public string type;
        }

        [Serializable]
        private class GlbBufferView
        {
            public int buffer = 0;
            public int byteOffset = 0;
            public int byteLength = 0;
            public int byteStride = 0;
        }

        [Serializable]
        private class GlbImage
        {
            public int bufferView = -1;
            public string mimeType;
        }

        [MenuItem("Kereke/Import HE Explosion GLB")]
        public static string EnsureImported(bool forceRebuild = false)
        {
            if (!forceRebuild && AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath) != null)
            {
                return $"OK (cached): {PrefabAssetPath}";
            }

            if (!File.Exists(GlbPath))
            {
                return $"Missing GLB: {GlbPath}";
            }

            byte[] fileBytes = File.ReadAllBytes(GlbPath);
            if (fileBytes.Length < 20 || BitConverter.ToUInt32(fileBytes, 0) != 0x46546C67)
            {
                return "Invalid GLB magic header.";
            }

            int pos = 12;
            byte[] jsonBytes = null;
            byte[] binBytes = null;
            while (pos + 8 <= fileBytes.Length)
            {
                int chunkLen = BitConverter.ToInt32(fileBytes, pos);
                uint chunkType = BitConverter.ToUInt32(fileBytes, pos + 4);
                pos += 8;
                if (pos + chunkLen > fileBytes.Length) break;

                if (chunkType == 0x4E4F534A) // JSON
                {
                    jsonBytes = new byte[chunkLen];
                    Buffer.BlockCopy(fileBytes, pos, jsonBytes, 0, chunkLen);
                }
                else if (chunkType == 0x004E4942) // BIN
                {
                    binBytes = new byte[chunkLen];
                    Buffer.BlockCopy(fileBytes, pos, binBytes, 0, chunkLen);
                }
                pos += chunkLen;
            }

            if (jsonBytes == null || binBytes == null)
            {
                return "GLB missing JSON or BIN chunk.";
            }

            string json = Encoding.UTF8.GetString(jsonBytes);
            GlbRoot root = JsonUtility.FromJson<GlbRoot>(json);
            if (root == null || root.nodes == null || root.meshes == null)
            {
                return "Failed to parse GLB JSON.";
            }

            EnsureDir(OutFolder);
            EnsureDir(MeshFolder);

            // 1. Extract PNG Texture
            if (root.images != null && root.images.Length > 0 && root.images[0].bufferView >= 0)
            {
                var bv = root.bufferViews[root.images[0].bufferView];
                byte[] imgBytes = new byte[bv.byteLength];
                Buffer.BlockCopy(binBytes, bv.byteOffset, imgBytes, 0, bv.byteLength);
                File.WriteAllBytes(TexAssetPath, imgBytes);
                AssetDatabase.ImportAsset(TexAssetPath, ImportAssetOptions.ForceUpdate);
                var texImp = AssetImporter.GetAtPath(TexAssetPath) as TextureImporter;
                if (texImp != null)
                {
                    texImp.sRGBTexture = true;
                    texImp.alphaIsTransparency = true;
                    texImp.mipmapEnabled = true;
                    texImp.maxTextureSize = 1024;
                    texImp.SaveAndReimport();
                }
            }
            Texture2D expTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexAssetPath);

            // 2. Create URP Unlit Material (matches KHR_materials_unlit from GLB)
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");
            Material expMat = AssetDatabase.LoadAssetAtPath<Material>(MatAssetPath);
            if (expMat == null)
            {
                expMat = new Material(unlitShader);
                AssetDatabase.CreateAsset(expMat, MatAssetPath);
            }
            else
            {
                expMat.shader = unlitShader;
            }
            expMat.mainTexture = expTex;
            if (expMat.HasProperty("_BaseMap")) expMat.SetTexture("_BaseMap", expTex);
            if (expMat.HasProperty("_BaseColor")) expMat.SetColor("_BaseColor", Color.white);
            expMat.color = Color.white;
            EditorUtility.SetDirty(expMat);

            // 3. Collect frame_0 .. frame_11 transforms (ignoring the tiny 1e-10 visibility scale on Object_*)
            var parentMap = new int[root.nodes.Length];
            for (int i = 0; i < parentMap.Length; i++) parentMap[i] = -1;
            for (int i = 0; i < root.nodes.Length; i++)
            {
                var ch = root.nodes[i].children;
                if (ch == null) continue;
                for (int c = 0; c < ch.Length; c++)
                {
                    if (ch[c] >= 0 && ch[c] < parentMap.Length) parentMap[ch[c]] = i;
                }
            }

            var frameEntries = new List<(int FrameIdx, int MeshIdx, Matrix4x4 GltfWorld)>();
            for (int i = 0; i < root.nodes.Length; i++)
            {
                var n = root.nodes[i];
                if (n.mesh < 0 || n.mesh >= root.meshes.Length) continue;

                int frameNum = -1;
                Matrix4x4 world = Matrix4x4.identity;
                int cur = i;
                var chain = new List<int>();
                while (cur >= 0)
                {
                    chain.Add(cur);
                    string nName = root.nodes[cur].name ?? string.Empty;
                    if (nName.StartsWith("frame_", StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(nName.Substring(6), out int parsedFrame))
                    {
                        frameNum = parsedFrame;
                    }
                    cur = parentMap[cur];
                }

                for (int k = chain.Count - 1; k >= 0; k--)
                {
                    int nodeIdx = chain[k];
                    var cn = root.nodes[nodeIdx];
                    // Object_2, Object_7... solo usan scale 1e-10 como toggle de frame; para extraer el frame activo lo tomamos como escala 1
                    if ((cn.name ?? "").StartsWith("Object_", StringComparison.OrdinalIgnoreCase)) continue;
                    world = world * GetNodeLocalMatrix(cn);
                }

                frameEntries.Add((frameNum >= 0 ? frameNum : frameEntries.Count, n.mesh, world));
            }
            frameEntries.Sort((a, b) => a.FrameIdx.CompareTo(b.FrameIdx));

            // 4. First pass: decode vertices and compute union bounds across all 12 frames
            var rawFrames = new List<(Vector3[] Verts, Vector3[] Norms, Vector2[] Uvs, int[] Tris)>(frameEntries.Count);
            Bounds unionBounds = default;
            bool hasUnion = false;

            for (int f = 0; f < frameEntries.Count; f++)
            {
                var entry = frameEntries[f];
                var prim = root.meshes[entry.MeshIdx].primitives[0];
                Vector3[] posArr = ReadVec3(root, binBytes, prim.attributes.POSITION);
                Vector3[] normArr = prim.attributes.NORMAL >= 0 ? ReadVec3(root, binBytes, prim.attributes.NORMAL) : null;
                Vector2[] uvArr = prim.attributes.TEXCOORD_0 >= 0 ? ReadVec2(root, binBytes, prim.attributes.TEXCOORD_0) : null;
                int[] idxArr = ReadIndices(root, binBytes, prim.indices);

                var uVerts = new Vector3[posArr.Length];
                var uNorms = new Vector3[posArr.Length];
                var uUvs = new Vector2[posArr.Length];

                for (int v = 0; v < posArr.Length; v++)
                {
                    Vector3 gP = entry.GltfWorld.MultiplyPoint3x4(posArr[v]);
                    Vector3 uP = new Vector3(-gP.x, gP.y, gP.z);
                    uVerts[v] = uP;

                    if (normArr != null && v < normArr.Length)
                    {
                        Vector3 gN = entry.GltfWorld.MultiplyVector(normArr[v]).normalized;
                        uNorms[v] = new Vector3(-gN.x, gN.y, gN.z).normalized;
                    }
                    else
                    {
                        uNorms[v] = Vector3.up;
                    }

                    if (uvArr != null && v < uvArr.Length)
                    {
                        uUvs[v] = new Vector2(uvArr[v].x, 1f - uvArr[v].y);
                    }

                    if (!hasUnion) { unionBounds = new Bounds(uP, Vector3.zero); hasUnion = true; }
                    else unionBounds.Encapsulate(uP);
                }

                // Flip triangle winding due to X mirror (-gx, gy, gz)
                var uTris = new int[idxArr.Length];
                for (int t = 0; t + 2 < idxArr.Length; t += 3)
                {
                    uTris[t] = idxArr[t];
                    uTris[t + 1] = idxArr[t + 2];
                    uTris[t + 2] = idxArr[t + 1];
                }

                rawFrames.Add((uVerts, uNorms, uUvs, uTris));
            }

            // Normalize: center X/Z at 0, place lowest base at Y = 0, scale max extent to ~4.2m
            float maxExtent = Mathf.Max(unionBounds.size.x, Mathf.Max(unionBounds.size.y, unionBounds.size.z));
            float normScale = maxExtent > 1e-4f ? (4.2f / maxExtent) : 1f;
            Vector3 pivotShift = new Vector3(unionBounds.center.x, unionBounds.min.y, unionBounds.center.z);

            var meshAssets = new Mesh[rawFrames.Count];
            for (int f = 0; f < rawFrames.Count; f++)
            {
                var rf = rawFrames[f];
                for (int v = 0; v < rf.Verts.Length; v++)
                {
                    rf.Verts[v] = (rf.Verts[v] - pivotShift) * normScale;
                }

                var m = new Mesh { name = $"Explosion_Frame_{f:D2}" };
                if (rf.Verts.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.vertices = rf.Verts;
                m.normals = rf.Norms;
                m.uv = rf.Uvs;
                m.triangles = rf.Tris;
                m.RecalculateBounds();

                string mPath = $"{MeshFolder}/Explosion_Frame_{f:D2}.asset";
                Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(mPath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(m, existing);
                    EditorUtility.SetDirty(existing);
                    UnityEngine.Object.DestroyImmediate(m);
                    meshAssets[f] = existing;
                }
                else
                {
                    AssetDatabase.CreateAsset(m, mPath);
                    meshAssets[f] = m;
                }
            }

            // 5. Build Prefab
            var go = new GameObject("HE_Explosion");
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = meshAssets.Length > 0 ? meshAssets[0] : null;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = expMat;
            var fx = go.AddComponent<TimeframeExplosionFX>();
            fx.frames = meshAssets;
            fx.explosionMaterial = expMat;
            fx.frameDuration = 0.075f;
            fx.targetScale = 1.55f;

            PrefabUtility.SaveAsPrefabAsset(go, PrefabAssetPath);
            UnityEngine.Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return $"Imported {meshAssets.Length} frames -> {PrefabAssetPath} (rawSize={unionBounds.size}, scale={normScale:F3})";
        }

        private static Matrix4x4 GetNodeLocalMatrix(GlbNode n)
        {
            if (n.matrix != null && n.matrix.Length == 16)
            {
                var m = new Matrix4x4();
                for (int col = 0; col < 4; col++)
                {
                    m.SetColumn(col, new Vector4(n.matrix[col * 4], n.matrix[col * 4 + 1], n.matrix[col * 4 + 2], n.matrix[col * 4 + 3]));
                }
                return m;
            }
            Vector3 t = (n.translation != null && n.translation.Length == 3) ? new Vector3(n.translation[0], n.translation[1], n.translation[2]) : Vector3.zero;
            Quaternion r = (n.rotation != null && n.rotation.Length == 4) ? new Quaternion(n.rotation[0], n.rotation[1], n.rotation[2], n.rotation[3]) : Quaternion.identity;
            Vector3 s = (n.scale != null && n.scale.Length == 3) ? new Vector3(n.scale[0], n.scale[1], n.scale[2]) : Vector3.one;
            return Matrix4x4.TRS(t, r, s);
        }

        private static Vector3[] ReadVec3(GlbRoot root, byte[] bin, int accIdx)
        {
            var acc = root.accessors[accIdx];
            var bv = root.bufferViews[acc.bufferView];
            int stride = bv.byteStride > 0 ? bv.byteStride : 12;
            int baseOff = bv.byteOffset + acc.byteOffset;
            var arr = new Vector3[acc.count];
            for (int i = 0; i < acc.count; i++)
            {
                int o = baseOff + i * stride;
                arr[i] = new Vector3(
                    BitConverter.ToSingle(bin, o),
                    BitConverter.ToSingle(bin, o + 4),
                    BitConverter.ToSingle(bin, o + 8));
            }
            return arr;
        }

        private static Vector2[] ReadVec2(GlbRoot root, byte[] bin, int accIdx)
        {
            var acc = root.accessors[accIdx];
            var bv = root.bufferViews[acc.bufferView];
            int stride = bv.byteStride > 0 ? bv.byteStride : 8;
            int baseOff = bv.byteOffset + acc.byteOffset;
            var arr = new Vector2[acc.count];
            for (int i = 0; i < acc.count; i++)
            {
                int o = baseOff + i * stride;
                arr[i] = new Vector2(
                    BitConverter.ToSingle(bin, o),
                    BitConverter.ToSingle(bin, o + 4));
            }
            return arr;
        }

        private static int[] ReadIndices(GlbRoot root, byte[] bin, int accIdx)
        {
            var acc = root.accessors[accIdx];
            var bv = root.bufferViews[acc.bufferView];
            int baseOff = bv.byteOffset + acc.byteOffset;
            var arr = new int[acc.count];
            bool isU16 = acc.componentType == 5123;
            bool isU8 = acc.componentType == 5121;
            int step = isU16 ? 2 : (isU8 ? 1 : 4);
            for (int i = 0; i < acc.count; i++)
            {
                int o = baseOff + i * step;
                arr[i] = isU16 ? BitConverter.ToUInt16(bin, o) : (isU8 ? bin[o] : (int)BitConverter.ToUInt32(bin, o));
            }
            return arr;
        }

        private static void EnsureDir(string path)
        {
            if (Directory.Exists(path)) return;
            Directory.CreateDirectory(path);
        }
    }
}
