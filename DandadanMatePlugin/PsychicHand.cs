using System;
using System.Collections.Generic;
using UnityEngine;

namespace DandadanMatePlugin
{
    /// <summary>
    /// One of Momo's giant psychic hands: see-through seafoam glass, bright mint edge, soft halo, fades out at the arm root.
    ///
    /// Why not MToon: its rim light changes colour but never alpha, so at ~20% opacity the rim is dimmed to ~20% too.
    /// Here the edge glow is looked up from a radial texture by view angle (Fresnel), so the edge can be near-opaque
    /// while the middle stays clear. Sprites/Default blends premultiplied, which is what the transparent window needs.
    ///
    /// Draw order: depth-only pass (so only the front surface shows) -> halo shell -> glass -> palm creases.
    /// </summary>
    internal sealed class PsychicHand
    {
        private const float WristZ = 0.46f;    // source mesh: forearm is z 0..WristZ, hand beyond
        private const float KnuckleZ = 0.88f;
        private const float CenterX = 0.67f;   // source mesh: forearm axis at x = side * CenterX
        private const float HaloWidth = 0.055f;
        private const float HaloPush = 0.45f;  // halo sits this much further from the camera, so it only shows outside the hand

        private static Material depthMat, glassMat, haloMat, creaseMat;
        private static Texture2D glassTex;
        private static float glassTexFill = -1f;
        private static float glassTexRim = -1f;

        public readonly GameObject Root;
        private readonly Mesh bodyMesh, haloMesh, creaseMesh;
        private readonly Vector3[] verts, haloVerts, haloPushed, norms;
        private readonly Vector2[] bodyUv, haloUv;

        /// <param name="side">-1 = Momo's left hand, +1 = right hand (Unity X).</param>
        public PsychicHand(Mesh source, float side)
        {
            int[] welded = source.triangles;
            var v = Weld(source.vertices, welded);
            var n = new List<Vector3>(SmoothNormals(v, welded));
            int[] tris = Smooth(v, n, welded);

            int count = v.Count;
            verts = new Vector3[count]; haloVerts = new Vector3[count]; haloPushed = new Vector3[count];
            bodyUv = new Vector2[count]; haloUv = new Vector2[count];
            var bodyCol = new Color[count];
            var creaseCol = new Color[count];
            var creaseUv = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 rp = v[i], rn = n[i];
                verts[i] = Pose(rp, side);

                float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rp.z / (WristZ * 0.95f)));
                bodyCol[i] = new Color(1f, 1f, 1f, fade);
                creaseUv[i] = new Vector2(Mathf.Abs(rp.x), rp.z / 1.55f);
                creaseCol[i] = new Color(1f, 1f, 1f, fade * Mathf.Clamp01((-rn.y - 0.25f) * 2.5f)); // palm side only
            }

            norms = SmoothNormals(verts, tris);
            for (int i = 0; i < count; i++) haloVerts[i] = verts[i] + norms[i] * HaloWidth;

            bodyMesh = MakeMesh("PsychicHandBody", verts, bodyUv, bodyCol, tris);
            haloMesh = MakeMesh("PsychicHandHalo", haloVerts, haloUv, bodyCol, tris);
            creaseMesh = MakeMesh("PsychicHandCrease", verts, creaseUv, creaseCol, tris);

            EnsureMaterials();
            Root = new GameObject(side < 0f ? "Dandadan_LeftBigHand" : "Dandadan_RightBigHand");
            UnityEngine.Object.DontDestroyOnLoad(Root);
            AddLayer("Glass", bodyMesh, depthMat, glassMat);
            AddLayer("Halo", haloMesh, haloMat);
            AddLayer("Crease", creaseMesh, creaseMat);
        }

        /// <summary>Shared look for both hands. fill = centre opacity, glow = halo strength, rim = inner rim intensity, show = 0..1 appear fade.</summary>
        public static void SetLook(float fill, float glow, float rim, float show, float pulse)
        {
            if (glassMat == null) return;
            if (Mathf.Abs(fill - glassTexFill) > 0.001f || Mathf.Abs(rim - glassTexRim) > 0.001f)
            {
                glassTexFill = fill;
                glassTexRim = rim;
                FillGlassTexture(glassTex, fill, rim);
            }
            glassMat.color = new Color(1f, 1f, 1f, show);
            creaseMat.color = new Color(1f, 1f, 1f, show * 0.6f);
            haloMat.color = new Color(1f, 1f, 1f, Mathf.Clamp01(glow * pulse * show));
        }

        /// <summary>Call every frame after moving Root: re-aims the edge glow at the camera.</summary>
        public void AimAt(Camera cam)
        {
            Transform t = Root.transform;
            Vector3 eye = t.InverseTransformPoint(cam.transform.position);
            Vector3 up = t.InverseTransformDirection(cam.transform.up);
            // MateEngineX's camera can be orthographic: then every sight line is parallel instead of meeting at the eye.
            bool ortho = cam.orthographic;
            Vector3 back = -t.InverseTransformDirection(cam.transform.forward);
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 view = ortho ? back : (eye - haloVerts[i]).normalized;
                bodyUv[i] = haloUv[i] = FresnelUv(view, up, norms[i]);
                haloPushed[i] = haloVerts[i] - view * HaloPush; // same spot on screen, just deeper
            }
            bodyMesh.uv = bodyUv;
            haloMesh.vertices = haloPushed;
            haloMesh.uv = haloUv;
        }

        // Distance from texture centre = sin(angle between surface and viewer): 0 facing us, 1 at the outline.
        private static Vector2 FresnelUv(Vector3 view, Vector3 up, Vector3 n)
        {
            Vector3 right = Vector3.Cross(up, view).normalized;
            Vector3 u = Vector3.Cross(view, right);
            return new Vector2(0.5f + 0.5f * Vector3.Dot(n, right), 0.5f + 0.5f * Vector3.Dot(n, u));
        }

        /// <summary>Rest mesh (flat hand on a short straight forearm) -> reference pose, root at the origin.</summary>
        private static Vector3 Pose(Vector3 p, float side)
        {
            const float handSize = 0.72f;

            // Fingers: fan apart and curl a little toward the palm (-y), each by a different amount.
            float ax = Mathf.Abs(p.x);
            float past = p.z - KnuckleZ;
            if (past > 0f && ax > 0.30f) // below that is the thumb
            {
                float fan, curl;
                if (ax > 0.84f)      { fan = 0.44f;  curl = 0.45f; }  // pinky
                else if (ax > 0.67f) { fan = 0.15f;  curl = 0.30f; }  // ring
                else if (ax > 0.486f){ fan = -0.07f; curl = 0.20f; }  // middle
                else                 { fan = -0.32f; curl = 0.28f; }  // index
                float bend = curl / 0.6f;                             // radians per unit length
                float a = bend * past;
                float sin = Mathf.Sin(a), cos = Mathf.Cos(a);
                p = new Vector3(p.x + side * fan * past, p.y * cos - (1f - cos) / bend, KnuckleZ + sin / bend + p.y * sin);
            }

            // Arm: sweep up and out from the shoulder, over, and down into the hand.
            Vector3 p0 = Vector3.zero;
            Vector3 p1 = new Vector3(side * 0.30f, 0.75f, -0.15f);
            Vector3 p2 = new Vector3(side * 0.85f, 1.00f, 0.02f);
            Vector3 p3 = new Vector3(side * 1.02f, 0.50f, 0.15f);
            Vector3 palmAway0 = new Vector3(0f, 0f, -1f);
            Vector3 palmAway1 = new Vector3(side * 0.25f, -0.35f, -0.9f);

            float u = Mathf.Clamp01(p.z / WristZ), w = 1f - u;
            Vector3 c = p0 * (w * w * w) + p1 * (3f * w * w * u) + p2 * (3f * w * u * u) + p3 * (u * u * u);
            Vector3 tan = (p1 - p0) * (w * w) + (p2 - p1) * (2f * w * u) + (p3 - p2) * (u * u);
            Quaternion rot = Quaternion.LookRotation(tan, Vector3.Lerp(palmAway0, palmAway1, u));
            float thick = handSize * Mathf.Lerp(1.25f, 1f, u);
            Vector3 local = new Vector3((p.x - side * CenterX) * thick, p.y * thick, (p.z - u * WristZ) * handSize);
            return c + rot * local;
        }

        /// <summary>Merges the duplicate points along texture seams (they tear the halo and crease the shading). Rewrites tris in place.</summary>
        private static List<Vector3> Weld(Vector3[] src, int[] tris)
        {
            var seen = new Dictionary<Vector3, int>();
            var o = new List<Vector3>();
            var map = new int[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var key = new Vector3(Mathf.Round(src[i].x * 1e4f), Mathf.Round(src[i].y * 1e4f), Mathf.Round(src[i].z * 1e4f));
                int idx;
                if (!seen.TryGetValue(key, out idx)) { idx = o.Count; seen[key] = idx; o.Add(src[i]); }
                map[i] = idx;
            }
            for (int i = 0; i < tris.Length; i++) tris[i] = map[tris[i]];
            return o;
        }

        private static Vector3[] SmoothNormals(IList<Vector3> v, int[] tris)
        {
            var n = new Vector3[v.Count];
            for (int i = 0; i < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                Vector3 f = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                n[a] += f; n[b] += f; n[c] += f;
            }
            for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized;
            return n;
        }

        /// <summary>One round of curved (Phong) subdivision so finger and arm outlines read as smooth curves.</summary>
        private static int[] Smooth(List<Vector3> v, List<Vector3> n, int[] tris)
        {
            var mids = new Dictionary<long, int>();
            Func<int, int, int> mid = (a, b) =>
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                int idx;
                if (mids.TryGetValue(key, out idx)) return idx;
                Vector3 m = (v[a] + v[b]) * 0.5f;
                Vector3 onA = m - n[a] * Vector3.Dot(m - v[a], n[a]);
                Vector3 onB = m - n[b] * Vector3.Dot(m - v[b], n[b]);
                idx = v.Count;
                v.Add(m * 0.35f + (onA + onB) * 0.325f);
                n.Add((n[a] + n[b]).normalized);
                mids[key] = idx;
                return idx;
            };
            var o = new int[tris.Length * 4];
            for (int i = 0, k = 0; i < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                int ab = mid(a, b), bc = mid(b, c), ca = mid(c, a);
                o[k++] = a;  o[k++] = ab; o[k++] = ca;
                o[k++] = ab; o[k++] = b;  o[k++] = bc;
                o[k++] = ca; o[k++] = bc; o[k++] = c;
                o[k++] = ab; o[k++] = bc; o[k++] = ca;
            }
            return o;
        }

        private static Mesh MakeMesh(string name, Vector3[] v, Vector2[] uv, Color[] col, int[] tris)
        {
            var m = new Mesh { name = name };
            m.vertices = v;
            m.uv = uv;
            m.colors = col;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private void AddLayer(string name, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void EnsureMaterials()
        {
            if (glassMat != null) return;
            depthMat = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            depthMat.SetInt("_SrcBlend", 0); // Zero
            depthMat.SetInt("_DstBlend", 1); // One
            depthMat.SetInt("_Cull", 0);
            depthMat.SetInt("_ZWrite", 1);
            depthMat.SetInt("_ZTest", 4);    // LessEqual
            depthMat.renderQueue = 3990;     // after all of Momo, so she stays visible through the glass

            glassTex = NewTexture(256, 256);
            haloMat = SpriteMat(MakeHaloTexture(), 3991);
            glassMat = SpriteMat(glassTex, 3992);
            creaseMat = SpriteMat(MakeCreaseTexture(), 3993);
        }

        private static Material SpriteMat(Texture2D tex, int queue)
        {
            return new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave, mainTexture = tex, renderQueue = queue };
        }

        private static Texture2D NewTexture(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        }

        private static readonly Color Deep = new Color(0.06f, 0.72f, 0.58f);  // rich seafoam glass body
        private static readonly Color Mint = new Color(0.28f, 1.00f, 0.85f);  // outer halo & edge glow colour
        private static readonly Color RimPeak = new Color(0.46f, 1.00f, 0.89f); // slightly brighter inner rim that melts into Mint

        private static float Step(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - a) / (b - a))); }

        private static void FillGlassTexture(Texture2D tex, float fill, float rimIntensity)
        {
            int s = tex.width;
            float ri = Mathf.Clamp(rimIntensity, 0f, 1.5f);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Inner rim rises to luminous Mint/RimPeak then blends directly into the outer halo's Mint colour at the edge
                    float soft = Step(0.32f, 0.86f, r) * Mathf.Clamp01(ri);
                    float rim = Step(0.72f, 0.90f, r) * Mathf.Clamp01(ri);
                    float outerEdge = Step(0.90f, 0.98f, r);
                    Color c = Color.Lerp(Color.Lerp(Deep, Mint, soft), RimPeak, rim);
                    c = Color.Lerp(c, Mint, outerEdge);
                    float softAlpha = Mathf.Lerp(fill, fill + (1f - fill) * Mathf.Clamp01(0.58f * ri), soft);
                    c.a = Mathf.Clamp01(Mathf.Lerp(softAlpha, Mathf.Clamp01(0.96f * ri), rim));
                    px[y * s + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(false, false);
        }

        private static Texture2D MakeHaloTexture()
        {
            const int s = 256;
            var tex = NewTexture(s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float fall = Mathf.Clamp01((1f - r) / 0.45f);
                    Color c = Mint;
                    c.a = fall * fall * Step(0.25f, 0.6f, r);
                    px[y * s + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        // Palm lines and finger joints, drawn in rest-mesh coordinates: x = |x| (0.1 thumb .. 0.95 pinky), y = z along the hand.
        private static Texture2D MakeCreaseTexture()
        {
            const int w = 384, h = 512;
            const float len = 1.55f;
            var a = new float[w * h];
            Action<Vector2, Vector2, Vector2> stroke = (p, q, s) =>
            {
                const int steps = 160;
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps, k = 1f - t;
                    Vector2 c = p * (k * k) + q * (2f * k * t) + s * (t * t);
                    float strength = Mathf.Sqrt(Mathf.Sin(3.14159265f * Mathf.Clamp(t, 0.02f, 0.98f)));
                    const float rad = 0.014f;
                    int x0 = Mathf.Max(0, (int)((c.x - rad) * w)), x1 = Mathf.Min(w - 1, (int)((c.x + rad) * w) + 1);
                    int y0 = Mathf.Max(0, (int)((c.y - rad) / len * h)), y1 = Mathf.Min(h - 1, (int)((c.y + rad) / len * h) + 1);
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float dx = (x + 0.5f) / w - c.x, dy = (y + 0.5f) / h * len - c.y;
                            float v = strength * Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / rad);
                            if (v > a[y * w + x]) a[y * w + x] = v;
                        }
                }
            };
            stroke(new Vector2(0.95f, 0.70f), new Vector2(0.74f, 0.70f), new Vector2(0.54f, 0.84f)); // heart line
            stroke(new Vector2(0.42f, 0.70f), new Vector2(0.62f, 0.70f), new Vector2(0.84f, 0.52f)); // head line
            stroke(new Vector2(0.43f, 0.68f), new Vector2(0.62f, 0.62f), new Vector2(0.60f, 0.42f)); // life line
            float[] fx = { 0.92f, 0.76f, 0.58f, 0.41f }, j0 = { 0.93f, 0.95f, 0.97f, 0.95f }, j1 = { 1.06f, 1.13f, 1.19f, 1.13f }, j2 = { 1.17f, 1.26f, 1.32f, 1.26f };
            for (int f = 0; f < 4; f++)
                foreach (float z in new[] { j0[f], j1[f], j2[f] })
                    stroke(new Vector2(fx[f] - 0.05f, z), new Vector2(fx[f], z - 0.018f), new Vector2(fx[f] + 0.05f, z));

            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(RimPeak.r, RimPeak.g, RimPeak.b, a[i]);
            var tex = NewTexture(w, h);
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
