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

        class Quad
        {
            public GameObject Object;
            public RectTransform Rect;
            public Image Image;
        }

        class WordView
        {
            public WordArt Art;
            public float Fit = 1f;
            public Quad Shadow, Glow, Dim, Lit;
            public List<Object> Owned = new List<Object>();
        }

        class LineView
        {
            public Task<WordArt[]> Drawing;
            public WordView[] Words;
            public WordBox[] Boxes;
            public int Uploaded;
        }

        readonly RectTransform back, front;
        readonly Dictionary<int, LineView> views = new Dictionary<int, LineView>();
        List<Line> current;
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
                if (view == null) views[i] = view = Begin(lines[i], stage.FontPixels);
                if (!Ready(view, lines[i], stage, ref uploads)) continue;
                for (int w = 0; w < view.Words.Length; w++)
                {
                    bool visible = stage.Pose(lines, i, w, view.Boxes[w], now, out var pose);
                    Show(view.Words[w], pose, visible);
                }
            }
        }

        static LineView Begin(Line line, float em)
        {
            var words = line.Words.Select(w => w.Text).ToArray();
            return new LineView { Drawing = Task.Run(() => words.Select(w => TextRaster.Draw(w, em)).ToArray()) };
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
                Upload(view.Words[view.Uploaded++]);
                uploads--;
            }
            return view.Uploaded == view.Words.Length;
        }

        void Upload(WordView word)
        {
            var text = MakeSprite(word.Art.Text, word);
            var glow = MakeSprite(word.Art.Glow, word);
            float w = word.Art.Text.Width, h = word.Art.Text.Height;
            word.Shadow = MakeQuad(glow, w, h, back);
            word.Glow = MakeQuad(glow, w, h, back);
            word.Dim = MakeQuad(text, w, h, front);
            word.Lit = MakeQuad(text, w, h, front);
            word.Lit.Image.type = Image.Type.Filled;
            word.Lit.Image.fillMethod = Image.FillMethod.Horizontal;
            word.Lit.Image.fillOrigin = 0;
            word.Art.Text.Bgra = word.Art.Glow.Bgra = null;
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
            o.SetActive(false);
            return new Quad { Object = o, Rect = rect, Image = image };
        }

        static void Show(WordView word, Pose p, bool visible)
        {
            float ink = word.Art.InkWidth, width = word.Art.Text.Width;
            float scale = p.Scale * word.Fit;
            float drop = word.Art.Text.Height * 0.04f;
            Place(word.Shadow, visible, p, scale, drop * 0.6f, -drop, new Color(0f, 0f, 0f, p.Alpha * 0.55f));
            Place(word.Glow, visible && p.Glow > 0.01f, p, scale, 0, 0, new Color(p.R, p.G, p.B, p.Alpha * p.Glow * 0.8f));
            Place(word.Dim, visible && p.Fill < 1f, p, scale, 0, 0, new Color(1f, 1f, 1f, p.Alpha * 0.8f));
            Place(word.Lit, visible && p.Fill > 0f, p, scale, 0, 0, new Color(p.R, p.G, p.B, p.Alpha));
            if (visible) word.Lit.Image.fillAmount = p.Fill >= 1f ? 1f : ((width - ink) / 2 + ink * p.Fill) / width;
        }

        static void Place(Quad quad, bool visible, Pose p, float scale, float dx, float dy, Color color)
        {
            quad.Object.SetActive(visible);
            if (!visible) return;
            quad.Rect.anchoredPosition = new Vector2(p.X + dx * scale, p.Y + dy * scale);
            quad.Rect.localScale = new Vector3(scale, scale, 1f);
            quad.Rect.localEulerAngles = new Vector3(0f, 0f, p.Rotation);
            quad.Image.color = color;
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
                Upload(toast);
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
            if (view.Words == null) return;
            foreach (var word in view.Words) Destroy(word);
        }

        static void Destroy(WordView word)
        {
            foreach (var quad in new[] { word.Shadow, word.Glow, word.Dim, word.Lit })
                if (quad != null) Object.Destroy(quad.Object);
            foreach (var o in word.Owned) Object.Destroy(o);
            word.Owned.Clear();
        }
    }
}
