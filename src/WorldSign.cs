using System;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LyricRide
{
    // A canvas that rides along with the camera but stays level, so the text sits in the scene like a sign over the road.
    public class WorldSign
    {
        const float Smoothing = 0.3f;

        GameObject root;
        Transform camera;
        Vector3 forward;
        float metres;

        public RectTransform Root { get; private set; }
        public Material LitMaterial { get; private set; }
        public Material GlowMaterial { get; private set; }
        public Material DimMaterial { get; private set; }
        public float Glow = 2.2f;
        float appliedGlow;

        // The canvas goes away with its camera when a scene unloads.
        public bool Lost { get; private set; }

        public bool Ready()
        {
            Lost = false;
            if (root != null && camera != null) { ApplyGlow(); return true; }
            Lost = Root != null;
            Remove();
            var main = Camera.main;
            if (main == null) return false;

            camera = main.transform;
            forward = camera.forward;
            metres = 0f;
            root = new GameObject("LyricRide Sign");
            var canvas = root.AddComponent(Il2CppType.Of<Canvas>()).Cast<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            Root = root.transform.Cast<RectTransform>();
            Root.sizeDelta = new Vector2(0f, 0f);
            Root.SetParent(camera, false);
            Root.localPosition = new Vector3(0f, 0f, 0f);
            Root.localScale = new Vector3(1f, 1f, 1f);
            LitMaterial = NewMaterial();
            GlowMaterial = NewMaterial();
            DimMaterial = NewMaterial();
            appliedGlow = 0f;
            ApplyGlow();
            return true;
        }

        static Material NewMaterial()
        {
            var material = new Material(Graphic.defaultGraphicMaterial);
            material.hideFlags = (HideFlags)61;
            return material;
        }

        void ApplyGlow()
        {
            if (Glow == appliedGlow) return;
            appliedGlow = Glow;
            LitMaterial.SetColor("_Color", new Color(Glow, Glow, Glow, 1f));
            GlowMaterial.SetColor("_Color", new Color(Glow * 0.7f, Glow * 0.7f, Glow * 0.7f, 1f));
        }

        // Fixed when the ride starts, so speed effects on the camera also stretch the text.
        public float MetresPerPixel(float screenHeight)
        {
            if (metres <= 0f)
            {
                var main = Camera.main;
                float fov = main != null ? main.fieldOfView : 60f;
                metres = 2f * Stage.SignDistance * (float)Math.Tan(Math.Min(fov, 80f) * Math.PI / 360);
            }
            return metres / screenHeight;
        }

        public void Follow(float dt)
        {
            if (root == null || camera == null) return;
            var target = camera.forward;
            float k = 1f - (float)Math.Exp(-dt / Smoothing);
            float facing = forward.x * target.x + forward.y * target.y + forward.z * target.z;
            if (facing < 0.8f) k = 1f;
            float x = forward.x + (target.x - forward.x) * k, y = forward.y + (target.y - forward.y) * k, z = forward.z + (target.z - forward.z) * k;
            float length = (float)Math.Sqrt(x * x + y * y + z * z);
            if (length < 0.001f) return;
            forward = new Vector3(x / length, y / length, z / length);
            Root.rotation = Quaternion.LookRotation(forward, new Vector3(0f, 1f, 0f));
        }

        public void Remove()
        {
            if (root != null) Object.Destroy(root);
            foreach (var material in new[] { LitMaterial, GlowMaterial, DimMaterial })
                if (material != null) Object.Destroy(material);
            root = null;
            camera = null;
            Root = null;
            LitMaterial = GlowMaterial = DimMaterial = null;
        }
    }
}
