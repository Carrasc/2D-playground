using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Text drawn with a PixelFont. Every glyph sits on a whole art pixel, so it never blurs.
[RequireComponent(typeof(CanvasRenderer))]
public class PixelText : MaskableGraphic
{
    public enum Align { Left, Center, Right }

    [SerializeField] private PixelFont font;
    [SerializeField, TextArea] private string text = "";
    [SerializeField] private Align align = Align.Left;
    [SerializeField] private int letterSpacing;
    [SerializeField] private bool wrap;

    private static readonly List<(int start, int end, int width)> lines = new List<(int, int, int)>();
    private int number = int.MinValue;

    public override Texture mainTexture => font != null && font.texture != null ? font.texture : s_WhiteTexture;

    public string Text
    {
        get => text;
        set { number = int.MinValue; if (text == value) return; text = value ?? ""; SetVerticesDirty(); }
    }

    /// Shows a number; costs nothing while it stays the same.
    public void SetNumber(int value, string prefix = "")
    {
        if (number == value) return;
        Text = prefix + value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        number = value;
    }

    /// Width of the widest line, in art pixels.
    public int Width
    {
        get { BuildLines(); int w = 0; foreach (var l in lines) w = Mathf.Max(w, l.width); return w; }
    }

    private int Advance(char c) => c == ' ' ? font.space + 1 + letterSpacing : font.TryGet(c, out PixelFont.Glyph g) ? g.advance + letterSpacing : 0;

    /// Wrapped text is broken so that its lines come out about equally long.
    private void BuildLines()
    {
        int max = wrap ? Mathf.FloorToInt(rectTransform.rect.width) : int.MaxValue;
        Break(max);
        if (!wrap || lines.Count < 2) return;
        int count = lines.Count, low = max / 2;
        while (max > low) { Break(max - 4); if (lines.Count > count) break; max -= 4; }
        Break(max);
    }

    private void Break(int max)
    {
        lines.Clear();
        if (font == null) return;
        int start = 0, width = 0, breakAt = -1, widthAtBreak = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i == text.Length || text[i] == '\n')
            {
                lines.Add((start, i, Trim(width)));
                start = i + 1; width = 0; breakAt = -1;
                continue;
            }
            if (text[i] == ' ') { breakAt = i; widthAtBreak = width; }
            width += Advance(text[i]);
            if (Trim(width) > max && breakAt >= 0)
            {
                lines.Add((start, breakAt, Trim(widthAtBreak)));
                i = breakAt; start = breakAt + 1; width = 0; breakAt = -1;
            }
        }
    }

    private int Trim(int width) => Mathf.Max(0, width - 1 - letterSpacing);     // no gap after the last letter

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (font == null || font.texture == null || string.IsNullOrEmpty(text)) return;
        BuildLines();
        Rect r = rectTransform.rect;
        float tw = font.texture.width, th = font.texture.height;
        int block = (lines.Count - 1) * font.lineHeight + font.capHeight;
        float y = Mathf.Round(wrap ? r.yMax : r.center.y + block * 0.5f);      // wrapped text hangs from the top, the rest is centred
        Color32 c = color;
        foreach (var line in lines)
        {
            float x = align == Align.Left ? r.xMin : align == Align.Right ? r.xMax - line.width : r.center.x - line.width * 0.5f;
            x = Mathf.Round(x);
            for (int i = line.start; i < line.end; i++)
            {
                if (text[i] != ' ' && font.TryGet(text[i], out PixelFont.Glyph g))
                {
                    float x0 = x - 1, y1 = y - g.top, x1 = x0 + g.width, y0 = y1 - g.height;
                    int v = vh.currentVertCount;
                    vh.AddVert(new Vector3(x0, y0), c, new Vector2(g.x / tw, g.y / th));
                    vh.AddVert(new Vector3(x0, y1), c, new Vector2(g.x / tw, (g.y + g.height) / th));
                    vh.AddVert(new Vector3(x1, y1), c, new Vector2((g.x + g.width) / tw, (g.y + g.height) / th));
                    vh.AddVert(new Vector3(x1, y0), c, new Vector2((g.x + g.width) / tw, g.y / th));
                    vh.AddTriangle(v, v + 1, v + 2);
                    vh.AddTriangle(v, v + 2, v + 3);
                }
                x += Advance(text[i]);
            }
            y -= font.lineHeight;
        }
    }
}
