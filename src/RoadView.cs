using System;
using UnityEngine;

namespace LyricRide
{
    // Where things over the road appear on screen. Follows the camera's heading loosely and ignores its lean,
    // so the lyrics swing and stay level like something standing in the scene.
    public class RoadView
    {
        const float Smoothing = 0.3f;

        Camera camera;
        Vector3 forward;
        float metresAtSign;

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

        // Fixed when the ride starts, so speed effects on the camera also stretch the text.
        public float MetresPerPixel(float screenHeight)
        {
            if (metresAtSign <= 0f)
                metresAtSign = 2f * Stage.SignDistance * (float)Math.Tan(Math.Min(camera.fieldOfView, 80f) * Math.PI / 360);
            return metresAtSign / screenHeight;
        }

        // Turns a pose placed in metres over the road into screen pixels.
        public bool Project(ref Pose p, float width, float height)
        {
            float metres = MetresPerPixel(height);
            float flat = (float)Math.Sqrt(forward.x * forward.x + forward.z * forward.z);
            if (flat < 0.01f) return false;
            var right = new Vector3(forward.z / flat, 0f, -forward.x / flat);
            var up = new Vector3(-forward.x * forward.y / flat, flat, -forward.z * forward.y / flat);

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

        static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
    }
}
