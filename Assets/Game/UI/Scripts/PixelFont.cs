using System;
using System.Collections.Generic;
using UnityEngine;

/// A bitmap font: one texture plus the place of every glyph in it. All numbers are in art pixels.
public class PixelFont : ScriptableObject
{
    [Serializable]
    public struct Glyph
    {
        public int code;
        public int x, y, width, height;     // in the texture, from the bottom left, outline included
        public int top;                     // distance from the top of a capital letter down to the top of the glyph
        public int advance;
    }

    public Texture2D texture;
    public int lineHeight = 14;
    public int capHeight = 8;
    public int space = 3;
    public Glyph[] glyphs;

    private Dictionary<int, Glyph> lookup;

    public bool TryGet(char c, out Glyph glyph)
    {
        if (lookup == null)
        {
            lookup = new Dictionary<int, Glyph>();
            foreach (Glyph g in glyphs) lookup[g.code] = g;
        }
        return lookup.TryGetValue(c, out glyph) || lookup.TryGetValue(char.ToUpperInvariant(c), out glyph);
    }

    private void OnValidate() { lookup = null; }
}
