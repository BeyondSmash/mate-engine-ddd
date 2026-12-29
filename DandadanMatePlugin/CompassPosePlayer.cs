using System;
using System.IO;
using UnityEngine;

namespace DandadanMatePlugin
{
    public class CompassPoseClip
    {
        public string Name;
        public string Category;
        public float Fps;
        public float Duration;
        public int NumFrames;
        public int MuscleCount;
        public Vector3[] BodyPositions;
        public Quaternion[] BodyRotations;
        public float[] Muscles; // flat [NumFrames * MuscleCount]

        public static CompassPoseClip Load(string path, string category)
        {
            using (var fs = File.OpenRead(path))
            using (var br = new BinaryReader(fs))
            {
                var magic = br.ReadBytes(4);
                if (magic.Length < 4 || magic[0] != 'C' || magic[1] != 'M' || magic[2] != 'U' || magic[3] != 'S')
                    return null;

                uint version = br.ReadUInt32();
                if (version != 1) return null;

                var clip = new CompassPoseClip
                {
                    Name = Path.GetFileNameWithoutExtension(path),
                    Category = category,
                    Fps = br.ReadSingle(),
                    Duration = br.ReadSingle(),
                    NumFrames = br.ReadInt32(),
                    MuscleCount = br.ReadInt32(),
                };

                clip.BodyPositions = new Vector3[clip.NumFrames];
                clip.BodyRotations = new Quaternion[clip.NumFrames];
                clip.Muscles = new float[clip.NumFrames * clip.MuscleCount];

                for (int f = 0; f < clip.NumFrames; f++)
                {
                    float rx = br.ReadSingle();
                    float ry = br.ReadSingle();
                    float rz = br.ReadSingle();
                    float qx = br.ReadSingle();
                    float qy = br.ReadSingle();
                    float qz = br.ReadSingle();
                    float qw = br.ReadSingle();
                    clip.BodyPositions[f] = new Vector3(rx, ry, rz);
                    clip.BodyRotations[f] = new Quaternion(qx, qy, qz, qw);

                    int row = f * clip.MuscleCount;
                    for (int m = 0; m < clip.MuscleCount; m++)
                        clip.Muscles[row + m] = br.ReadSingle();
                }
                clip.SmoothLegGlitches();
                return clip;
            }
        }

        // Some recordings have legs that jump in a single frame (camera cuts, impossible knee twists). Drop lone bad frames,
        // then spread what is left over about a third of a second. Ordinary movement stays below the threshold and is untouched.
        private void SmoothLegGlitches()
        {
            const float jump = 0.35f;
            const int reach = 5, firstLeg = 21, lastLeg = 36;
            int n = NumFrames;
            if (n < 5) return;
            float[] s = new float[n], o = new float[n], near = new float[n], w5 = new float[5];
            for (int m = firstLeg; m <= lastLeg && m < MuscleCount; m++)
            {
                for (int i = 0; i < n; i++) { s[i] = Mathf.Clamp(Muscles[i * MuscleCount + m], -1.5f, 1.5f); near[i] = 0f; }
                for (int i = 0; i < n; i++)
                {
                    for (int k = 0; k < 5; k++) w5[k] = s[Mathf.Clamp(i + k - 2, 0, n - 1)];
                    Array.Sort(w5);
                    o[i] = Mathf.Abs(s[i] - w5[2]) > jump ? w5[2] : s[i];
                }
                for (int i = 1; i < n; i++)
                    if (Mathf.Abs(o[i] - o[i - 1]) > jump)
                        for (int k = -reach; k < reach; k++)
                            if (i + k >= 0 && i + k < n) near[i + k] = Mathf.Max(near[i + k], 1f - Mathf.Abs(k + 0.5f) / (reach + 0.5f));
                for (int i = 0; i < n; i++)
                {
                    float v = o[i];
                    if (near[i] > 0f)
                    {
                        float sum = 0f, wt = 0f;
                        for (int k = -reach; k <= reach; k++)
                        {
                            float g = Mathf.Exp(-k * k / 8f);
                            sum += g * o[Mathf.Clamp(i + k, 0, n - 1)]; wt += g;
                        }
                        v = Mathf.Lerp(v, sum / wt, Mathf.Clamp01(near[i] * 1.6f));
                    }
                    Muscles[i * MuscleCount + m] = v;
                }
            }
        }
    }

    public class CompassPoseRunner
    {
        public CompassPoseClip ActiveClip { get; private set; }
        public bool Active { get; private set; }
        public bool Loop { get; set; }
        public float Time { get; private set; }
        public float MinBodyY = 0.40f; // lowered during the fall so on-the-ground frames aren't lifted into the air
        private float elapsedTotal;

        private Animator cachedAnim;
        private HumanPoseHandler poseHandler;
        private HumanPose humanPose;

        // Anatomical snapshot crossfade state (smooth C2 quintic transition across ANY clip switch or stop)
        private bool hasSnapshot = false;
        private Vector3 snapPos;
        private Quaternion snapRot = Quaternion.identity;
        private float[] snapMuscles;
        private float snapBlendElapsed = 0f;
        private float snapBlendDuration = 0.38f;
        private bool fadeOutOnly = false;

        public bool IsCrossfading => hasSnapshot && fadeOutOnly;

        // The pose as animated, before foot planting, arm spread and the like are added on top. Blends must start from this one:
        // starting from the finished pose adds those corrections twice, and her hips and legs jump when a clip begins.
        private HumanPose rawPose;
        private Animator rawAnim;
        private int rawFrame = -10;

        /// <summary>Call every LateUpdate right after StepAndApply, before anything else touches the bones.</summary>
        public void RecordPose(Animator anim)
        {
            if (!EnsureHandler(anim)) return;
            poseHandler.GetHumanPose(ref rawPose);
            rawAnim = anim;
            rawFrame = UnityEngine.Time.frameCount;
        }

        private static float QuinticSmooth(float x)
        {
            float t = Mathf.Clamp01(x);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static Quaternion ShortestSlerp(Quaternion a, Quaternion b, float t)
        {
            if (Quaternion.Dot(a, b) < 0f)
                b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
            return Quaternion.Slerp(a, b, t);
        }

        public void CaptureSnapshot(Animator anim, float blendDuration = 0.38f)
        {
            if (anim == null || !EnsureHandler(anim)) return;
            try
            {
                bool raw = rawAnim == anim && UnityEngine.Time.frameCount - rawFrame <= 1;
                if (!raw) poseHandler.GetHumanPose(ref humanPose);
                HumanPose from = raw ? rawPose : humanPose;
                snapPos = from.bodyPosition;
                snapRot = from.bodyRotation;
                if (from.muscles != null)
                {
                    if (snapMuscles == null || snapMuscles.Length != from.muscles.Length)
                        snapMuscles = new float[from.muscles.Length];
                    Array.Copy(from.muscles, snapMuscles, from.muscles.Length);
                }
                hasSnapshot = true;
                snapBlendElapsed = 0f;
                snapBlendDuration = Mathf.Max(0.05f, blendDuration);
                fadeOutOnly = false;
            }
            catch { hasSnapshot = false; }
        }

        public void BeginFadeOut(Animator anim, float duration = 0.35f)
        {
            if (anim != null) CaptureSnapshot(anim, duration);
            Active = false;
            ActiveClip = null;
            Time = 0f;
            fadeOutOnly = hasSnapshot;
        }

        public void Play(CompassPoseClip clip, bool loop, float startTime = 0f)
        {
            if (clip == null) return;
            ActiveClip = clip;
            Loop = loop;
            Time = startTime;
            elapsedTotal = hasSnapshot ? 1f : 0f; // the snapshot blend is the fade-in; don't start a second one when it ends
            fadeOutOnly = false;
            Active = true;
        }

        public void Stop()
        {
            Active = false;
            ActiveClip = null;
            Time = 0f;
            hasSnapshot = false;
            fadeOutOnly = false;
        }

        public void ResetCache()
        {
            cachedAnim = null;
            if (poseHandler != null)
            {
                try { poseHandler.Dispose(); } catch { }
                poseHandler = null;
            }
        }

        private bool EnsureHandler(Animator anim)
        {
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman) return false;
            if (anim != cachedAnim || poseHandler == null)
            {
                ResetCache();
                cachedAnim = anim;
                poseHandler = new HumanPoseHandler(anim.avatar, anim.transform);
            }
            return true;
        }

        private static void SampleClipFrame(CompassPoseClip clip, float timeSec, float minBodyY, out Vector3 outPos, out Quaternion outRot, float[] outMuscles, int muscleLen)
        {
            float fPos = timeSec * clip.Fps;
            int f0 = Mathf.Clamp((int)fPos, 0, clip.NumFrames - 1);
            int f1 = Mathf.Min(f0 + 1, clip.NumFrames - 1);
            float frac = Mathf.Clamp01(fPos - f0);
            int row0 = f0 * clip.MuscleCount;
            int row1 = f1 * clip.MuscleCount;

            Vector3 rawPos = Vector3.Lerp(clip.BodyPositions[f0], clip.BodyPositions[f1], frac);
            // Anchor XZ relative to clip start and soft-clamp horizontal drift & extreme Y so no animation ever teleports off-screen
            Vector3 startPos = clip.BodyPositions[0];
            float dx = rawPos.x - startPos.x;
            float dz = rawPos.z - startPos.z;
            // Avoid stripped System.Math.Tanh in Unity 6.2 IL!
            float tx = Mathf.Clamp(dx / 0.35f, -10f, 10f);
            float tz = Mathf.Clamp(dz / 0.35f, -10f, 10f);
            float ex = Mathf.Exp(2f * tx);
            float ez = Mathf.Exp(2f * tz);
            float clampedX = ((ex - 1f) / (ex + 1f)) * 0.25f;
            float clampedZ = ((ez - 1f) / (ez + 1f)) * 0.20f;
            float clampedY = Mathf.Clamp(rawPos.y, minBodyY, 1.30f);
            outPos = new Vector3(clampedX, clampedY, clampedZ);
            outRot = ShortestSlerp(clip.BodyRotations[f0], clip.BodyRotations[f1], frac);

            int count = Mathf.Min(muscleLen, clip.MuscleCount);
            for (int m = 0; m < count; m++)
                outMuscles[m] = Mathf.Lerp(clip.Muscles[row0 + m], clip.Muscles[row1 + m], frac);
        }

        private float[] scratchMuscles;
        private float[] loopMuscles;

        public bool StepAndApply(Animator anim, float dt, bool frozen)
        {
            if (!EnsureHandler(anim)) return false;

            // Smooth crossfade out from a captured snapshot into MateEngine's live Animator / PlayableGraph
            if (!Active || ActiveClip == null)
            {
                if (!hasSnapshot || !fadeOutOnly) return false;
                if (!frozen) snapBlendElapsed += dt;
                float u = snapBlendElapsed / snapBlendDuration;
                if (u >= 1f)
                {
                    hasSnapshot = false;
                    fadeOutOnly = false;
                    return false;
                }
                float keepSnap = 1f - QuinticSmooth(u);
                poseHandler.GetHumanPose(ref humanPose);
                humanPose.bodyPosition = Vector3.Lerp(humanPose.bodyPosition, snapPos, keepSnap);
                humanPose.bodyRotation = ShortestSlerp(humanPose.bodyRotation, snapRot, keepSnap);
                if (snapMuscles != null && humanPose.muscles != null)
                {
                    int mc = Mathf.Min(humanPose.muscles.Length, snapMuscles.Length);
                    for (int m = 0; m < mc; m++)
                        humanPose.muscles[m] = Mathf.Lerp(humanPose.muscles[m], snapMuscles[m], keepSnap);
                }
                poseHandler.SetHumanPose(ref humanPose);
                return false;
            }

            if (!frozen)
            {
                Time += dt;
                elapsedTotal += dt;
                if (hasSnapshot) snapBlendElapsed += dt;
            }

            if (Time >= ActiveClip.Duration)
            {
                if (Loop)
                    Time = ActiveClip.Duration > 0.01f ? (Time % ActiveClip.Duration) : 0f;
                else
                {
                    Stop();
                    return false;
                }
            }

            poseHandler.GetHumanPose(ref humanPose);
            int mLen = humanPose.muscles != null ? humanPose.muscles.Length : 0;
            if (scratchMuscles == null || scratchMuscles.Length < mLen) scratchMuscles = new float[mLen];

            SampleClipFrame(ActiveClip, Time, MinBodyY, out Vector3 targetPos, out Quaternion targetRot, scratchMuscles, mLen);

            // Seamless loop-tail crossfade into frame 0 so looped clips never pop at the wrap point
            const float loopBlend = 0.25f;
            if (Loop && ActiveClip.Duration > 0.7f && (ActiveClip.Duration - Time) < loopBlend)
            {
                if (loopMuscles == null || loopMuscles.Length < mLen) loopMuscles = new float[mLen];
                float lb = QuinticSmooth(1f - (ActiveClip.Duration - Time) / loopBlend);
                SampleClipFrame(ActiveClip, 0f, MinBodyY, out Vector3 p0, out Quaternion r0, loopMuscles, mLen);
                targetPos = Vector3.Lerp(targetPos, p0, lb);
                targetRot = ShortestSlerp(targetRot, r0, lb);
                int mc = Mathf.Min(mLen, ActiveClip.MuscleCount);
                for (int m = 0; m < mc; m++)
                    scratchMuscles[m] = Mathf.Lerp(scratchMuscles[m], loopMuscles[m], lb);
            }

            // If transitioning from a captured previous pose snapshot, blend directly snapshot -> new clip (zero idle-flash!)
            if (hasSnapshot)
            {
                float su = snapBlendElapsed / snapBlendDuration;
                if (su >= 1f)
                {
                    hasSnapshot = false;
                }
                else
                {
                    float sw = QuinticSmooth(su);
                    targetPos = Vector3.Lerp(snapPos, targetPos, sw);
                    targetRot = ShortestSlerp(snapRot, targetRot, sw);
                    if (snapMuscles != null)
                    {
                        int mc = Mathf.Min(mLen, Mathf.Min(ActiveClip.MuscleCount, snapMuscles.Length));
                        for (int m = 0; m < mc; m++)
                            scratchMuscles[m] = Mathf.Lerp(snapMuscles[m], scratchMuscles[m], sw);
                    }
                }
            }

            // Smooth C2 quintic fade-in (when no snapshot) and fade-out (returning to MateEngine idle)
            const float fadeIn = 0.35f;
            const float fadeOut = 0.42f;
            float w = 1f;
            if (!hasSnapshot && elapsedTotal < fadeIn)
                w = QuinticSmooth(elapsedTotal / fadeIn);
            else if (!Loop && (ActiveClip.Duration - Time) < fadeOut)
                w = QuinticSmooth((ActiveClip.Duration - Time) / fadeOut);

            humanPose.bodyPosition = Vector3.Lerp(humanPose.bodyPosition, targetPos, w);
            humanPose.bodyRotation = ShortestSlerp(humanPose.bodyRotation, targetRot, w);

            int count = Mathf.Min(mLen, ActiveClip.MuscleCount);
            for (int m = 0; m < count; m++)
                humanPose.muscles[m] = Mathf.Lerp(humanPose.muscles[m], scratchMuscles[m], w);

            poseHandler.SetHumanPose(ref humanPose);
            return true;
        }
    }
}
