using System;
using UnityEngine;

namespace LyricRide
{
    // Where things over the road appear on screen. Follows the camera's heading loosely and ignores its lean,
    // so the lyrics swing and stay level like something standing in the scene.
    public class RoadView
    {
        const float Smoothing = 0.18f, Lean = 0.55f;

        Camera camera;
        Vector3 forward;
        float metresAtSign;
        bool noGround;

        public Vector3 Forward => forward;
        public Camera Camera => camera;

        public bool Find()
        {
            if (camera != null) return true;
            camera = Camera.main;
            if (camera == null) return false;
            forward = camera.transform.forward;
            metresAtSign = 0f;
            return true;
        }

        public void Follow(float dt)
        {
            if (camera == null) return;
            var target = camera.transform.forward;
            float k = 1f - (float)Math.Exp(-dt / Smoothing);
            if (Dot(forward, target) < 0.8f) k = 1f;
            var f = new Vector3(forward.x + (target.x - forward.x) * k, forward.y + (target.y - forward.y) * k, forward.z + (target.z - forward.z) * k);
            float length = (float)Math.Sqrt(Dot(f, f));
            if (length > 0.001f) forward = new Vector3(f.x / length, f.y / length, f.z / length);
        }

        // Leans part of the way with the bike, so corners tilt the text without making it hard to read.
        public Vector3 Up
        {
            get
            {
                var c = camera.transform.up;
                return new Vector3(c.x * Lean, 1f - Lean + c.y * Lean, c.z * Lean);
            }
        }

        // Fixed when the ride starts, so speed effects on the camera also stretch the text.
        public float MetresPerPixel(float screenHeight)
        {
            if (metresAtSign <= 0f)
                metresAtSign = 2f * Stage.SignDistance * (float)Math.Tan(Math.Min(camera.fieldOfView, 80f) * Math.PI / 360);
            return metresAtSign / screenHeight;
        }

        // Finds the road, or whatever is on it, under a point.
        public bool Ground(Vector3 point, out Vector3 ground)
        {
            ground = default;
            if (noGround) return false;
            try
            {
                if (!Physics.Raycast(point, new Vector3(0f, -1f, 0f), out var hit, 12f, camera.cullingMask, QueryTriggerInteraction.Ignore)) return false;
                ground = hit.point;
                ground.y += 0.08f;
                return true;
            }
            catch (Exception e)
            {
                noGround = true;
                Plugin.Logger.LogWarning("No light on the road: " + e.Message);
                return false;
            }
        }

        // Turns a pose placed in metres over the road into screen pixels.
        public bool Project(ref Pose p, float width, float height)
        {
            float metres = MetresPerPixel(height);
            var lean = Up;
            var right = Normal(Cross(lean, forward));
            var up = Cross(forward, right);

            float x = p.X * metres, y = p.Y * metres, z = p.Z;
            var offset = new Vector3(
                right.x * x + up.x * y + forward.x * z,
                right.y * x + up.y * y + forward.y * z,
                right.z * x + up.z * y + forward.z * z);

            var view = camera.transform;
            Vector3 cr = view.right, cu = view.up, cf = view.forward;
            float depth = Dot(offset, cf);
            if (depth < 0.5f) return false;
            float focal = height * 0.5f / (float)Math.Tan(camera.fieldOfView * Math.PI / 360);
            p.X = Dot(offset, cr) * focal / depth;
            p.Y = Dot(offset, cu) * focal / depth;
            p.Scale *= metres * focal / depth;
            p.Rotation += (float)(Math.Atan2(Dot(right, cu), Dot(right, cr)) * 180 / Math.PI);
            return Math.Abs(p.X) < width && Math.Abs(p.Y) < height;
        }

        static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

        static Vector3 Normal(Vector3 v)
        {
            float length = Math.Max(0.0001f, (float)Math.Sqrt(Dot(v, v)));
            return new Vector3(v.x / length, v.y / length, v.z / length);
        }

        static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
    }
}
