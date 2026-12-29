using System;
using System.Collections.Generic;
using UnityEngine;

namespace DandadanMatePlugin
{
    /// <summary>
    /// One of Momo's giant psychic hands: see-through seafoam glass, bright mint edge, soft halo, wraps her own arm
    /// from the elbow up and grows out of it.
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

        public static readonly string[] PoseNames =
        {
            "Auto Cycle",
            "Guard Arch",
            "Psychic Grab",
            "Palm Blast",
            "Victory Spread"
        };

        private struct PoseSpec
        {
            public Vector3 p3;        // giant wrist, from her shoulder
            public Vector3 fingers;   // where the fingers point; the palm always faces the viewer square on
            public float fanScale, curlScale, curlAdd;
        }

        public readonly GameObject Root;
        private readonly float side;
        private readonly Mesh bodyMesh, haloMesh, creaseMesh;
        private readonly Vector3[] restVerts, verts, haloVerts, haloPushed, norms;
        private readonly int[] meshTris;
        private const int Steps = 40;            // samples along the arm curve
        private const int OwnSteps = 20;         // the first of them lie on her own arm, the rest are the free giant arm
        private const float OwnEnd = (float)OwnSteps / Steps;
        private readonly Vector3[] armPos = new Vector3[Steps + 1], armTmp = new Vector3[Steps + 1];
        private readonly Quaternion[] armRot = new Quaternion[Steps + 1];
        private readonly float[] armRadius = new float[Steps + 1], radiusTmp = new float[Steps + 1];
        private readonly Vector4[] profile = new Vector4[Steps + 1]; // source forearm at each sample: centre x, centre y, half width, half height

        // What keeps the arm from ever jumping: pose changes, her forearm direction and the hand's turn are all eased.
        private const float PoseBlendTime = 0.55f;
        private bool fresh = true;
        private int lastMode = -1;
        private float poseBlend = 1f;
        private PoseSpec shownSpec, fromSpec;
        private Vector3 easedDir = Vector3.down;
        private Quaternion handRot = Quaternion.identity;
        // Finger skeleton of the giant hand: index, middle, ring, pinky, thumb, three joints each.
        private const int Thumb = 4;
        private readonly Vector3[,] joint = new Vector3[5, 3];
        private readonly Vector3[] fingerTip = new Vector3[5];
        private readonly Quaternion[,] bend = new Quaternion[5, 3];
        private readonly int[] fingerOf;         // per vertex, -1 = palm and arm
        private readonly Vector3[] fingerWeight; // per vertex, how much each of the three joints moves it
        private Vector3 thumbReach;              // stretches the thumb so both tips touch at the bottom of a heart
        private float together;                  // 0..1, both of her hands make one shape (a heart)
        private readonly Vector2[] bodyUv, haloUv;

        /// <param name="side">-1 = Momo's left hand, +1 = right hand (Unity X).</param>
        public PsychicHand(Mesh source, float side)
        {
            this.side = side;
            int[] welded = source.triangles;
            var v = Weld(source.vertices, welded);
            var n = new List<Vector3>(SmoothNormals(v, welded));
            int[] tris = Smooth(v, n, welded);
            meshTris = tris;

            int count = v.Count;
            restVerts = new Vector3[count];
            verts = new Vector3[count]; haloVerts = new Vector3[count]; haloPushed = new Vector3[count];
            norms = new Vector3[count];
            bodyUv = new Vector2[count]; haloUv = new Vector2[count];
            var bodyCol = new Color[count];
            var creaseCol = new Color[count];
            var creaseUv = new Vector2[count];
            PoseSpec initSpec = EvalPoseSpec(1, 0f, side);
            fingerOf = new int[count]; fingerWeight = new Vector3[count];
            RigFingers(v);
            BendFingers(initSpec, 0f, new HerHand(), 1f);
            MeasureForearm(v);
            BuildArm(Quaternion.LookRotation(initSpec.fingers, Vector3.back), new Vector3(side * 0.12f, -0.9f, 0f), new Vector3(side * 0.6f, -0.2f, 0f), initSpec.p3, new Vector3(side * 0.05f, -0.24f, 0f), new Vector3(side * 0.08f, -0.46f, 0f), new Vector3(side * 0.09f, -0.63f, 0f), Vector3.one * 9f, Vector3.one * 9f, 0.062f, 1f);
            for (int i = 0; i < count; i++)
            {
                Vector3 rp = v[i], rn = n[i];
                restVerts[i] = rp;
                verts[i] = Pose(i);

                float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rp.z / WristZ - 0.02f) / 0.14f)); // melts in along her upper arm
                bodyCol[i] = new Color(1f, 1f, 1f, fade);
                creaseUv[i] = new Vector2(Mathf.Abs(rp.x), rp.z / 1.55f);
                creaseCol[i] = new Color(1f, 1f, 1f, fade * Mathf.Clamp01((-rn.y - 0.25f) * 2.5f)); // palm side only
            }

            RecomputeSmoothNormalsInPlace(verts, tris, norms);
            for (int i = 0; i < count; i++) haloVerts[i] = verts[i] + norms[i] * HaloWidth;

            bodyMesh = MakeMesh("PsychicHandBody", verts, bodyUv, bodyCol, tris);
            // First layer only hides what is behind the glass; leave out the faded root or it would cut holes in the other hand.
            var solid = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
                if (bodyCol[tris[i]].a > 0.25f) { solid.Add(tris[i]); solid.Add(tris[i + 1]); solid.Add(tris[i + 2]); }
            bodyMesh.subMeshCount = 2;
            bodyMesh.SetTriangles(solid, 0);
            bodyMesh.SetTriangles(new List<int>(tris), 1);
            haloMesh = MakeMesh("PsychicHandHalo", haloVerts, haloUv, bodyCol, tris);
            creaseMesh = MakeMesh("PsychicHandCrease", verts, creaseUv, creaseCol, tris);

            EnsureMaterials();
            Root = new GameObject(side < 0f ? "Dandadan_LeftBigHand" : "Dandadan_RightBigHand");
            UnityEngine.Object.DontDestroyOnLoad(Root);
            AddLayer("Glass", bodyMesh, depthMat, glassMat);
            AddLayer("Halo", haloMesh, haloMat);
            AddLayer("Crease", creaseMesh, creaseMat);
        }

        /// <summary>Live procedural pose animation (0=Auto Cycle, 1=Guard Arch, 2=Psychic Grab, 3=Palm Blast, 4=Victory Spread).</summary>
        /// <summary>Start without easing from wherever the hand was last seen.</summary>
        public void Restart() { fresh = true; }

        /// <param name="elbow">her own arm, in Root space (Root sits at her shoulder)</param><param name="otherElbow">the other arm, to leave room for</param>
        /// <param name="midX">middle of her body</param><param name="wrap">radius around her own arm</param>
        public void UpdatePose(int poseMode, float time, float dt, Vector3 elbow, Vector3 wrist, Vector3 tip, Vector3 otherElbow, Vector3 otherTip, float midX, float reach, float follow, float wrap, HerHand her, float heart)
        {
            dt = Mathf.Min(dt, 0.05f);
            Vector3 dir = (tip - wrist).normalized;
            if (fresh) { lastMode = poseMode; poseBlend = 1f; easedDir = dir; }
            if (poseMode != lastMode) { fromSpec = shownSpec; poseBlend = 0f; lastMode = poseMode; }
            poseBlend = Mathf.Min(1f, poseBlend + dt / PoseBlendTime);
            PoseSpec spec = EvalPoseSpec(poseMode, time, side);
            if (poseBlend < 1f) spec = LerpPose(fromSpec, spec, Mathf.SmoothStep(0f, 1f, poseBlend));
            shownSpec = spec;
            easedDir = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(easedDir, dir), 1f - Mathf.Exp(-dt / 0.12f)) * easedDir;
            dir = easedDir;
            together = fresh ? heart : Mathf.Lerp(together, heart, 1f - Mathf.Exp(-dt / 0.18f));
            BendFingers(spec, time, her, fresh ? 1f : 1f - Mathf.Exp(-dt / 0.07f));

            // Leave the way her own hand points. A raised arm carries the giant hand along; a hanging one swings up beside her.
            float raised = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f + dir.y));
            Vector3 aim = new Vector3(side * Mathf.Max(side * dir.x, -0.1f), dir.y, dir.z * 0.25f); // stay flat to the viewer, never lean across her
            Vector3 fingers = Vector3.Lerp(spec.fingers, aim, raised * follow).normalized;
            Vector3 p1 = tip + dir * (reach * Mathf.Lerp(0.6f, 1f, raised));
            Vector3 p3 = Vector3.Lerp(spec.p3, tip + dir * reach + fingers * 0.3f, raised * 0.75f);
            // Keep each arm on its own side of the body, so the two never cut into each other.
            p1.x = KeepOut(p1.x, midX, 0.16f);
            float out3 = KeepOut(p3.x, midX, 0.56f);
            p3.y += Mathf.Abs(out3 - p3.x) * 0.6f; // pushed aside: rise too, or the giant wrist folds sharply
            p3.x = out3;
            fingers = (fingers + (p3 - p1).normalized * 0.35f).normalized;
            Quaternion rot = Quaternion.LookRotation(fingers, Vector3.back);
            thumbReach = Vector3.zero;
            if (together > 0.001f)
            {
                // Both hands make one shape: hold up the same shape, blown up, above her head.
                float grow = HandScale * (joint[1, 0].z - WristZ) / Mathf.Max(her.size, 0.01f);
                Quaternion tilt = Quaternion.Euler(0f, 0f, side * 22f); // tops lean in: two round lobes and a pointed bottom
                her.rot = tilt * her.rot;
                Vector3 big = new Vector3(midX, 0.82f, 0f) + tilt * (wrist - her.middle) * grow;
                float inner = 9f; // slide sideways until the fingertips just touch the other hand's
                for (int i = 0; i < Thumb; i++)
                    inner = Mathf.Min(inner, side * (her.rot * ((Bend(i, fingerTip[i], Vector3.one) - new Vector3(side * CenterX, 0f, WristZ)) * HandScale)).x);
                big.x = midX + side * (0.03f - inner);
                Vector3 at = big + her.rot * ((Bend(Thumb, fingerTip[Thumb], Vector3.one) - new Vector3(side * CenterX, 0f, WristZ)) * HandScale);
                Vector3 meet = new Vector3(midX + side * 0.02f, 0.82f + (her.low - her.middle.y) * grow - 0.20f, 0f);
                thumbReach = Quaternion.Inverse(her.rot) * (meet - at) * (together / HandScale);
                p3 = Vector3.Lerp(p3, big, together);
                rot = Quaternion.Slerp(rot, her.rot, together);
                fingers = rot * Vector3.forward;
            }
            Vector3 p2 = p3 - fingers * Mathf.Clamp((p3 - p1).magnitude * 0.5f, 0.2f, 0.6f);
            p2.x = KeepOut(p2.x, midX, 0.34f);
            BuildArm(rot, p1, p2, p3, elbow, wrist, tip, otherElbow, otherTip, wrap, fresh ? 1f : 1f - Mathf.Exp(-dt / 0.1f));
            fresh = false;
            for (int i = 0; i < restVerts.Length; i++)
                verts[i] = Pose(i);
            RecomputeSmoothNormalsInPlace(verts, meshTris, norms);
            for (int i = 0; i < verts.Length; i++)
                haloVerts[i] = verts[i] + norms[i] * (HaloWidth * Mathf.Lerp(0.5f, 1f, restVerts[i].z / WristZ));
            bodyMesh.vertices = verts;
            creaseMesh.vertices = verts;
            bodyMesh.RecalculateBounds();
            creaseMesh.RecalculateBounds();
        }

        private const float HandScale = 0.72f;

        /// <summary>What her own hand is doing, in Root space.</summary>
        public struct HerHand
        {
            public bool ok;
            public Quaternion rot;     // z = along the palm, y = back of the hand
            public float size;         // wrist to middle knuckle
            public float low;          // height of the thumb tips
            public Vector3 middle;     // middle of the shape both hands make
            public Vector3 thumb0, thumb1; // thumb directions, in the hand's own frame
            public Vector4 knuckle, mid, spread; // degrees, index to pinky
        }

        private static readonly HumanBodyBones[] LeftFingers =
        {
            HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
            HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
            HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal
        };
        private static readonly HumanBodyBones[] RightFingers =
        {
            HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
            HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
            HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal,
            HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal
        };

        public static HerHand ReadHand(Animator anim, bool left, Transform root)
        {
            var h = new HerHand();
            var wristT = anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (wristT == null) return h;
            var p = new Vector3[15];
            for (int i = 0; i < 15; i++)
            {
                var b = anim.GetBoneTransform(left ? LeftFingers[i] : RightFingers[i]);
                if (b == null) return h;
                p[i] = root.InverseTransformPoint(b.position);
            }
            Vector3 wrist = root.InverseTransformPoint(wristT.position);
            Vector3 z = p[3] - wrist, x = (p[9] - p[0]) * (left ? -1f : 1f);
            h.size = z.magnitude;
            h.rot = Quaternion.LookRotation(z, Vector3.Cross(z, x));
            Quaternion inv = Quaternion.Inverse(h.rot);
            for (int f = 0; f < 4; f++)
            {
                Vector3 a = inv * (p[f * 3 + 1] - p[f * 3]).normalized, b = inv * (p[f * 3 + 2] - p[f * 3 + 1]).normalized;
                h.knuckle[f] = Mathf.Atan2(-a.y, a.z) * 57.29578f;
                if (h.knuckle[f] < -60f) h.knuckle[f] += 360f; // a tight fist folds past the palm
                h.mid[f] = Vector3.Angle(a, b);
                h.spread[f] = Mathf.Clamp(a.x * 57.29578f, -35f, 35f);
            }
            h.thumb0 = inv * (p[13] - p[12]).normalized;
            h.thumb1 = inv * (p[14] - p[13]).normalized;
            h.low = p[14].y;
            h.middle = (p[2] + p[14]) * 0.5f; // between index and thumb; the caller averages both hands
            h.ok = true;
            return h;
        }

        /// <summary>0..1: do index and thumb of both hands meet, like when she makes a heart?</summary>
        public static float HandsTogether(Animator anim)
        {
            var li = anim.GetBoneTransform(HumanBodyBones.LeftIndexDistal); var ri = anim.GetBoneTransform(HumanBodyBones.RightIndexDistal);
            var lt = anim.GetBoneTransform(HumanBodyBones.LeftThumbDistal); var rt = anim.GetBoneTransform(HumanBodyBones.RightThumbDistal);
            var lw = anim.GetBoneTransform(HumanBodyBones.LeftHand); var lk = anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            if (li == null || ri == null || lt == null || rt == null || lw == null || lk == null) return 0f;
            float far = Mathf.Max((li.position - ri.position).magnitude, (lt.position - rt.position).magnitude) / Mathf.Max((lw.position - lk.position).magnitude, 1e-4f);
            float unit = Mathf.Max((lw.position - lk.position).magnitude, 1e-4f);
            float tall = (li.position.y + ri.position.y - lt.position.y - rt.position.y) * 0.5f / unit;
            float met = Mathf.Min(1.7f - far, (tall - 0.6f) * 2f) / 0.7f; // fingertips meet above, thumbs meet below
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(met));
        }

        // Find the joints of the giant hand and which finger each point belongs to.
        private void RigFingers(List<Vector3> v)
        {
            float[] fx = { 0.41f, 0.58f, 0.75f, 0.92f }, z1 = { 1.10f, 1.14f, 1.11f, 1.05f }, z2 = { 1.25f, 1.31f, 1.26f, 1.17f }, zt = { 1.41f, 1.50f, 1.44f, 1.33f };
            for (int f = 0; f < 4; f++)
                for (int j = 0; j < 4; j++)
                {
                    float z = j == 0 ? 0.95f : j == 1 ? z1[f] : j == 2 ? z2[f] : zt[f], y0 = 9f, y1 = -9f;
                    foreach (var p in v)
                        if (Mathf.Abs(Mathf.Abs(p.x) - fx[f]) < 0.08f && Mathf.Abs(p.z - z) < 0.05f) { y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); }
                    var at = new Vector3(side * fx[f], y1 > y0 ? (y0 + y1) * 0.5f : 0f, z);
                    if (j < 3) joint[f, j] = at; else fingerTip[f] = at;
                }
            joint[Thumb, 0] = new Vector3(side * 0.38f, -0.13f, 0.48f);
            joint[Thumb, 1] = new Vector3(side * 0.27f, -0.24f, 0.68f);
            joint[Thumb, 2] = new Vector3(side * 0.20f, -0.31f, 0.82f);
            fingerTip[Thumb] = new Vector3(side * 0.13f, -0.37f, 0.95f);
            Vector3 axis = (fingerTip[Thumb] - joint[Thumb, 0]).normalized;
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 p = v[i];
                float ax = Mathf.Abs(p.x);
                fingerOf[i] = -1;
                if (p.z > KnuckleZ && ax > 0.30f)
                {
                    int f = ax > 0.84f ? 3 : ax > 0.67f ? 2 : ax > 0.486f ? 1 : 0;
                    fingerOf[i] = f;
                    fingerWeight[i] = new Vector3(Step(0.88f, 1.02f, p.z), Step(joint[f, 1].z - 0.06f, joint[f, 1].z + 0.06f, p.z), Step(joint[f, 2].z - 0.05f, joint[f, 2].z + 0.05f, p.z));
                    continue;
                }
                float s = Vector3.Dot(p - joint[Thumb, 0], axis);
                float near = 1f - Step(0.13f, 0.22f, SegmentDistance(p, joint[Thumb, 0], fingerTip[Thumb]));
                if (near <= 0f || s < -0.06f) continue;
                fingerOf[i] = Thumb;
                fingerWeight[i] = new Vector3(Step(-0.06f, 0.16f, s), Step(0.18f, 0.32f, s), Step(0.36f, 0.48f, s)) * near;
            }
        }

        // Fingers are never still: they ripple on their own, lean toward whatever her own fingers do, and copy a clear sign exactly.
        private void BendFingers(PoseSpec spec, float time, HerHand her, float ease)
        {
            float[] fan = { -0.32f, -0.07f, 0.15f, 0.44f }, curl = { 0.28f, 0.20f, 0.30f, 0.45f };
            float lo = 999f, hi = -999f;
            for (int f = 0; f < 4; f++) { float a = her.knuckle[f] + her.mid[f]; lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, a); }
            float copy = her.ok ? Mathf.Max(Step(70f, 130f, hi - lo), together) : 0f; // some fingers up and some folded = a sign
            float lean = her.ok ? 0.08f : 0f;
            for (int f = 0; f < 4; f++)
            {
                float own = Mathf.Clamp(curl[f] * spec.curlScale + spec.curlAdd, -0.1f, 1.35f) * 18f;
                float ph = time * 1.9f - f * 0.75f + (side > 0f ? 1.1f : 0f);
                float a = own + Mathf.Sin(ph) * 7f, b = own + 4f + Mathf.Sin(ph - 0.6f) * 9f;
                a = Mathf.Lerp(a + her.knuckle[f] * lean, her.knuckle[f] - 5f, copy);
                b = Mathf.Lerp(b + her.mid[f] * lean, her.mid[f] - 5f, copy);
                float c = b * 0.75f;
                float s = Mathf.Lerp(side * fan[f] * spec.fanScale * 50f, her.spread[f] + side * fan[f] * 18f, copy);
                Turn3(f, Quaternion.Euler(0f, s, 0f) * Quaternion.Euler(a, 0f, 0f), Quaternion.Euler(b, 0f, 0f), Quaternion.Euler(c, 0f, 0f), ease);
            }
            Quaternion t0 = Quaternion.Euler(Mathf.Sin(time * 1.5f + side) * 4f, side * Mathf.Sin(time * 1.1f + side) * 5f, 0f), t1 = Quaternion.identity, t2 = Quaternion.identity;
            if (her.ok)
            {
                float k = Mathf.Lerp(0.15f, 1f, copy);
                Quaternion a = Quaternion.FromToRotation(joint[Thumb, 1] - joint[Thumb, 0], her.thumb0);
                Quaternion b = Quaternion.Inverse(a) * Quaternion.FromToRotation(joint[Thumb, 2] - joint[Thumb, 1], her.thumb1);
                t0 = Quaternion.Slerp(t0, a, k); t1 = Quaternion.Slerp(t1, b, k); t2 = Quaternion.Slerp(t2, b, k * 0.7f);
            }
            Turn3(Thumb, t0, t1, t2, ease);
        }

        private void Turn3(int f, Quaternion a, Quaternion b, Quaternion c, float ease)
        {
            bend[f, 0] = ease >= 1f ? a : Quaternion.Slerp(bend[f, 0], a, ease);
            bend[f, 1] = ease >= 1f ? b : Quaternion.Slerp(bend[f, 1], b, ease);
            bend[f, 2] = ease >= 1f ? c : Quaternion.Slerp(bend[f, 2], c, ease);
        }

        private Vector3 Bend(int f, Vector3 p, Vector3 w)
        {
            for (int j = 2; j >= 0; j--)
                if (w[j] > 0f) p = joint[f, j] + Quaternion.Slerp(Quaternion.identity, bend[f, j], w[j]) * (p - joint[f, j]);
            if (f == Thumb) p += thumbReach * ((w.x + w.y + w.z) / 3f);
            return p;
        }

        private float KeepOut(float x, float midX, float gap) { return midX + side * Mathf.Max(side * (x - midX), gap); }

        // Size of the source forearm at each curve sample, so it can be fitted to any thickness.
        private void MeasureForearm(List<Vector3> v)
        {
            for (int i = 0; i <= Steps; i++)
            {
                float z = WristZ * i / Steps, x0 = 9f, x1 = -9f, y0 = 9f, y1 = -9f;
                foreach (var p in v)
                {
                    if (Mathf.Abs(p.z - z) > 0.03f) continue;
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x);
                    y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
                }
                profile[i] = x1 > x0 ? new Vector4((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (x1 - x0) * 0.5f, (y1 - y0) * 0.5f)
                           : i > 0 ? profile[i - 1] : new Vector4(side * CenterX, 0f, 0.09f, 0.09f);
            }
        }

        // Down her own arm (upper arm, elbow, wrist, fingertips), then on along a free curve to the giant hand.
        private void BuildArm(Quaternion facing, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 elbow, Vector3 wrist, Vector3 tip, Vector3 otherElbow, Vector3 otherTip, float wrap, float turn)
        {
            Vector3 root = elbow * 0.3f; // Root is her shoulder
            float toElbow = (elbow - root).magnitude, toWrist = toElbow + (wrist - elbow).magnitude, own = toWrist + (tip - wrist).magnitude;
            for (int i = 0; i <= Steps; i++)
            {
                if (i <= OwnSteps)
                {
                    float d = own * i / OwnSteps;
                    armPos[i] = d < toElbow ? Vector3.Lerp(root, elbow, d / toElbow)
                              : d < toWrist ? Vector3.Lerp(elbow, wrist, (d - toElbow) / (toWrist - toElbow))
                              : Vector3.Lerp(wrist, tip, (d - toWrist) / (own - toWrist));
                    // Never fatter than half the way to the other arm, so the two wraps can't cut into each other.
                    float r = wrap * Mathf.Lerp(1f, 1.25f, (d - toElbow) / (toWrist - toElbow)); // her hand is wider than her arm
                    float room = 0.5f * SegmentDistance(armPos[i], otherElbow, otherTip);
                    armRadius[i] = Mathf.Min(r, Mathf.Max(room, wrap * 0.6f));
                    continue;
                }
                float u = (float)(i - OwnSteps) / (Steps - OwnSteps), w = 1f - u;
                armPos[i] = tip * (w * w * w) + p1 * (3f * w * w * u) + p2 * (3f * w * u * u) + p3 * (u * u * u);
                armRadius[i] = armRadius[OwnSteps];
            }
            // Round off the elbow and the spot where the free curve takes over.
            for (int pass = 0; pass < 3; pass++)
            {
                Array.Copy(armPos, armTmp, Steps + 1);
                Array.Copy(armRadius, radiusTmp, Steps + 1);
                for (int i = 1; i < Steps; i++)
                {
                    armPos[i] = armTmp[i] * 0.5f + (armTmp[i - 1] + armTmp[i + 1]) * 0.25f;
                    armRadius[i] = radiusTmp[i] * 0.5f + (radiusTmp[i - 1] + radiusTmp[i + 1]) * 0.25f;
                }
            }

            // The giant palm faces the viewer; that facing is carried back down the curve without twisting.
            Vector3 tan;
            handRot = Quaternion.Slerp(handRot, facing, turn);
            armRot[Steps] = handRot;
            for (int i = Steps - 1; i >= 0; i--)
            {
                tan = armPos[i + 1] - armPos[Mathf.Max(0, i - 1)];
                armRot[i] = tan.sqrMagnitude < 1e-8f ? armRot[i + 1] : Quaternion.FromToRotation(armRot[i + 1] * Vector3.forward, tan) * armRot[i + 1];
            }
        }

        private static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            return (p - a - ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f))).magnitude;
        }


        private static PoseSpec GetBasePose(int idx, float side)
        {
            switch (idx)
            {
                case 2: // Psychic Grab: claws
                    return new PoseSpec { p3 = new Vector3(side * 0.56f, 0.12f, 0.25f), fingers = new Vector3(side * 0.05f, 1f, 0.05f), fanScale = 0.9f, curlScale = 1.5f, curlAdd = 0.35f };
                case 3: // Palm Blast: pushed at the viewer, wide open
                    return new PoseSpec { p3 = new Vector3(side * 0.52f, -0.08f, 0.60f), fingers = new Vector3(side * 0.02f, 1f, -0.12f), fanScale = 1.4f, curlScale = 0.2f, curlAdd = -0.05f };
                case 4: // Victory Spread: high and wide
                    return new PoseSpec { p3 = new Vector3(side * 0.85f, 0.62f, 0f), fingers = new Vector3(side * 0.45f, 1f, 0f), fanScale = 1.35f, curlScale = 0.4f, curlAdd = 0f };
                default: // 1: Guard Arch: both palms up beside her
                    return new PoseSpec { p3 = new Vector3(side * 0.62f, 0.30f, 0.05f), fingers = new Vector3(side * 0.12f, 1f, 0f), fanScale = 0.9f, curlScale = 0.6f, curlAdd = 0f };
            }
        }

        private static PoseSpec LerpPose(PoseSpec a, PoseSpec b, float t)
        {
            return new PoseSpec
            {
                p3 = Vector3.Lerp(a.p3, b.p3, t),
                fingers = Vector3.Lerp(a.fingers, b.fingers, t),
                fanScale = Mathf.Lerp(a.fanScale, b.fanScale, t),
                curlScale = Mathf.Lerp(a.curlScale, b.curlScale, t),
                curlAdd = Mathf.Lerp(a.curlAdd, b.curlAdd, t)
            };
        }

        private static PoseSpec EvalPoseSpec(int poseMode, float time, float side)
        {
            PoseSpec spec;
            if (poseMode == 0)
            {
                // Auto Cycle: hold each pose ~2.2s, smoothly morph over ~1.0s
                const float slotDur = 3.2f;
                int[] seq = { 1, 2, 3, 4 };
                float phase = (time / slotDur) % seq.Length;
                if (phase < 0f) phase += seq.Length;
                int i0 = (int)phase;
                int i1 = (i0 + 1) % seq.Length;
                float frac = phase - i0;
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((frac - 0.68f) / 0.32f));
                spec = LerpPose(GetBasePose(seq[i0], side), GetBasePose(seq[i1], side), blend);
            }
            else
            {
                spec = GetBasePose(poseMode, side);
            }

            // Subtle organic psychic breathing / floating motion
            float ph = time * 1.9f + (side > 0f ? 0.85f : 0f);
            float bobY = Mathf.Sin(ph) * 0.045f;
            float swayX = Mathf.Cos(ph * 0.7f) * 0.03f * side;
            float fingerWave = Mathf.Sin(ph * 1.15f) * 0.07f;
            spec.p3 += new Vector3(swayX * 1.2f, bobY, Mathf.Sin(ph * 0.8f) * 0.025f);
            spec.curlAdd += fingerWave;
            return spec;
        }

        private static void RecomputeSmoothNormalsInPlace(Vector3[] v, int[] tris, Vector3[] n)
        {
            for (int i = 0; i < n.Length; i++) n[i] = Vector3.zero;
            for (int i = 0; i < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                Vector3 f = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                n[a] += f; n[b] += f; n[c] += f;
            }
            for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized;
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

        /// <summary>Rest mesh (flat hand on a short straight forearm) -> procedural pose, root at the origin.</summary>
        private Vector3 Pose(int i)
        {
            const float handSize = HandScale;
            Vector3 p = restVerts[i];
            if (fingerOf[i] >= 0) p = Bend(fingerOf[i], p, fingerWeight[i]);

            // Arm: sweep along the curve built by BuildArm, snug around her own arm and full size at the giant wrist.
            float u = Mathf.Clamp01(p.z / WristZ), f = u * Steps;
            int k = Mathf.Min((int)f, Steps - 1);
            Vector3 c = Vector3.Lerp(armPos[k], armPos[k + 1], f - k);
            Quaternion rot = Quaternion.Slerp(armRot[k], armRot[k + 1], f - k);
            Vector3 local = new Vector3((p.x - side * CenterX) * handSize, p.y * handSize, (p.z - u * WristZ) * handSize);
            float grown = Mathf.Clamp01((u - OwnEnd) / (1f - OwnEnd));
            grown *= grown; // slim forearm that opens up near the giant wrist
            if (grown < 1f)
            {
                Vector4 pa = profile[k], pb = profile[k + 1];
                float g = f - k;
                float r = Mathf.Lerp(armRadius[k], armRadius[k + 1], f - k);
                Vector3 snug = new Vector3((p.x - Mathf.Lerp(pa.x, pb.x, g)) / Mathf.Lerp(pa.z, pb.z, g) * r, (p.y - Mathf.Lerp(pa.y, pb.y, g)) / Mathf.Lerp(pa.w, pb.w, g) * r, 0f);
                local = Vector3.Lerp(snug, local, grown);
            }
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
