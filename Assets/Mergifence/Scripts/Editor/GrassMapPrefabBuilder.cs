using System;
using System.Collections.Generic;
using System.IO;
using Mergifence.Battle3D;
using UnityEditor;
using UnityEngine;

namespace Mergifence.Editor
{
    /// <summary>
    /// 고화질 3D 잔디 전장 Prefab 자동 생성기:
    /// - 단순 잔디 텍스처 + 3옥타브 셰이더 색감 변화 + 구름 햇살 얼룩 + 지평선 안개
    /// - 3,200 다발 바람에 흩날리는 3D 잔디 + 간간이 핀 들꽃
    /// - 얇고 은은한 검은 반투명 설치 구역 오버레이
    /// - 외곽 듬성듬성한 나무 + 바위 + 접지 소프트 그림자 + 원경 완만한 언덕
    /// </summary>
    public static class GrassMapPrefabBuilder
    {
        public const string MapDir = "Assets/Mergifence/Map";
        public const string TexDir = MapDir + "/Textures";
        public const string MeshDir = MapDir + "/Meshes";
        public const string MatDir = MapDir + "/Materials";
        public const string PrefabPath = MapDir + "/MergifenceGrassMap.prefab";

        private const string SimpleGrassTexPath = TexDir + "/SimpleGrassTex.png";
        private const string GrassBladesMeshPath = MeshDir + "/GrassBladesField.asset";
        private const string PineMeshPath = MeshDir + "/PineTreeFoliage.asset";
        private const string OakMeshPath = MeshDir + "/OakTreeFoliage.asset";
        private const string TrunkMeshPath = MeshDir + "/TreeTrunk.asset";
        private const string RockMeshPath = MeshDir + "/MeadowRock.asset";
        private const string HillMeshPath = MeshDir + "/DistantHill.asset";

        [MenuItem("Mergifence/Rebuild 3D Grass Map Prefab")]
        public static GameObject BuildOrUpdateMapPrefab()
        {
            EnsureFolder(MapDir);
            EnsureFolder(TexDir);
            EnsureFolder(MeshDir);
            EnsureFolder(MatDir);

            Texture2D simpleGrassTex = CreateSimpleGrassTexturePng();

            Mesh grassFieldMesh = SaveMeshAsset(BuildSwayingGrassFieldMesh(), GrassBladesMeshPath);
            Mesh pineFoliageMesh = SaveMeshAsset(BuildPineFoliageMesh(), PineMeshPath);
            Mesh oakFoliageMesh = SaveMeshAsset(BuildOakFoliageMesh(), OakMeshPath);
            Mesh trunkMesh = SaveMeshAsset(BuildTrunkMesh(), TrunkMeshPath);
            Mesh rockMesh = SaveMeshAsset(BuildRockMesh(), RockMeshPath);
            Mesh hillMesh = SaveMeshAsset(BuildHillMesh(), HillMeshPath);

            Material groundMat = CreateOrUpdateMaterial(
                MatDir + "/GrassGroundMat.mat",
                "Mergifence/GrassGroundDetail",
                mat =>
                {
                    mat.SetTexture("_MainTex", simpleGrassTex);
                    mat.SetFloat("_TexScale", 0.20f);
                    mat.SetColor("_ColorBase", new Color(0.50f, 0.72f, 0.28f, 1f));
                    mat.SetColor("_ColorWarm", new Color(0.68f, 0.83f, 0.34f, 1f));
                    mat.SetColor("_ColorCool", new Color(0.34f, 0.56f, 0.22f, 1f));
                    mat.SetColor("_ColorSoil", new Color(0.56f, 0.58f, 0.30f, 1f));
                    mat.SetColor("_HorizonColor", new Color(0.68f, 0.84f, 0.88f, 1f));
                    mat.SetFloat("_MacroScale", 0.036f);
                    mat.SetFloat("_MidScale", 0.125f);
                    mat.SetFloat("_MicroScale", 1.75f);
                    mat.SetFloat("_VariationStrength", 0.88f);
                    mat.SetFloat("_CloudSpeed", 0.22f);
                    mat.SetFloat("_CloudStrength", 0.13f);
                    mat.SetFloat("_VignetteRadius", 48f);
                });

            Material windGrassMat = CreateOrUpdateMaterial(
                MatDir + "/WindGrassMat.mat",
                "Mergifence/WindGrass3D",
                mat =>
                {
                    mat.SetColor("_RootColor", new Color(0.31f, 0.50f, 0.18f, 1f));
                    mat.SetColor("_TipColor", new Color(0.68f, 0.85f, 0.33f, 1f));
                    mat.SetColor("_TipWarm", new Color(0.87f, 0.94f, 0.42f, 1f));
                    mat.SetColor("_FlowerColorA", new Color(1.0f, 0.94f, 0.52f, 1f));
                    mat.SetColor("_FlowerColorB", new Color(0.98f, 0.98f, 0.94f, 1f));
                    mat.SetFloat("_WindSpeed", 2.15f);
                    mat.SetFloat("_WindStrength", 0.25f);
                    mat.SetFloat("_GustScale", 0.15f);
                    mat.SetVector("_WindDir", new Vector4(0.86f, 0f, 0.51f, 0f));
                });

            Material blueZoneMat = CreateOrUpdateMaterial(
                MatDir + "/BluePlacementZoneMat.mat",
                "Mergifence/PlacementZoneOverlay",
                mat =>
                {
                    mat.SetColor("_FillColor", new Color(0.05f, 0.07f, 0.05f, 0.15f));
                    mat.SetColor("_BorderColor", new Color(0.08f, 0.10f, 0.08f, 0.36f));
                    mat.SetFloat("_BorderWidth", 0.0030f);
                    mat.SetFloat("_GridScale", 14.0f);
                    mat.SetFloat("_GridOpacity", 0.032f);
                });

            Material shadowMat = CreateOrUpdateMaterial(
                MatDir + "/SoftContactShadowMat.mat",
                "Mergifence/SoftContactShadow",
                mat =>
                {
                    mat.enableInstancing = true;
                    mat.SetColor("_ShadowColor", new Color(0.05f, 0.12f, 0.04f, 0.44f));
                });

            Material dividerMat = CreateOrUpdateMaterial(
                MatDir + "/CenterDividerMat.mat",
                "Mergifence/LowPolyPropLit",
                mat =>
                {
                    mat.enableInstancing = true;
                    mat.SetColor("_BaseColor", new Color(0.95f, 0.96f, 0.82f, 1f));
                    mat.SetColor("_ShadowColor", new Color(0.80f, 0.84f, 0.68f, 1f));
                    mat.SetFloat("_SwayAmount", 0f);
                });

            Material trunkMat = CreateOrUpdateMaterial(
                MatDir + "/TreeTrunkMat.mat",
                "Mergifence/LowPolyPropLit",
                mat =>
                {
                    mat.enableInstancing = true;
                    mat.SetColor("_BaseColor", new Color(0.46f, 0.31f, 0.19f, 1f));
                    mat.SetColor("_ShadowColor", new Color(0.22f, 0.14f, 0.10f, 1f));
                    mat.SetColor("_RimColor", new Color(0.68f, 0.52f, 0.36f, 1f));
                    mat.SetFloat("_SwayAmount", 0f);
                });

            Material pineDarkMat = CreateOrUpdateMaterial(
                MatDir + "/TreePineDarkMat.mat",
                "Mergifence/LowPolyPropLit",
                mat =>
                {
                    mat.enableInstancing = true;
                    mat.SetColor("_BaseColor", new Color(0.24f, 0.48f, 0.22f, 1f));
                    mat.SetColor("_ShadowColor", new Color(0.11f, 0.24f, 0.15f, 1f));
                    mat.SetColor("_RimColor", new Color(0.66f, 0.88f, 0.48f, 1f));
                    mat.SetFloat("_SwayAmount", 0.06f);
                });

            Material pineMidMat = CreateOrUpdateMaterial(
                MatDir + "/TreePineMidMat.mat",
                "Mergifence/LowPolyPropLit",
                mat =>
                {
                    mat.enableInstancing = true;
                    mat.SetColor("_BaseColor", new Color(0.34f, 0.58f, 0.24f, 1f));
                    mat.SetColor("_ShadowColor", new Color(0.15f, 0.30f, 0.16f, 1f));
                    mat.SetColor("_RimColor", new Color(0.76f, 0.92f, 0.52f, 1f));
                    mat.SetFloat("_SwayAmount", 0.065f);
                });

            Material oakMat = CreateOrUpdateMaterial(
                MatDir + "/TreeOakMat.mat",
                "Mergifence/LowPolyPropLit",
                mat =>
                {
                    mat.enableInstancing = true;
                    mat.SetColor("_BaseColor", new Color(0.46f, 0.67f, 0.25f, 1f));
                    mat.SetColor("_ShadowColor", new Color(0.19f, 0.34f, 0.16f, 1f));
                    mat.SetColor("_RimColor", new Color(0.86f, 0.95f, 0.54f, 1f));
                    mat.SetFloat("_SwayAmount", 0.055f);
                });

            Material rockMat = CreateOrUpdateMaterial(
                MatDir + "/MeadowRockMat.mat",
                "Mergifence/LowPolyPropLit",
                mat =>
                {
                    mat.enableInstancing = true;
                    mat.SetColor("_BaseColor", new Color(0.64f, 0.67f, 0.62f, 1f));
                    mat.SetColor("_ShadowColor", new Color(0.34f, 0.38f, 0.39f, 1f));
                    mat.SetColor("_RimColor", new Color(0.86f, 0.89f, 0.84f, 1f));
                    mat.SetFloat("_SwayAmount", 0f);
                });

            Material hillMat = CreateOrUpdateMaterial(
                MatDir + "/DistantHillMat.mat",
                "Mergifence/LowPolyPropLit",
                mat =>
                {
                    mat.enableInstancing = true;
                    mat.SetColor("_BaseColor", new Color(0.44f, 0.66f, 0.32f, 1f));
                    mat.SetColor("_ShadowColor", new Color(0.26f, 0.44f, 0.26f, 1f));
                    mat.SetColor("_RimColor", new Color(0.74f, 0.88f, 0.62f, 1f));
                    mat.SetFloat("_SwayAmount", 0f);
                });

            var root = new GameObject("MergifenceGrassMap");
            try
            {
                // 1. 넓은 잔디 바닥
                var ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ground.name = "GrassField";
                ground.transform.SetParent(root.transform, false);
                ground.transform.localPosition = Vector3.zero;
                ground.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ground.transform.localScale = new Vector3(240f, 240f, 1f);
                UnityEngine.Object.DestroyImmediate(ground.GetComponent<Collider>());
                ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

                // 2. 바람에 흩날리는 3D 잔디 + 들꽃 레이어
                var windGrassGo = new GameObject("WindGrass3DLayer");
                windGrassGo.transform.SetParent(root.transform, false);
                windGrassGo.AddComponent<MeshFilter>().sharedMesh = grassFieldMesh;
                var grassMr = windGrassGo.AddComponent<MeshRenderer>();
                grassMr.sharedMaterial = windGrassMat;
                grassMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                grassMr.receiveShadows = false;

                // 3. 얇고 은은한 검은 반투명 설치 공간 표시
                float blueWidth = TabsBattlefield3D.BlueMaxX - TabsBattlefield3D.BlueMinX;
                float fieldDepth = TabsBattlefield3D.FieldMaxZ - TabsBattlefield3D.FieldMinZ;
                float blueCenterX = (TabsBattlefield3D.BlueMinX + TabsBattlefield3D.BlueMaxX) * 0.5f;
                float fieldCenterZ = (TabsBattlefield3D.FieldMinZ + TabsBattlefield3D.FieldMaxZ) * 0.5f;

                var zoneGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                zoneGo.name = "BluePlacementZone";
                zoneGo.transform.SetParent(root.transform, false);
                zoneGo.transform.localPosition = new Vector3(blueCenterX, 0.04f, fieldCenterZ);
                zoneGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                zoneGo.transform.localScale = new Vector3(blueWidth, fieldDepth, 1f);
                UnityEngine.Object.DestroyImmediate(zoneGo.GetComponent<Collider>());
                var zoneMr = zoneGo.GetComponent<MeshRenderer>();
                zoneMr.sharedMaterial = blueZoneMat;
                zoneMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // 4. 중앙 진영 경계선
                var divider = GameObject.CreatePrimitive(PrimitiveType.Cube);
                divider.name = "CenterDivider";
                divider.transform.SetParent(root.transform, false);
                divider.transform.localPosition = new Vector3(0f, 0.02f, fieldCenterZ);
                divider.transform.localScale = new Vector3(0.11f, 0.02f, fieldDepth + 0.6f);
                UnityEngine.Object.DestroyImmediate(divider.GetComponent<Collider>());
                divider.GetComponent<MeshRenderer>().sharedMaterial = dividerMat;

                // 5. 외곽 듬성듬성한 나무 + 바위 + 접지 그림자 + 원경 언덕
                var envRoot = new GameObject("OuterTreesAndRocks");
                envRoot.transform.SetParent(root.transform, false);
                PopulateSparseOuterEnvironment(envRoot.transform, pineFoliageMesh, oakFoliageMesh, trunkMesh, rockMesh, hillMesh,
                    trunkMat, new[] { pineDarkMat, pineMidMat }, oakMat, rockMat, hillMat, shadowMat);

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Texture2D CreateSimpleGrassTexturePng()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float softWave = Mathf.Sin(u * Mathf.PI * 2f) * Mathf.Cos(v * Mathf.PI * 2f) * 0.03f;
                    float subtleGrain = (Hash2D(x, y) - 0.5f) * 0.065f;
                    float val = Mathf.Clamp01(0.92f + softWave + subtleGrain);
                    pixels[y * size + x] = new Color(val, val, val, 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            File.WriteAllBytes(SimpleGrassTexPath, png);
            AssetDatabase.ImportAsset(SimpleGrassTexPath, ImportAssetOptions.ForceSynchronousImport);

            if (AssetImporter.GetAtPath(SimpleGrassTexPath) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(SimpleGrassTexPath);
        }

        private static Mesh BuildSwayingGrassFieldMesh()
        {
            var rng = new System.Random(20261127);
            const int tuftCount = 3200;
            const int bladesPerTuft = 3;

            var verts = new List<Vector3>(tuftCount * bladesPerTuft * 5);
            var norms = new List<Vector3>(tuftCount * bladesPerTuft * 5);
            var cols = new List<Color>(tuftCount * bladesPerTuft * 5);
            var tris = new List<int>(tuftCount * bladesPerTuft * 9);

            for (int t = 0; t < tuftCount; t++)
            {
                float cx = (float)(rng.NextDouble() * 124.0 - 62.0);
                float cz = (float)(rng.NextDouble() * 84.0 - 42.0);

                float cluster = Mathf.Sin(cx * 0.12f) * Mathf.Cos(cz * 0.14f) + Mathf.Sin((cx + cz) * 0.08f) * 0.55f;
                if (cluster < -0.58f && rng.NextDouble() < 0.60) continue;

                bool insideArena = cx >= TabsBattlefield3D.BlueMinX - 1f && cx <= -TabsBattlefield3D.BlueMinX + 1f
                                && cz >= TabsBattlefield3D.FieldMinZ - 1f && cz <= TabsBattlefield3D.FieldMaxZ + 1f;

                float baseHeight = insideArena
                    ? Mathf.Lerp(0.24f, 0.44f, (float)rng.NextDouble())
                    : Mathf.Lerp(0.34f, 0.66f, (float)rng.NextDouble());
                float seed = (float)rng.NextDouble();
                float flowerFlag = (!insideArena && rng.NextDouble() < 0.11) || (insideArena && rng.NextDouble() < 0.03) ? 1f : 0f;

                for (int b = 0; b < bladesPerTuft; b++)
                {
                    float ang = (b * 2.094f) + (float)rng.NextDouble() * 0.9f;
                    float offsetR = (float)rng.NextDouble() * 0.24f;
                    float bx = cx + Mathf.Cos(ang) * offsetR;
                    float bz = cz + Mathf.Sin(ang) * offsetR;

                    float h = baseHeight * Mathf.Lerp(0.75f, 1.24f, (float)rng.NextDouble());
                    float halfW = h * 0.14f;
                    float lean = h * Mathf.Lerp(0.14f, 0.36f, (float)rng.NextDouble());
                    float f = (b == 0) ? flowerFlag : 0f;

                    Vector3 right = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                    Vector3 fwd = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 p0 = new Vector3(bx, 0f, bz);

                    int vBase = verts.Count;
                    verts.Add(p0 - right * halfW);
                    verts.Add(p0 + right * halfW);
                    verts.Add(p0 + Vector3.up * (h * 0.52f) + fwd * (lean * 0.35f) - right * (halfW * 0.55f));
                    verts.Add(p0 + Vector3.up * (h * 0.52f) + fwd * (lean * 0.35f) + right * (halfW * 0.55f));
                    verts.Add(p0 + Vector3.up * h + fwd * lean);

                    for (int k = 0; k < 5; k++) norms.Add(Vector3.up);

                    cols.Add(new Color(0.0f, seed, f, 1f));
                    cols.Add(new Color(0.0f, seed, f, 1f));
                    cols.Add(new Color(0.55f, seed, f, 1f));
                    cols.Add(new Color(0.55f, seed, f, 1f));
                    cols.Add(new Color(1.0f, seed, f, 1f));

                    tris.Add(vBase + 0); tris.Add(vBase + 2); tris.Add(vBase + 1);
                    tris.Add(vBase + 1); tris.Add(vBase + 2); tris.Add(vBase + 3);
                    tris.Add(vBase + 2); tris.Add(vBase + 4); tris.Add(vBase + 3);
                }
            }

            var mesh = new Mesh
            {
                name = "GrassBladesField",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void PopulateSparseOuterEnvironment(
            Transform parent,
            Mesh pineMesh, Mesh oakMesh, Mesh trunkMesh, Mesh rockMesh, Mesh hillMesh,
            Material trunkMat, Material[] pineMats, Material oakMat, Material rockMat, Material hillMat, Material shadowMat)
        {
            var rng = new System.Random(90841);
            const float safeHalfX = 27.5f;
            const float safeHalfZ = 16.8f;

            var placedTrees = new List<Vector2>();
            const int targetTrees = 52;
            int attempts = 0;

            while (placedTrees.Count < targetTrees && attempts < 1400)
            {
                attempts++;
                float x = (float)(rng.NextDouble() * 136.0 - 68.0);
                float z = (float)(rng.NextDouble() * 92.0 - 46.0);

                if (Mathf.Abs(x) < safeHalfX && Mathf.Abs(z) < safeHalfZ) continue;
                if (z < -26f && Mathf.Abs(x) < 24f) continue;

                bool tooClose = false;
                for (int i = 0; i < placedTrees.Count; i++)
                {
                    if ((placedTrees[i] - new Vector2(x, z)).sqrMagnitude < 36f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                placedTrees.Add(new Vector2(x, z));

                bool isPine = rng.NextDouble() < 0.70;
                float scale = Mathf.Lerp(0.90f, 1.62f, (float)rng.NextDouble());
                float rotY = (float)(rng.NextDouble() * 360.0);

                var treeGo = new GameObject(isPine ? $"PineTree_{placedTrees.Count}" : $"OakTree_{placedTrees.Count}");
                treeGo.transform.SetParent(parent, false);
                treeGo.transform.localPosition = new Vector3(x, 0f, z);
                treeGo.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
                treeGo.transform.localScale = Vector3.one * scale;

                // 나무 아래 부드러운 접지 그림자
                var sh = GameObject.CreatePrimitive(PrimitiveType.Quad);
                sh.name = "TreeShadow";
                UnityEngine.Object.DestroyImmediate(sh.GetComponent<Collider>());
                sh.transform.SetParent(treeGo.transform, false);
                sh.transform.localPosition = new Vector3(-0.35f, 0.025f, 0.25f);
                sh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                sh.transform.localScale = new Vector3(isPine ? 3.8f : 4.2f, isPine ? 3.8f : 4.2f, 1f);
                sh.GetComponent<MeshRenderer>().sharedMaterial = shadowMat;

                var trunkGo = new GameObject("Trunk");
                trunkGo.transform.SetParent(treeGo.transform, false);
                trunkGo.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
                trunkGo.AddComponent<MeshRenderer>().sharedMaterial = trunkMat;

                var leavesGo = new GameObject("Foliage");
                leavesGo.transform.SetParent(treeGo.transform, false);
                leavesGo.transform.localPosition = new Vector3(0f, isPine ? 1.15f : 1.75f, 0f);
                leavesGo.AddComponent<MeshFilter>().sharedMesh = isPine ? pineMesh : oakMesh;
                leavesGo.AddComponent<MeshRenderer>().sharedMaterial = isPine
                    ? pineMats[placedTrees.Count % pineMats.Length]
                    : oakMat;
            }

            // 외곽 바위 + 접지 그림자
            int rocks = 0;
            int rockAttempts = 0;
            while (rocks < 16 && rockAttempts < 350)
            {
                rockAttempts++;
                float x = (float)(rng.NextDouble() * 124.0 - 62.0);
                float z = (float)(rng.NextDouble() * 82.0 - 41.0);
                if (Mathf.Abs(x) < safeHalfX + 1f && Mathf.Abs(z) < safeHalfZ + 1f) continue;

                rocks++;
                var rockGo = new GameObject($"Rock_{rocks}");
                rockGo.transform.SetParent(parent, false);
                rockGo.transform.localPosition = new Vector3(x, 0.24f, z);
                rockGo.transform.localRotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                float sx = Mathf.Lerp(0.75f, 1.75f, (float)rng.NextDouble());
                float sy = Mathf.Lerp(0.45f, 0.95f, (float)rng.NextDouble());
                float sz = Mathf.Lerp(0.75f, 1.65f, (float)rng.NextDouble());
                rockGo.transform.localScale = new Vector3(sx, sy, sz);
                rockGo.AddComponent<MeshFilter>().sharedMesh = rockMesh;
                rockGo.AddComponent<MeshRenderer>().sharedMaterial = rockMat;

                var sh = GameObject.CreatePrimitive(PrimitiveType.Quad);
                sh.name = "RockShadow";
                UnityEngine.Object.DestroyImmediate(sh.GetComponent<Collider>());
                sh.transform.SetParent(parent, false);
                sh.transform.localPosition = new Vector3(x - 0.15f, 0.02f, z + 0.12f);
                sh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                sh.transform.localScale = new Vector3(sx * 2.1f, sz * 2.1f, 1f);
                sh.GetComponent<MeshRenderer>().sharedMaterial = shadowMat;
            }

            // 원경 완만한 초록 언덕 (지평선 깊이감!)
            Vector3[] hillSpots =
            {
                new Vector3(-58f, -0.4f, 52f), new Vector3(-18f, -0.4f, 58f),
                new Vector3(24f, -0.4f, 56f),  new Vector3(62f, -0.4f, 48f),
                new Vector3(-76f, -0.4f, 12f), new Vector3(76f, -0.4f, 10f),
                new Vector3(-72f, -0.4f, -24f), new Vector3(72f, -0.4f, -24f)
            };
            for (int i = 0; i < hillSpots.Length; i++)
            {
                var hillGo = new GameObject($"DistantHill_{i + 1}");
                hillGo.transform.SetParent(parent, false);
                hillGo.transform.localPosition = hillSpots[i];
                hillGo.transform.localRotation = Quaternion.Euler(0f, i * 47f, 0f);
                hillGo.transform.localScale = new Vector3(16f + (i % 3) * 5f, 3.6f + (i % 2) * 1.8f, 12f + (i % 2) * 4f);
                hillGo.AddComponent<MeshFilter>().sharedMesh = hillMesh;
                hillGo.AddComponent<MeshRenderer>().sharedMaterial = hillMat;
            }
        }

        private static Mesh BuildTrunkMesh() => MakeFlatShaded(BuildTaperedCylinder(6, 0.28f, 0.16f, 0f, 1.8f), "TreeTrunk");

        private static Mesh BuildPineFoliageMesh()
        {
            var combines = new List<Mesh>
            {
                BuildTaperedCylinder(7, 1.55f, 0.12f, 0.0f, 2.0f),
                BuildTaperedCylinder(7, 1.25f, 0.08f, 1.25f, 3.1f),
                BuildTaperedCylinder(7, 0.85f, 0.02f, 2.35f, 4.05f)
            };
            return CombineAndFlatShade(combines, "PineTreeFoliage");
        }

        private static Mesh BuildOakFoliageMesh()
        {
            var combines = new List<Mesh>
            {
                BuildOffsetSphere(new Vector3(0f, 0.85f, 0f), new Vector3(1.55f, 1.25f, 1.55f)),
                BuildOffsetSphere(new Vector3(0.85f, 0.55f, 0.45f), new Vector3(1.05f, 0.92f, 1.05f)),
                BuildOffsetSphere(new Vector3(-0.75f, 0.65f, -0.45f), new Vector3(1.10f, 0.95f, 1.05f)),
                BuildOffsetSphere(new Vector3(0.15f, 1.55f, -0.25f), new Vector3(0.95f, 0.85f, 0.95f))
            };
            return CombineAndFlatShade(combines, "OakTreeFoliage");
        }

        private static Mesh BuildRockMesh() => MakeFlatShaded(BuildOffsetSphere(Vector3.zero, new Vector3(0.85f, 0.65f, 0.78f)), "MeadowRock");
        private static Mesh BuildHillMesh() => MakeFlatShaded(BuildOffsetSphere(Vector3.zero, new Vector3(1.0f, 1.0f, 1.0f)), "DistantHill");

        private static Mesh BuildTaperedCylinder(int sides, float bottomR, float topR, float y0, float y1)
        {
            var verts = new List<Vector3> { new Vector3(0f, y0, 0f), new Vector3(0f, y1, 0f) };
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * bottomR, y0, Mathf.Sin(a) * bottomR));
                verts.Add(new Vector3(Mathf.Cos(a) * topR, y1, Mathf.Sin(a) * topR));
            }
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                int b0 = 2 + i * 2, t0 = b0 + 1;
                int b1 = 2 + next * 2, t1 = b1 + 1;
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
                tris.Add(0); tris.Add(b0); tris.Add(b1);
                tris.Add(1); tris.Add(t1); tris.Add(t0);
            }
            var m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            return m;
        }

        private static Mesh BuildOffsetSphere(Vector3 offset, Vector3 radii)
        {
            const int rings = 4, sectors = 7;
            var verts = new List<Vector3> { offset + new Vector3(0f, radii.y, 0f) };
            var tris = new List<int>();
            for (int r = 1; r < rings; r++)
            {
                float phi = (float)r / rings * Mathf.PI;
                float y = Mathf.Cos(phi) * radii.y;
                float sinPhi = Mathf.Sin(phi);
                for (int s = 0; s < sectors; s++)
                {
                    float theta = (float)s / sectors * Mathf.PI * 2f;
                    verts.Add(offset + new Vector3(Mathf.Cos(theta) * sinPhi * radii.x, y, Mathf.Sin(theta) * sinPhi * radii.z));
                }
            }
            verts.Add(offset + new Vector3(0f, -radii.y, 0f));
            int bottomIdx = verts.Count - 1;
            for (int s = 0; s < sectors; s++) { int next = (s + 1) % sectors; tris.Add(0); tris.Add(1 + next); tris.Add(1 + s); }
            for (int r = 0; r < rings - 2; r++)
            {
                int rowA = 1 + r * sectors, rowB = rowA + sectors;
                for (int s = 0; s < sectors; s++)
                {
                    int next = (s + 1) % sectors;
                    tris.Add(rowA + s); tris.Add(rowA + next); tris.Add(rowB + s);
                    tris.Add(rowA + next); tris.Add(rowB + next); tris.Add(rowB + s);
                }
            }
            int lastRow = 1 + (rings - 2) * sectors;
            for (int s = 0; s < sectors; s++) { int next = (s + 1) % sectors; tris.Add(lastRow + s); tris.Add(lastRow + next); tris.Add(bottomIdx); }
            var m = new Mesh();
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            return m;
        }

        private static Mesh CombineAndFlatShade(List<Mesh> meshes, string meshName)
        {
            var combines = new CombineInstance[meshes.Count];
            for (int i = 0; i < meshes.Count; i++) combines[i] = new CombineInstance { mesh = meshes[i], transform = Matrix4x4.identity };
            var combined = new Mesh();
            combined.CombineMeshes(combines, mergeSubMeshes: true, useMatrices: false);
            for (int i = 0; i < meshes.Count; i++) UnityEngine.Object.DestroyImmediate(meshes[i]);
            Mesh flat = MakeFlatShaded(combined, meshName);
            UnityEngine.Object.DestroyImmediate(combined);
            return flat;
        }

        private static Mesh MakeFlatShaded(Mesh src, string meshName)
        {
            Vector3[] oldV = src.vertices;
            int[] oldT = src.triangles;
            var newV = new Vector3[oldT.Length];
            var newT = new int[oldT.Length];
            for (int i = 0; i < oldT.Length; i++) { newV[i] = oldV[oldT[i]]; newT[i] = i; }
            var m = new Mesh { name = meshName };
            m.vertices = newV;
            m.triangles = newT;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string assetPath)
        {
            if (File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Material CreateOrUpdateMaterial(string path, string shaderName, Action<Material> configure)
        {
            Shader shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else if (shader != null) { mat.shader = shader; }
            configure?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            string folderName = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }

        private static float Hash2D(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
        }
    }
}
