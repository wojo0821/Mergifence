using System.Collections.Generic;
using UnityEngine;

namespace Mergifence.Battle3D
{
    /// <summary>
    /// TABS(Totally Accurate Battle Simulator) 특유의 플랫 셰이딩(Faceted Low-Poly) 3D 메시 라이브러리.
    /// 기본 구/큐브 대신 베벨·테이퍼·곡선 날·방패·날개·뿔·아치형 다리·기와 지붕을 직접 절차 생성합니다.
    /// </summary>
    public static class TabsMeshLibrary
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        private static Mesh GetOrCreate(string key, System.Func<Mesh> builder)
        {
            if (Cache.TryGetValue(key, out Mesh m) && m != null) return m;
            m = builder();
            m.name = key;
            Cache[key] = m;
            return m;
        }

        /// <summary>
        /// 삼각형 단위로 정점을 분리해 각진 로우폴리 플랫 셰이딩 법선을 계산합니다.
        /// </summary>
        private static Mesh BuildFlatShadedMesh(List<Vector3> rawVerts, List<int> rawTris)
        {
            var verts = new Vector3[rawTris.Count];
            var tris = new int[rawTris.Count];
            for (int i = 0; i < rawTris.Count; i++)
            {
                verts[i] = rawVerts[rawTris[i]];
                tris[i] = i;
            }
            var mesh = new Mesh();
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh GetFacetedSphere(int segs = 8, int rings = 6)
        {
            return GetOrCreate($"FacetedSphere_{segs}_{rings}", () =>
            {
                var v = new List<Vector3>();
                var t = new List<int>();
                v.Add(new Vector3(0f, 0.5f, 0f)); // top 0
                for (int r = 1; r < rings; r++)
                {
                    float phi = Mathf.PI * r / rings;
                    float y = 0.5f * Mathf.Cos(phi);
                    float rad = 0.5f * Mathf.Sin(phi);
                    for (int s = 0; s < segs; s++)
                    {
                        float theta = 2f * Mathf.PI * s / segs;
                        v.Add(new Vector3(rad * Mathf.Cos(theta), y, rad * Mathf.Sin(theta)));
                    }
                }
                int bottomIdx = v.Count;
                v.Add(new Vector3(0f, -0.5f, 0f));

                // Top cap
                for (int s = 0; s < segs; s++)
                {
                    int next = (s + 1) % segs;
                    t.Add(0); t.Add(1 + next); t.Add(1 + s);
                }
                // Middle bands
                for (int r = 0; r < rings - 2; r++)
                {
                    int row0 = 1 + r * segs;
                    int row1 = row0 + segs;
                    for (int s = 0; s < segs; s++)
                    {
                        int next = (s + 1) % segs;
                        t.Add(row0 + s); t.Add(row0 + next); t.Add(row1 + next);
                        t.Add(row0 + s); t.Add(row1 + next); t.Add(row1 + s);
                    }
                }
                // Bottom cap
                int lastRow = 1 + (rings - 2) * segs;
                for (int s = 0; s < segs; s++)
                {
                    int next = (s + 1) % segs;
                    t.Add(bottomIdx); t.Add(lastRow + s); t.Add(lastRow + next);
                }
                return BuildFlatShadedMesh(v, t);
            });
        }

        public static Mesh GetTaperedPrism(int sides, float bottomRadius, float topRadius, float height = 1f)
        {
            string key = $"Prism_{sides}_{bottomRadius:0.00}_{topRadius:0.00}_{height:0.00}";
            return GetOrCreate(key, () =>
            {
                var v = new List<Vector3>();
                var t = new List<int>();
                float halfH = height * 0.5f;

                int topCenter = 0;
                int botCenter = 1;
                v.Add(new Vector3(0f, halfH, 0f));
                v.Add(new Vector3(0f, -halfH, 0f));

                int topRing = v.Count;
                for (int i = 0; i < sides; i++)
                {
                    float ang = (2f * Mathf.PI * i / sides) + Mathf.PI / sides;
                    v.Add(new Vector3(Mathf.Cos(ang) * topRadius, halfH, Mathf.Sin(ang) * topRadius));
                }
                int botRing = v.Count;
                for (int i = 0; i < sides; i++)
                {
                    float ang = (2f * Mathf.PI * i / sides) + Mathf.PI / sides;
                    v.Add(new Vector3(Mathf.Cos(ang) * bottomRadius, -halfH, Mathf.Sin(ang) * bottomRadius));
                }

                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    t.Add(topCenter); t.Add(topRing + next); t.Add(topRing + i);
                    t.Add(botCenter); t.Add(botRing + i); t.Add(botRing + next);
                    t.Add(topRing + i); t.Add(topRing + next); t.Add(botRing + next);
                    t.Add(topRing + i); t.Add(botRing + next); t.Add(botRing + i);
                }
                return BuildFlatShadedMesh(v, t);
            });
        }

        public static Mesh GetCrystalShard()
        {
            return GetOrCreate("CrystalShard", () =>
            {
                var v = new List<Vector3>();
                var t = new List<int>();
                v.Add(new Vector3(0f, 0.7f, 0f));   // top tip
                v.Add(new Vector3(0f, -0.55f, 0f)); // bottom tip
                int ring = v.Count;
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    v.Add(new Vector3(Mathf.Cos(a) * 0.32f, 0.08f, Mathf.Sin(a) * 0.32f));
                }
                for (int i = 0; i < 6; i++)
                {
                    int n = (i + 1) % 6;
                    t.Add(0); t.Add(ring + n); t.Add(ring + i);
                    t.Add(1); t.Add(ring + i); t.Add(ring + n);
                }
                return BuildFlatShadedMesh(v, t);
            });
        }

        public static Mesh GetSculptedBlade(bool curvedKatana)
        {
            return GetOrCreate(curvedKatana ? "BladeKatana" : "BladeStraight", () =>
            {
                var v = new List<Vector3>();
                var t = new List<int>();
                int segs = 5;
                float length = curvedKatana ? 1.45f : 1.25f;
                float halfW = curvedKatana ? 0.055f : 0.095f;
                float halfT = 0.032f;

                for (int i = 0; i <= segs; i++)
                {
                    float u = (float)i / segs;
                    float z = u * length;
                    float yCurve = curvedKatana ? u * u * 0.22f : 0f;
                    float taper = i == segs ? 0.02f : Mathf.Lerp(1f, 0.72f, u);
                    float w = halfW * taper;
                    float th = halfT * taper;
                    // Diamond cross section: Left, Top, Right, Bottom
                    v.Add(new Vector3(-w, yCurve, z));
                    v.Add(new Vector3(0f, yCurve + th, z));
                    v.Add(new Vector3(w, yCurve, z));
                    v.Add(new Vector3(0f, yCurve - th, z));
                }
                int tipIdx = v.Count;
                v.Add(new Vector3(0f, curvedKatana ? 0.28f : 0f, length + 0.22f));

                for (int i = 0; i < segs; i++)
                {
                    int a = i * 4;
                    int b = (i + 1) * 4;
                    for (int k = 0; k < 4; k++)
                    {
                        int kn = (k + 1) % 4;
                        t.Add(a + k); t.Add(b + k); t.Add(b + kn);
                        t.Add(a + k); t.Add(b + kn); t.Add(a + kn);
                    }
                }
                int last = segs * 4;
                for (int k = 0; k < 4; k++)
                {
                    int kn = (k + 1) % 4;
                    t.Add(last + k); t.Add(tipIdx); t.Add(last + kn);
                }
                return BuildFlatShadedMesh(v, t);
            });
        }

        public static Mesh GetBattleAxeHead()
        {
            return GetOrCreate("BattleAxeHead", () =>
            {
                var v = new List<Vector3>
                {
                    new Vector3(-0.08f, 0.16f, -0.06f), new Vector3(0.08f, 0.16f, -0.06f),
                    new Vector3(0.08f, -0.16f, -0.06f), new Vector3(-0.08f, -0.16f, -0.06f),
                    new Vector3(-0.48f, 0.34f, 0f), new Vector3(-0.48f, -0.34f, 0f),
                    new Vector3(0.48f, 0.34f, 0f), new Vector3(0.48f, -0.34f, 0f),
                    new Vector3(-0.08f, 0.16f, 0.06f), new Vector3(0.08f, 0.16f, 0.06f),
                    new Vector3(0.08f, -0.16f, 0.06f), new Vector3(-0.08f, -0.16f, 0.06f)
                };
                var t = new List<int>
                {
                    // Left wing
                    0, 4, 5, 0, 5, 3,
                    8, 11, 5, 8, 5, 4,
                    0, 8, 4, 3, 5, 11,
                    // Right wing
                    1, 2, 7, 1, 7, 6,
                    9, 6, 7, 9, 7, 10,
                    1, 6, 9, 2, 10, 7,
                    // Center block
                    0, 1, 9, 0, 9, 8,
                    3, 11, 10, 3, 10, 2,
                    0, 3, 2, 0, 2, 1,
                    8, 9, 10, 8, 10, 11
                };
                return BuildFlatShadedMesh(v, t);
            });
        }

        public static Mesh GetKiteShield()
        {
            return GetOrCreate("KiteShield", () =>
            {
                var v = new List<Vector3>
                {
                    new Vector3(0f, 0.50f, 0.10f),   // 0 top center front
                    new Vector3(-0.38f, 0.38f, 0.02f), // 1 top left
                    new Vector3(0.38f, 0.38f, 0.02f),  // 2 top right
                    new Vector3(-0.32f, -0.10f, 0.02f),// 3 mid left
                    new Vector3(0.32f, -0.10f, 0.02f), // 4 mid right
                    new Vector3(0f, -0.58f, 0.06f),    // 5 bottom tip
                    new Vector3(0f, 0.08f, 0.14f),     // 6 front boss
                    new Vector3(0f, 0.08f, -0.08f)     // 7 back center
                };
                var t = new List<int>
                {
                    // Front
                    6, 0, 1,  6, 2, 0,  6, 1, 3,  6, 4, 2,  6, 3, 5,  6, 5, 4,
                    // Back
                    7, 1, 0,  7, 0, 2,  7, 3, 1,  7, 2, 4,  7, 5, 3,  7, 4, 5
                };
                return BuildFlatShadedMesh(v, t);
            });
        }

        public static Mesh GetWingMesh(bool isDemon)
        {
            return GetOrCreate(isDemon ? "WingDemon" : "WingAngel", () =>
            {
                var v = new List<Vector3>
                {
                    new Vector3(0f, 0.10f, 0f),
                    new Vector3(0.45f, isDemon ? 0.55f : 0.42f, -0.05f),
                    new Vector3(1.15f, isDemon ? 0.68f : 0.32f, -0.12f),
                    new Vector3(0.95f, isDemon ? -0.10f : -0.18f, -0.08f),
                    new Vector3(0.42f, isDemon ? -0.05f : -0.34f, -0.04f),
                    new Vector3(0f, -0.22f, 0f),
                    // Back thickness
                    new Vector3(0.35f, 0.12f, 0.06f),
                    new Vector3(0.35f, 0.12f, -0.10f)
                };
                var t = new List<int>
                {
                    6,0,1, 6,1,2, 6,2,3, 6,3,4, 6,4,5, 6,5,0,
                    7,1,0, 7,2,1, 7,3,2, 7,4,3, 7,5,4, 7,0,5
                };
                return BuildFlatShadedMesh(v, t);
            });
        }

        public static Mesh GetCurvedHorn()
        {
            return GetOrCreate("CurvedHorn", () =>
            {
                var v = new List<Vector3>();
                var t = new List<int>();
                int segs = 5;
                int sides = 5;
                for (int i = 0; i <= segs; i++)
                {
                    float u = (float)i / segs;
                    float rad = Mathf.Lerp(0.11f, 0.015f, u);
                    Vector3 center = new Vector3(Mathf.Sin(u * 1.4f) * 0.24f, u * 0.52f, -u * u * 0.16f);
                    for (int s = 0; s < sides; s++)
                    {
                        float a = 2f * Mathf.PI * s / sides;
                        v.Add(center + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad));
                    }
                }
                for (int i = 0; i < segs; i++)
                {
                    int r0 = i * sides;
                    int r1 = (i + 1) * sides;
                    for (int s = 0; s < sides; s++)
                    {
                        int n = (s + 1) % sides;
                        t.Add(r0 + s); t.Add(r1 + s); t.Add(r1 + n);
                        t.Add(r0 + s); t.Add(r1 + n); t.Add(r0 + n);
                    }
                }
                return BuildFlatShadedMesh(v, t);
            });
        }

        public static Mesh GetPagodaRoof()
        {
            return GetOrCreate("PagodaRoof", () =>
            {
                var v = new List<Vector3>
                {
                    new Vector3(0f, 1.0f, 0f),          // apex
                    new Vector3(-1.35f, 0.18f, -1.05f), // upturned corners
                    new Vector3(1.35f, 0.18f, -1.05f),
                    new Vector3(1.35f, 0.18f, 1.05f),
                    new Vector3(-1.35f, 0.18f, 1.05f),
                    new Vector3(-0.95f, -0.05f, -0.75f),// inner eaves
                    new Vector3(0.95f, -0.05f, -0.75f),
                    new Vector3(0.95f, -0.05f, 0.75f),
                    new Vector3(-0.95f, -0.05f, 0.75f)
                };
                var t = new List<int>
                {
                    0, 2, 1,  0, 3, 2,  0, 4, 3,  0, 1, 4,
                    1, 2, 6,  1, 6, 5,
                    2, 3, 7,  2, 7, 6,
                    3, 4, 8,  3, 8, 7,
                    4, 1, 5,  4, 5, 8,
                    5, 6, 7,  5, 7, 8
                };
                return BuildFlatShadedMesh(v, t);
            });
        }

        public static Mesh GetArchedBridge()
        {
            return GetOrCreate("ArchedBridge", () =>
            {
                var v = new List<Vector3>();
                var t = new List<int>();
                int segs = 8;
                float len = 4.6f;
                float halfW = 1.45f;
                float thick = 0.34f;
                for (int i = 0; i <= segs; i++)
                {
                    float u = (float)i / segs;
                    float x = (u - 0.5f) * len;
                    float archY = Mathf.Sin(u * Mathf.PI) * 0.72f;
                    v.Add(new Vector3(x, archY, -halfW));
                    v.Add(new Vector3(x, archY, halfW));
                    v.Add(new Vector3(x, archY - thick, halfW));
                    v.Add(new Vector3(x, archY - thick, -halfW));
                }
                for (int i = 0; i < segs; i++)
                {
                    int a = i * 4;
                    int b = (i + 1) * 4;
                    for (int k = 0; k < 4; k++)
                    {
                        int kn = (k + 1) % 4;
                        t.Add(a + k); t.Add(a + kn); t.Add(b + kn);
                        t.Add(a + k); t.Add(b + kn); t.Add(b + k);
                    }
                }
                return BuildFlatShadedMesh(v, t);
            });
        }
    }
}
