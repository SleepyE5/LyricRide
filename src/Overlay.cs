using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LyricRide
{
    public class Overlay
    {
        const int UploadsPerFrame = 2;
        const int KeepAlive = 61;

        public class Quad
        {
            public GameObject Object;
            public RectTransform Rect;
            public Image Image;
        }

        class WordView
        {
            public WordArt Art;
            public float Fit = 1f;
            public Quad Shadow, Glow, Flare, GhostDim, GhostLit, Dim, Lit;
            public List<Object> Owned = new List<Object>();
            public bool Sung;
        }

        class LineView
        {
            public Task<WordArt[]> Drawing;
            public WordView[] Words;
            public WordBox[] Boxes;
            public int Uploaded;
            public Quad Spill;
        }

        readonly RectTransform back, front;
        readonly RoadView road = new RoadView();
        readonly SceneSign sign = new SceneSign();
        Placement placement = Placement.Flat;

        // How visible words stay when something is in front of them.
        public float SeeThrough = 0.6f;
        string setup = "";
        readonly Dictionary<int, LineView> views = new Dictionary<int, LineView>();
        List<Line> current;
        public const int LightPixels = 64;
        readonly WordView shared = new WordView();
        Sprite softLight;
        Sparks sparks;
        WordView toast;
        Task<WordArt> toastDrawing;
        float toastLeft;
        string toastText;

        public Overlay()
        {
            var root = new GameObject("LyricRide");
            root.hideFlags = (HideFlags)KeepAlive;
            Object.DontDestroyOnLoad(root);
            var canvas = root.AddComponent(Il2CppType.Of<Canvas>()).Cast<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            back = Layer("Back", root.transform);
            front = Layer("Front", root.transform);
        }

        public void Place(Placement wanted, float glow, int layer)
        {
            if (wanted != Placement.Flat && !road.Find()) wanted = Placement.Flat;
            var next = wanted + "|" + (wanted == Placement.Scene ? glow + "|" + layer : "");
            if (next == setup && (wanted != Placement.Scene || sign.Alive)) return;
            Clear();
            sign.Remove();
            sparks = null;
            if (wanted == Placement.Scene)
            {
                sign.Build(road, glow, layer);
                if (softLight == null) softLight = MakeSprite(SoftLight(LightPixels), shared);
                sparks = new Sparks(LightQuad);
            }
            placement = wanted;
            setup = next;
        }

        public void FollowCamera(float dt)
        {
            if (placement == Placement.Flat) return;
            road.Follow(dt);
            sign.Follow(road);
        }

        Quad LightQuad()
        {
            var quad = MakeQuad(softLight, LightPixels, LightPixels, sign.Root);
            quad.Image.material = sign.GlowMaterial;
            return quad;
        }

        static Bitmap SoftLight(int size)
        {
            var bitmap = new Bitmap { Width = size, Height = size, Bgra = new byte[size * size * 4] };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1;
                    float k = Math.Max(0f, 1f - (float)Math.Sqrt(dx * dx + dy * dy));
                    int i = (y * size + x) * 4;
                    bitmap.Bgra[i] = bitmap.Bgra[i + 1] = bitmap.Bgra[i + 2] = 255;
                    bitmap.Bgra[i + 3] = (byte)(255 * k * k * (3 - 2 * k));
                }
            return bitmap;
        }

        static RectTransform Layer(string name, Transform parent)
        {
            var layer = new GameObject(name);
            var rect = layer.AddComponent(Il2CppType.Of<RectTransform>()).Cast<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        public void Clear()
        {
            foreach (var view in views.Values) Destroy(view);
            views.Clear();
        }

        public void Toast(string text)
        {
            toastText = text;
            toastLeft = 2.5f;
            toastDrawing = null;
        }

        public void Draw(Stage stage, List<Line> lines, float now, float dt)
        {
            DrawToast(stage, dt);
            if (lines != current) { Clear(); current = lines; }
            if (placement != Placement.Flat && road.Camera == null) return;
            if (lines == null) return;

            int uploads = UploadsPerFrame;
            for (int i = 0; i < lines.Count; i++)
            {
                bool near = now > lines[i].Start - Stage.Lead - 2f && now < lines[i].End + Stage.Tail + 1f;
                views.TryGetValue(i, out var view);
                if (!near)
                {
                    if (view != null) { Destroy(view); views.Remove(i); }
                    continue;
                }
                if (view == null) views[i] = view = Begin(lines[i], stage.FontPixels, placement != Placement.Flat);
                if (!Ready(view, lines[i], stage, ref uploads)) continue;
                float power = 0f, depth = 0f, half = 0f, centre = 0f;
                Pose tint = default;
                for (int w = 0; w < view.Words.Length; w++)
                {
                    Pose pose;
                    bool visible = placement == Placement.Flat
                        ? stage.Pose(lines, i, w, view.Boxes[w], now, out pose)
                        : stage.WorldPose(lines, i, w, view.Boxes[w], now, out pose);
                    if (visible && placement == Placement.Road) visible = road.Project(ref pose, stage.Width, stage.Height);
                    float metres = visible && placement == Placement.Scene ? road.MetresPerPixel(stage.Height) : 0f;
                    Show(view.Words[w], pose, visible, metres);
                    if (metres <= 0f) continue;

                    var word = view.Words[w];
                    float wide = word.Art.InkWidth * word.Fit * pose.Scale * metres / 2;
                    bool sung = pose.Fill > 0f;
                    if (sung && !word.Sung && pose.Fill < 1f) sparks?.Burst(pose.X * metres, pose.Y * metres, pose.Z - 0.2f, wide, pose);
                    word.Sung = sung;
                    power += pose.Alpha * (0.25f + 0.75f * pose.Fill) / view.Words.Length;
                    depth += pose.Z / view.Words.Length;
                    centre += pose.X * metres / view.Words.Length;
                    half = Math.Max(half, Math.Abs(pose.X * metres) + wide);
                    tint = pose;
                }
                if (placement == Placement.Scene) DrawSpill(view, power, depth, centre, half, tint);
            }
        }

        // Light from the sign falling on the road under it.
        void DrawSpill(LineView view, float power, float depth, float centre, float half, Pose tint)
        {
            view.Spill ??= LightQuad();
            var ground = default(Vector3);
            bool on = power > 0.02f && depth > 3f && road.Ground(sign.Root.TransformPoint(new Vector3(centre, 0f, depth)), out ground);
            view.Spill.Object.SetActive(on);
            if (!on) return;
            view.Spill.Rect.position = ground;
            view.Spill.Rect.rotation = Quaternion.LookRotation(new Vector3(0f, -1f, 0f), road.Forward);
            view.Spill.Rect.localScale = new Vector3(half * 2.6f / LightPixels, 9f / LightPixels, 1f);
            view.Spill.Image.color = new Color(tint.R, tint.G, tint.B, 0.4f * power);
        }

        public void DrawSparks(float dt)
        {
            if (placement == Placement.Scene) sparks?.Draw(dt);
        }

        static LineView Begin(Line line, float em, bool neon)
        {
            var words = line.Words.Select(w => w.Text).ToArray();
            return new LineView { Drawing = Task.Run(() => words.Select(w => TextRaster.Draw(w, em, neon)).ToArray()) };
        }

        bool Ready(LineView view, Line line, Stage stage, ref int uploads)
        {
            if (view.Words == null)
            {
                if (!view.Drawing.IsCompleted) return false;
                var art = view.Drawing.Result;
                view.Boxes = stage.Layout(line, art.Select(a => a.InkWidth).ToArray());
                view.Words = new WordView[art.Length];
                for (int i = 0; i < art.Length; i++)
                    view.Words[i] = new WordView { Art = art[i], Fit = view.Boxes[i].Width / Math.Max(1f, art[i].InkWidth) };
            }
            while (view.Uploaded < view.Words.Length && uploads > 0)
            {
                Upload(view.Words[view.Uploaded++], placement == Placement.Scene);
                uploads--;
            }
            return view.Uploaded == view.Words.Length;
        }

        void Upload(WordView word, bool inWorld)
        {
            var under = inWorld ? sign.Root : back;
            var over = inWorld ? sign.Root : front;
            var text = MakeSprite(word.Art.Text, word);
            var glow = MakeSprite(word.Art.Glow, word);
            float w = word.Art.Text.Width, h = word.Art.Text.Height;
            word.Shadow = MakeQuad(glow, w, h, under);
            word.Glow = MakeQuad(glow, w, h, under);
            if (inWorld)
            {
                word.Flare = MakeQuad(glow, w, h, over);
                word.Flare.Image.material = sign.GlowMaterial;
                word.GhostDim = MakeQuad(text, w, h, over);
                word.GhostLit = MakeQuad(text, w, h, over);
                word.GhostDim.Image.material = word.GhostLit.Image.material = sign.GhostMaterial;
                FillAcross(word.GhostLit);
            }
            word.Dim = MakeQuad(text, w, h, over);
            word.Lit = MakeQuad(text, w, h, over);
            FillAcross(word.Lit);
            if (inWorld)
            {
                word.Shadow.Image.material = sign.DimMaterial;
                word.Glow.Image.material = sign.GlowMaterial;
                word.Dim.Image.material = sign.DimMaterial;
                word.Lit.Image.material = sign.LitMaterial;
            }
            word.Art.Text.Bgra = word.Art.Glow.Bgra = null;
        }

        static void FillAcross(Quad quad)
        {
            quad.Image.type = Image.Type.Filled;
            quad.Image.fillMethod = Image.FillMethod.Horizontal;
            quad.Image.fillOrigin = 0;
        }

        static Sprite MakeSprite(Bitmap bitmap, WordView owner)
        {
            var texture = new Texture2D(bitmap.Width, bitmap.Height, TextureFormat.BGRA32, true);
            texture.hideFlags = (HideFlags)KeepAlive;
            texture.LoadRawTextureData(new Il2CppStructArray<byte>(Mips.Build(bitmap)));
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, bitmap.Width, bitmap.Height), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = (HideFlags)KeepAlive;
            owner.Owned.Add(sprite);
            owner.Owned.Add(texture);
            return sprite;
        }

        static Quad MakeQuad(Sprite sprite, float w, float h, RectTransform parent)
        {
            var o = new GameObject("Word");
            var rect = o.AddComponent(Il2CppType.Of<RectTransform>()).Cast<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            var image = o.AddComponent(Il2CppType.Of<Image>()).Cast<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            o.layer = parent.gameObject.layer;
            o.SetActive(false);
            return new Quad { Object = o, Rect = rect, Image = image };
        }

        void Show(WordView word, Pose p, bool visible, float metres = 0f)
        {
            float ink = word.Art.InkWidth, width = word.Art.Text.Width;
            float scale = p.Scale * word.Fit;
            float drop = word.Art.Text.Height * 0.04f;
            bool inWorld = metres > 0f;
            Place(word.Shadow, visible, p, scale, drop * 0.6f, -drop, new Color(0f, 0f, 0f, p.Alpha * (inWorld ? 0.45f : 0.55f)), metres);
            Place(word.Glow, visible && p.Glow > 0.01f, p, scale, 0, 0, new Color(p.R, p.G, p.B, p.Alpha * p.Glow * 0.8f), metres);
            Place(word.Dim, visible && p.Fill < 1f, p, scale, 0, 0, new Color(1f, 1f, 1f, p.Alpha * (inWorld ? 0.6f : 0.8f)), metres);
            Place(word.Lit, visible && p.Fill > 0f, p, scale, 0, 0, new Color(p.R, p.G, p.B, p.Alpha), metres);
            float fill = p.Fill >= 1f ? 1f : ((width - ink) / 2 + ink * p.Fill) / width;
            if (visible) word.Lit.Image.fillAmount = fill;
            if (word.GhostDim == null) return;
            Place(word.GhostDim, visible && p.Fill < 1f, p, scale, 0, 0, new Color(1f, 1f, 1f, p.Alpha * 0.6f * SeeThrough), metres);
            Place(word.GhostLit, visible && p.Fill > 0f, p, scale, 0, 0, new Color(p.R, p.G, p.B, p.Alpha * SeeThrough), metres);
            if (visible) word.GhostLit.Image.fillAmount = fill;
            bool flare = visible && p.Flare > 0.05f;
            Place(word.Flare, flare, p, scale, 0, 0, new Color(p.R, p.G, p.B, p.Alpha * p.Flare * 0.7f), metres);
            if (flare) word.Flare.Rect.localScale = new Vector3(scale * metres * (1.4f + 1.4f * (1f - p.Flare)), scale * metres * 0.28f, 1f);
        }

        static void Place(Quad quad, bool visible, Pose p, float scale, float dx, float dy, Color color, float metres)
        {
            quad.Object.SetActive(visible);
            if (!visible) return;
            quad.Image.color = color;
            if (metres > 0f)
            {
                quad.Rect.localPosition = new Vector3((p.X + dx * scale) * metres, (p.Y + dy * scale) * metres, p.Z);
                quad.Rect.localScale = new Vector3(scale * metres, scale * metres, 1f);
                quad.Rect.localEulerAngles = new Vector3(0f, p.Yaw, p.Rotation);
                return;
            }
            quad.Rect.anchoredPosition = new Vector2(p.X + dx * scale, p.Y + dy * scale);
            quad.Rect.localScale = new Vector3(scale, scale, 1f);
            quad.Rect.localEulerAngles = new Vector3(0f, 0f, p.Rotation);
        }

        void DrawToast(Stage stage, float dt)
        {
            if (toastText != null)
            {
                var text = toastText;
                float em = stage.Height * 0.026f;
                toastDrawing = Task.Run(() => TextRaster.Draw(text, em));
                toastText = null;
            }
            if (toastDrawing != null && toastDrawing.IsCompleted)
            {
                if (toast != null) Destroy(toast);
                toast = new WordView { Art = toastDrawing.Result };
                Upload(toast, false);
                toastDrawing = null;
            }
            if (toast == null) return;
            toastLeft -= dt;
            var pose = new Pose { Y = -stage.Height * 0.38f, Scale = 1f, Alpha = Math.Min(1f, toastLeft * 3f), Fill = 0f };
            Show(toast, pose, toastLeft > 0f);
            if (toastLeft <= 0f) { Destroy(toast); toast = null; }
        }

        static void Destroy(LineView view)
        {
            if (view.Spill != null && view.Spill.Object != null) Object.Destroy(view.Spill.Object);
            if (view.Words == null) return;
            foreach (var word in view.Words) Destroy(word);
        }

        static void Destroy(WordView word)
        {
            foreach (var quad in new[] { word.Shadow, word.Glow, word.Flare, word.GhostDim, word.GhostLit, word.Dim, word.Lit })
                if (quad != null && quad.Object != null) Object.Destroy(quad.Object);
            foreach (var o in word.Owned) Object.Destroy(o);
            word.Owned.Clear();
        }
    }
}
