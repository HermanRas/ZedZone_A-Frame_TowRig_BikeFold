using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace TowAndBike
{
    /// <summary>
    /// Inventory pictures. The folded bike uses a snapshot of the game's own bicycle render (captured once per bike size
    /// and kept in BepInEx\config\TowAndBike); until one exists, and for the A-frame, a pixel-art picture is drawn in code.
    /// </summary>
    internal static class Sprites
    {
        private static Sprite _aframe, _bikeDrawn;
        private static bool _aframeFailed, _bikeDrawnFailed;
        private static readonly Dictionary<int, Sprite> BikeShots = new Dictionary<int, Sprite>();
        private static readonly HashSet<int> BikeShotTried = new HashSet<int>();

        private static string Dir => Path.Combine(Paths.ConfigPath, "TowAndBike");
        private static string ShotPath(int size) => Path.Combine(Dir, $"bike_icon_{Items.SizeLabel(size).ToLowerInvariant()}.px");

        internal static Sprite AFrame(ItemManager m)
        {
            if (_aframe == null && !_aframeFailed && Items.AFrameAttr != null)
            {
                _aframe = Drawn(m, Items.TowHookId, Items.AFrameAttr, DrawAFrame, "towandbike_aframe");
                _aframeFailed = _aframe == null;
            }
            return _aframe;
        }

        /// <param name="size">0/1/2 = bike size of the folded item; -1 = any (wiki, crafting lists).</param>
        internal static Sprite Bike(ItemManager m, int size)
        {
            if (Items.BikeAttr == null) return null;
            if (size < 0)
            {
                foreach (var s in new[] { 1, 2, 0 }) { var sp = Shot(m, s); if (sp != null) return sp; }
            }
            else
            {
                var sp = Shot(m, size);
                if (sp != null) return sp;
            }
            if (_bikeDrawn == null && !_bikeDrawnFailed)
            {
                _bikeDrawn = Drawn(m, Items.SleepingBagId, Items.BikeAttr, DrawBike, "towandbike_bike");
                _bikeDrawnFailed = _bikeDrawn == null;
            }
            return _bikeDrawn;
        }

        // ------------------------------------------------------------------ bike snapshot from the game's own render

        private static Sprite Shot(ItemManager m, int size)
        {
            if (BikeShots.TryGetValue(size, out var s) && s != null) return s;
            if (!BikeShotTried.Add(size)) return null;
            try
            {
                var path = ShotPath(size);
                byte[] bytes = File.Exists(path) ? File.ReadAllBytes(path) : BuiltIn(size);
                if (bytes == null) return null;
                if (bytes.Length < 12 || bytes[0] != (byte)'T' || bytes[1] != (byte)'B' || bytes[2] != (byte)'P' || bytes[3] != (byte)'X') return null;
                int w = BitConverter.ToInt32(bytes, 4), h = BitConverter.ToInt32(bytes, 8);
                if (w <= 0 || h <= 0 || w > 2048 || h > 2048 || bytes.Length < 12 + w * h * 4) return null;
                var px = new Color32[w * h];
                for (int i = 0, o = 12; i < px.Length; i++, o += 4) px[i] = new Color32(bytes[o], bytes[o + 1], bytes[o + 2], bytes[o + 3]);
                s = FromImage(m, px, w, h, $"towandbike_bike_{size}");
                if (s != null) BikeShots[size] = s;
                return s;
            }
            catch (Exception e) { Plugin.L.LogWarning($"Bike icon load ({size}): {e.Message}"); return null; }
        }

        /// <summary>The icon shipped inside the DLL for this bike size (null if missing).</summary>
        private static byte[] BuiltIn(int size)
        {
            try
            {
                string name = $"TowAndBike.Icons.bike_icon_{Items.SizeLabel(size).ToLowerInvariant()}.px";
                using var st = typeof(Sprites).Assembly.GetManifestResourceStream(name);
                if (st == null) { Plugin.L.LogWarning("Built-in bike icon missing: " + name); return null; }
                using var ms = new MemoryStream();
                st.CopyTo(ms);
                return ms.ToArray();
            }
            catch (Exception e) { Plugin.L.LogWarning($"Built-in bike icon ({size}): {e.Message}"); return null; }
        }

        /// <summary>Snapshot the bicycle's on-screen render (the game draws it into two render textures) as the folded-bike icon.</summary>
        /// <returns>null on success, otherwise the reason it could not be captured.</returns>
        internal static string CaptureBike(BicycleController b, bool overwrite)
        {
            try
            {
                int size = b.Data != null ? b.Data.size : 1;
                var path = ShotPath(size);
                if (!overwrite && File.Exists(path)) return "already have one";

                var v = b.view;
                if (v == null) return "bike has no view";
                if (!v.stageVisible) return "bike is not on screen";

                float z = b.transform.eulerAngles.z;
                float sin = Mathf.Sin(z * Mathf.Deg2Rad), cos = Mathf.Cos(z * Mathf.Deg2Rad);
                Plugin.L.LogInfo($"Bike icon capture: size={size} rotZ={z:0.0} heading={v.lastHeading:0.0} back={Describe(v.backTexture)} front={Describe(v.frontTexture)}");
                if (Mathf.Abs(sin) > 0.34f) return "the bike must stand side-on (pointing left or right)";

                var back = Read(v.backTexture, out int w, out int h);
                var front = Read(v.frontTexture, out int fw, out int fh);
                Color32[] img;
                if (back != null && front != null && fw == w && fh == h) img = Over(back, front);
                else if (back != null) img = back;
                else if (front != null) { img = front; w = fw; h = fh; }
                else return "could not read the bike render";

                // Crop to the visible pixels.
                int x0 = w, y0 = h, x1 = -1, y1 = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (img[y * w + x].a > 12) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                if (x1 < 0) return "the bike render was empty";
                int cw = x1 - x0 + 1, ch = y1 - y0 + 1;
                if (cw * ch > w * h * 0.95f) return "the bike render has no transparent background";

                bool flip = cos < 0f;   // pointing left: mirror so every icon faces right
                var crop = new Color32[cw * ch];
                for (int y = 0; y < ch; y++)
                    for (int x = 0; x < cw; x++)
                    {
                        var c = img[(y0 + y) * w + x0 + x];
                        if (c.a <= 12) c = new Color32(0, 0, 0, 0); else c.a = 255;
                        crop[y * cw + (flip ? cw - 1 - x : x)] = c;
                    }

                Directory.CreateDirectory(Dir);
                var bytes = new byte[12 + cw * ch * 4];
                bytes[0] = (byte)'T'; bytes[1] = (byte)'B'; bytes[2] = (byte)'P'; bytes[3] = (byte)'X';
                BitConverter.GetBytes(cw).CopyTo(bytes, 4);
                BitConverter.GetBytes(ch).CopyTo(bytes, 8);
                for (int i = 0, o = 12; i < crop.Length; i++, o += 4) { bytes[o] = crop[i].r; bytes[o + 1] = crop[i].g; bytes[o + 2] = crop[i].b; bytes[o + 3] = crop[i].a; }
                File.WriteAllBytes(path, bytes);

                var s = FromImage(ItemManager.instance, crop, cw, ch, $"towandbike_bike_{size}");
                if (s == null) return "could not build the icon";
                BikeShots[size] = s;
                BikeShotTried.Add(size);
                Plugin.L.LogInfo($"Bike icon captured: {cw}x{ch}px flip={flip} -> {path}");
                return null;
            }
            catch (Exception e)
            {
                Plugin.L.LogWarning("Bike icon capture: " + e);
                return "error (see log)";
            }
        }

        private static string Describe(RenderTexture rt) => rt == null ? "none" : $"{rt.width}x{rt.height} {rt.format}";

        private static Color32[] Read(RenderTexture rt, out int w, out int h)
        {
            w = h = 0;
            if (rt == null || !rt.IsCreated()) return null;
            w = rt.width; h = rt.height;
            var prev = RenderTexture.active;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = rt;
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                t.Apply(false, false);
            }
            finally { RenderTexture.active = prev; }
            var src = t.GetPixels32();
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = src[i];
            UnityEngine.Object.Destroy(t);
            return px;
        }

        private static Color32[] Over(Color32[] under, Color32[] over)
        {
            var o = new Color32[under.Length];
            for (int i = 0; i < o.Length; i++)
            {
                var a = over[i]; var b = under[i];
                float fa = a.a / 255f, ba = b.a / 255f * (1f - fa), outA = fa + ba;
                if (outA <= 0f) { o[i] = new Color32(0, 0, 0, 0); continue; }
                o[i] = new Color32(
                    (byte)Mathf.Clamp((a.r * fa + b.r * ba) / outA, 0, 255),
                    (byte)Mathf.Clamp((a.g * fa + b.g * ba) / outA, 0, 255),
                    (byte)Mathf.Clamp((a.b * fa + b.b * ba) / outA, 0, 255),
                    (byte)Mathf.Clamp(outA * 255f, 0, 255));
            }
            return o;
        }

        /// <summary>Centre an image on a transparent canvas with the folded bike's inventory proportions.</summary>
        private static Sprite FromImage(ItemManager m, Color32[] img, int iw, int ih, string name)
        {
            var attr = Items.BikeAttr;
            if (attr == null) return null;
            Layout(m, Items.SleepingBagId, attr, out int lw, out int lh, out float lppu);
            float aspect = (float)attr.itemSize.x / Math.Max(1, attr.itemSize.y);
            int W = iw, H = ih;
            if ((float)iw / ih > aspect) H = Mathf.CeilToInt(iw / aspect); else W = Mathf.CeilToInt(ih * aspect);
            W += Mathf.CeilToInt(W * 0.06f); H += Mathf.CeilToInt(H * 0.06f);
            var px = new Color32[W * H];
            int ox = (W - iw) / 2, oy = (H - ih) / 2;
            for (int y = 0; y < ih; y++)
                for (int x = 0; x < iw; x++) px[(oy + y) * W + ox + x] = img[y * iw + x];
            float ppu = lppu * W / (float)lw;   // same size in the world as the drawn icon
            return Make(px, W, H, ppu, name);
        }

        // ------------------------------------------------------------------ drawn pictures (pixel art + grain)

        private static void Layout(ItemManager m, int baseId, ItemAttr attr, out int w, out int h, out float ppu)
        {
            ppu = 32f; float pxPerCell = 16f;
            try
            {
                var bs = m?.GetItemSprite(baseId);
                var ba = m?.GetItemAttrById(baseId);
                if (bs != null)
                {
                    ppu = bs.pixelsPerUnit;
                    if (ba != null && ba.itemSize.x > 0) pxPerCell = bs.rect.width / ba.itemSize.x;
                }
            }
            catch { }
            pxPerCell = Mathf.Clamp(pxPerCell, 6f, 64f);
            w = Mathf.Clamp(Mathf.RoundToInt(attr.itemSize.x * pxPerCell), 16, 1024);
            h = Mathf.Clamp(Mathf.RoundToInt(attr.itemSize.y * pxPerCell), 16, 1024);
        }

        private static Sprite Drawn(ItemManager m, int baseId, ItemAttr attr, Action<Canvas> draw, string name)
        {
            try
            {
                Layout(m, baseId, attr, out int w, out int h, out float ppu);
                // Draw at a coarser resolution (shown with point filtering) so it gets the chunky pixels of the game's icons.
                float cell = w / (float)Math.Max(1, attr.itemSize.x);
                int k = cell >= 16f ? 2 : 1;
                w /= k; h /= k; ppu /= k;

                var c = new Canvas(w, h);
                draw(c);
                Grain(c);
                return Make(c.Px, w, h, ppu, name);
            }
            catch (Exception e)
            {
                Plugin.L.LogWarning($"Sprite {name} failed, using base item picture: {e.Message}");
                return null;
            }
        }

        private static Sprite Make(Color32[] px, int w, int h, float ppu, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply(false, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.name = name;
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
            s.hideFlags = HideFlags.HideAndDontSave;
            s.name = name;
            Plugin.L.LogInfo($"Sprite {name}: {w}x{h}px ppu={ppu:0.##}");
            return s;
        }

        /// <summary>Per-pixel brightness noise and the odd dark speck: the worn, grainy look of the game's item art.</summary>
        private static void Grain(Canvas c)
        {
            for (int y = 0; y < c.H; y++)
                for (int x = 0; x < c.W; x++)
                {
                    int i = y * c.W + x;
                    var p = c.Px[i];
                    if (p.a == 0) continue;
                    uint hsh = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ 0x5bd1e995u;
                    hsh ^= hsh >> 13; hsh *= 0x85ebca6bu; hsh ^= hsh >> 16;
                    float f = 0.80f + (hsh & 0xFF) / 255f * 0.30f;              // 0.80 .. 1.10
                    if (((hsh >> 8) & 0x0F) == 0) f *= 0.72f;                     // ~1 in 16: rust / dirt speck
                    float shade = 0.90f + 0.12f * y / Math.Max(1, c.H - 1);      // a little darker towards the bottom
                    f *= shade;
                    c.Px[i] = new Color32((byte)Mathf.Clamp(p.r * f, 0, 255), (byte)Mathf.Clamp(p.g * f, 0, 255), (byte)Mathf.Clamp(p.b * f, 0, 255), p.a);
                }
        }

        private static readonly Color32 Outline = new Color32(25, 25, 28, 255);
        private static readonly Color32 Steel = new Color32(138, 140, 136, 255);
        private static readonly Color32 SteelDark = new Color32(88, 90, 88, 255);
        private static readonly Color32 Rust = new Color32(120, 78, 50, 255);
        private static readonly Color32 Ball = new Color32(40, 40, 44, 255);
        private static readonly Color32 Tyre = new Color32(35, 35, 38, 255);
        private static readonly Color32 Frame = new Color32(150, 160, 70, 255);
        private static readonly Color32 Seat = new Color32(60, 45, 35, 255);

        // Apex (coupler + ball) on top, two arms down to mounting tabs, base bar, mid brace — like the sketch.
        private static void DrawAFrame(Canvas c)
        {
            float w = c.W, h = c.H, t = Mathf.Max(2f, Mathf.Min(w, h) * 0.07f);
            var apex = new Vector2(w * 0.5f, h * 0.80f);
            var l = new Vector2(w * 0.10f, h * 0.10f);
            var r = new Vector2(w * 0.90f, h * 0.10f);
            Vector2 Lerp(Vector2 a, Vector2 b, float k) => a + (b - a) * k;
            var ml = Lerp(apex, l, 0.55f); var mr = Lerp(apex, r, 0.55f);

            foreach (var (a, b) in new[] { (apex, l), (apex, r), (l, r), (ml, mr) }) c.Line(a, b, t + 2f, Outline);
            c.Line(apex, l, t, Steel); c.Line(apex, r, t, Steel); c.Line(l, r, t, SteelDark); c.Line(ml, mr, t * 0.8f, SteelDark);
            // weld seams / rust at the joints
            foreach (var p in new[] { ml, mr }) c.Disc(p, t * 0.9f, Rust);
            foreach (var p in new[] { l, r, Lerp(l, r, 0.5f) }) { c.Disc(p, t * 1.1f, Outline); c.Disc(p, t * 0.7f, SteelDark); }

            var neck = new Vector2(apex.x, h * 0.88f);
            c.Line(apex, neck, t + 2f, Outline); c.Line(apex, neck, t, Steel);
            c.Disc(new Vector2(apex.x, h * 0.91f), t * 1.6f, Outline);
            c.Disc(new Vector2(apex.x, h * 0.91f), t * 1.2f, Ball);
        }

        private static void DrawBike(Canvas c)
        {
            float w = c.W, h = c.H;
            float r = Mathf.Min(h * 0.40f, w * 0.21f);
            float t = Mathf.Max(2f, r * 0.12f);
            var rear = new Vector2(w * 0.25f, r + h * 0.05f);
            var front = new Vector2(w * 0.75f, r + h * 0.05f);
            var bb = new Vector2(w * 0.46f, rear.y);
            var seatTop = new Vector2(w * 0.40f, rear.y + r * 1.25f);
            var headTop = new Vector2(w * 0.68f, rear.y + r * 1.25f);

            c.Ring(rear, r, t * 1.6f, Tyre); c.Ring(front, r, t * 1.6f, Tyre);
            c.Ring(rear, r * 0.82f, t * 0.4f, SteelDark); c.Ring(front, r * 0.82f, t * 0.4f, SteelDark);

            foreach (var (a, b) in new[] { (rear, bb), (rear, seatTop), (bb, seatTop), (seatTop, headTop), (bb, headTop), (headTop, front) })
            { c.Line(a, b, t + 2f, Outline); }
            c.Line(rear, bb, t, Frame); c.Line(rear, seatTop, t, Frame); c.Line(bb, seatTop, t, Frame);
            c.Line(seatTop, headTop, t, Frame); c.Line(bb, headTop, t, Frame); c.Line(headTop, front, t, Steel);

            var bar = headTop + new Vector2(-r * 0.10f, r * 0.30f);
            c.Line(headTop, bar, t, Steel); c.Line(bar, bar + new Vector2(r * 0.35f, r * 0.05f), t, Steel);
            var seat = seatTop + new Vector2(0, r * 0.18f);
            c.Line(seatTop, seat, t, Steel);
            c.Line(seat + new Vector2(-r * 0.25f, 0), seat + new Vector2(r * 0.18f, 0), t * 1.6f, Seat);

            c.Disc(rear, t * 0.9f, Steel); c.Disc(front, t * 0.9f, Steel); c.Disc(bb, t * 1.2f, SteelDark);
        }

        private sealed class Canvas
        {
            public readonly int W, H;
            public readonly Color32[] Px;
            public Canvas(int w, int h) { W = w; H = h; Px = new Color32[w * h]; }

            private void Set(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < W && y < H) Px[y * W + x] = c; }

            public void Line(Vector2 a, Vector2 b, float thickness, Color32 c)
            {
                float half = thickness * 0.5f;
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - half), x1 = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + half);
                int y0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - half), y1 = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + half);
                Vector2 ab = b - a; float len2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                        if ((a + ab * k - p).sqrMagnitude <= half * half) Set(x, y, c);
                    }
            }

            public void Disc(Vector2 o, float r, Color32 c) => Ring(o, r * 0.5f, r, c);

            public void Ring(Vector2 o, float r, float thickness, Color32 c)
            {
                float rin = Mathf.Max(0f, r - thickness * 0.5f), rout = r + thickness * 0.5f;
                for (int y = Mathf.FloorToInt(o.y - rout); y <= Mathf.CeilToInt(o.y + rout); y++)
                    for (int x = Mathf.FloorToInt(o.x - rout); x <= Mathf.CeilToInt(o.x + rout); x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), o);
                        if (d >= rin && d <= rout) Set(x, y, c);
                    }
            }
        }
    }
}
