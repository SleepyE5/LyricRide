using System;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LyricRide
{
    // A real canvas in the scene, so trees and bridges can pass in front and the game's bloom applies.
    public class SceneSign
    {
        GameObject root;

        public RectTransform Root { get; private set; }
        public Material LitMaterial { get; private set; }
        public Material GlowMaterial { get; private set; }
        public Material DimMaterial { get; private set; }

        // Ignores depth, so whatever is behind a roof or a tree still shows faintly.
        public Material GhostMaterial { get; private set; }
        public bool Alive => root != null;

        public void Build(RoadView road, float glow, int layer)
        {
            Remove();
            root = new GameObject("LyricRide Sign");
            root.layer = layer;
            var canvas = root.AddComponent(Il2CppType.Of<Canvas>()).Cast<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = road.Camera;
            Root = root.transform.Cast<RectTransform>();
            Root.sizeDelta = new Vector2(200f, 200f);
            Root.SetParent(road.Camera.transform, false);
            Root.localPosition = new Vector3(0f, 0f, 0f);
            Root.localScale = new Vector3(1f, 1f, 1f);
            LitMaterial = Tinted(glow);
            GlowMaterial = Tinted(glow * 0.7f);
            DimMaterial = Tinted(1f);
            GhostMaterial = Tinted(1f);
            GhostMaterial.SetFloat("unity_GUIZTestMode", 8f);
            Plugin.Logger.LogInfo($"Scene sign: camera {road.Camera.name}, mask {road.Camera.cullingMask}, layer {layer}, shader {LitMaterial.shader.name}, queue {LitMaterial.renderQueue}");
        }

        static Material Tinted(float brightness)
        {
            var material = new Material(Graphic.defaultGraphicMaterial);
            material.hideFlags = (HideFlags)61;
            material.SetColor("_Color", new Color(brightness, brightness, brightness, 1f));
            return material;
        }

        public void Follow(RoadView road)
        {
            if (root != null) Root.rotation = Quaternion.LookRotation(road.Forward, road.Up);
        }

        public void Remove()
        {
            if (root != null) Object.Destroy(root);
            foreach (var material in new[] { LitMaterial, GlowMaterial, DimMaterial, GhostMaterial })
                if (material != null) Object.Destroy(material);
            root = null;
            Root = null;
            LitMaterial = GlowMaterial = DimMaterial = GhostMaterial = null;
        }
    }
}
