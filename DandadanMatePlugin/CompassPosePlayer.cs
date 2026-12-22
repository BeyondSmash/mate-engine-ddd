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
                return clip;
            }
        }
    }

    public class CompassPoseRunner
    {
        public CompassPoseClip ActiveClip { get; private set; }
        public bool Active { get; private set; }
        public bool Loop { get; set; }
        public float Time { get; private set; }

        private Animator cachedAnim;
        private HumanPoseHandler poseHandler;
        private HumanPose humanPose;

        public void Play(CompassPoseClip clip, bool loop)
        {
            if (clip == null) return;
            ActiveClip = clip;
            Loop = loop;
            Time = 0f;
            Active = true;
        }

        public void Stop()
        {
            Active = false;
            ActiveClip = null;
            Time = 0f;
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

        public bool StepAndApply(Animator anim, float dt, bool frozen)
        {
            if (!Active || ActiveClip == null || !EnsureHandler(anim)) return false;

            if (!frozen)
                Time += dt;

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

            float fadeIn = 0.20f;
            float fadeOut = 0.25f;
            float w = 1f;
            if (Time < fadeIn)
                w = Mathf.Clamp01(Time / fadeIn);
            else if (!Loop && (ActiveClip.Duration - Time) < fadeOut)
                w = Mathf.Clamp01((ActiveClip.Duration - Time) / fadeOut);

            float fPos = Time * ActiveClip.Fps;
            int f0 = Mathf.Clamp((int)fPos, 0, ActiveClip.NumFrames - 1);
            int f1 = Mathf.Min(f0 + 1, ActiveClip.NumFrames - 1);
            float frac = Mathf.Clamp01(fPos - f0);

            int row0 = f0 * ActiveClip.MuscleCount;
            int row1 = f1 * ActiveClip.MuscleCount;

            poseHandler.GetHumanPose(ref humanPose);

            Vector3 rawPos = Vector3.Lerp(ActiveClip.BodyPositions[f0], ActiveClip.BodyPositions[f1], frac);
            // Anchor XZ relative to clip start and soft-clamp horizontal drift & extreme Y so no animation ever teleports off-screen
            Vector3 startPos = ActiveClip.BodyPositions[0];
            float dx = rawPos.x - startPos.x;
            float dz = rawPos.z - startPos.z;
            float clampedX = (float)Math.Tanh(dx / 0.35f) * 0.25f;
            float clampedZ = (float)Math.Tanh(dz / 0.35f) * 0.20f;
            float clampedY = Mathf.Clamp(rawPos.y, 0.40f, 1.30f);
            Vector3 targetPos = new Vector3(clampedX, clampedY, clampedZ);
            Quaternion targetRot = Quaternion.Slerp(ActiveClip.BodyRotations[f0], ActiveClip.BodyRotations[f1], frac);

            humanPose.bodyPosition = Vector3.Lerp(humanPose.bodyPosition, targetPos, w);
            humanPose.bodyRotation = Quaternion.Slerp(humanPose.bodyRotation, targetRot, w);

            int count = Mathf.Min(humanPose.muscles.Length, ActiveClip.MuscleCount);
            for (int m = 0; m < count; m++)
            {
                float targetM = Mathf.Lerp(ActiveClip.Muscles[row0 + m], ActiveClip.Muscles[row1 + m], frac);
                humanPose.muscles[m] = Mathf.Lerp(humanPose.muscles[m], targetM, w);
            }

            poseHandler.SetHumanPose(ref humanPose);
            return true;
        }
    }
}
