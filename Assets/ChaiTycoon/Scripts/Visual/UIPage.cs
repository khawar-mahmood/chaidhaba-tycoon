using System.Collections.Generic;
using UnityEngine;

namespace ChaiTycoon
{
    /// <summary>
    /// A runtime sprite atlas for the UI sprites the game draws itself (SpriteGen's icons and shapes, IconBaker's
    /// rendered item icons). Each used to be its own texture, so UGUI broke its batch at every one; here they are
    /// copied side by side into shared 1024 px pages, so the HUD's images (painted atlas aside) share a texture
    /// and batch together. Pages are filled shelf by shelf, with each piece's edge pixels extruded into a 2 px gap
    /// so bilinear filtering never bleeds a neighbour in. Writes are uploaded once per frame, before the canvases
    /// draw. Anything put on a 3D material needs its own whole texture, not a page (see SpriteGen.RingTexture).
    /// </summary>
    public static class UIPage
    {
        const int Size = 1024;
        const int Pad = 2;

        class Page
        {
            public Texture2D tex;
            public int x, y, shelf;     // next free spot on the current shelf, and that shelf's height
            public bool dirty;
        }

        static readonly List<Page> pages = new List<Page>();
        static bool hooked;

        /// <summary>
        /// Packs a w x h image (row by row from the bottom, as Texture2D stores it) into a page and returns a sprite
        /// of it. Images too big for a page get a texture of their own.
        /// </summary>
        public static Sprite Add(Color32[] px, int w, int h, string name, Vector4 border = default, float ppu = 100)
        {
            int bw = w + 2 * Pad, bh = h + 2 * Pad;
            if (bw > Size || bh > Size) return Loose(px, w, h, name, border, ppu);

            var page = Find(bw, bh);
            var block = new Color32[bw * bh];
            for (int y = 0; y < bh; y++)
            {
                int sy = Mathf.Clamp(y - Pad, 0, h - 1);
                for (int x = 0; x < bw; x++)
                    block[y * bw + x] = px[sy * w + Mathf.Clamp(x - Pad, 0, w - 1)];
            }
            page.tex.SetPixels32(page.x, page.y, bw, bh, block);
            page.dirty = true;
            Hook();

            var rect = new Rect(page.x + Pad, page.y + Pad, w, h);
            page.x += bw;
            page.shelf = Mathf.Max(page.shelf, bh);
            var s = Sprite.Create(page.tex, rect, new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
            s.name = name;
            return s;
        }

        /// <summary>Packs a readable texture (and destroys it: the page now holds its pixels).</summary>
        public static Sprite Add(Texture2D tex, string name, Vector4 border = default, float ppu = 100)
        {
            var s = Add(tex.GetPixels32(), tex.width, tex.height, name, border, ppu);
            if (s.texture != tex) Kill(tex);
            return s;
        }

        static Page Find(int bw, int bh)
        {
            foreach (var p in pages)
            {
                if (p.x + bw > Size) { p.y += p.shelf; p.x = 0; p.shelf = 0; }   // start a new shelf
                if (p.y + bh <= Size) return p;
            }
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "UIPage" + pages.Count,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(new Color32[Size * Size]);   // transparent, not Unity's default grey
            var page = new Page { tex = tex };
            pages.Add(page);
            return page;
        }

        static Sprite Loose(Color32[] px, int w, int h, string name, Vector4 border, float ppu)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
            s.name = name;
            return s;
        }

        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            Canvas.willRenderCanvases += Flush;
        }

        /// <summary>Uploads the pages written since the last frame (runs before the canvases draw).</summary>
        public static void Flush()
        {
            foreach (var p in pages)
                if (p.dirty && p.tex) { p.tex.Apply(false, false); p.dirty = false; }
        }

        static void Kill(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pages.Clear();   // not destroyed: sprites cached elsewhere may still point at them
            if (hooked) Canvas.willRenderCanvases -= Flush;
            hooked = false;
        }
    }
}
