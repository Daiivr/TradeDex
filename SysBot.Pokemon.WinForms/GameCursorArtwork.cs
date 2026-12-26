using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace SysBot.Pokemon.WinForms;

// All geometry uses a 32-unit canvas. The arrow tip is (1,1) and the index finger is (10,1).
internal sealed class GameCursorArtwork(Graphics g, ProgramMode mode)
{
    private static readonly Color Ink = Color.FromArgb(14, 18, 39);
    private static readonly Color White = Color.White;
    private readonly Color accent = ThemeManager.AccentFor(mode);
    private readonly Color detail = ThemeManager.DetailFor(mode);

    internal static Bitmap Render(ProgramMode mode, int size, bool hand)
    {
        // Supersample the thin keylines so they stay continuous even at 100% DPI.
        const int sample = 3;
        using var pixels = new Bitmap(size * sample, size * sample, PixelFormat.Format32bppPArgb);
        using var graphics = Graphics.FromImage(pixels);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.ScaleTransform(size * sample / 32f, size * sample / 32f);
        var art = new GameCursorArtwork(graphics, mode);
        if (hand) art.Hand();
        else art.Arrow();
        graphics.Flush();

        var image = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using var output = Graphics.FromImage(image);
        output.InterpolationMode = InterpolationMode.HighQualityBicubic;
        output.PixelOffsetMode = PixelOffsetMode.Half;
        output.DrawImage(pixels, 0, 0, size, size);
        return image;
    }

    private void Arrow()
    {
        switch (mode)
        {
            case ProgramMode.SWSH: // Galar: two jersey stripes.
                Polygon(accent, 1.8f, (1, 1), (25, 8), (16, 11), (23, 18), (14, 16), (15, 21), (10, 15), (6, 22));
                Polygon(White, 0, (2.5f, 2.5f), (21, 8), (14, 9));
                Polygon(detail, 1.5f, (18, 13), (25, 15), (30, 24), (24, 22));
                Polygon(detail, 1.5f, (10, 18), (21, 29), (13, 27));
                break;

            case ProgramMode.BDSP: // Sinnoh: cut diamond with an alternating pink facet.
                Polygon(accent, 1.8f, (1, 1), (22, 7), (24, 14), (14, 24), (7, 22));
                Polygon(White, 0, (2, 2), (21, 7.6f), (13, 10));
                Polygon(Color.FromArgb(55, 141, 214), 0, (3, 4), (13, 10), (8, 21));
                Polygon(White, 0, (8, 21), (13, 10), (15, 15));
                Polygon(detail, 0, (14, 10), (22, 14), (15, 21));
                Line(Ink, 1, (7, 22), (13, 10), (22, 7));
                Line(Ink, 1, (13, 10), (23, 14));
                Star(23.5f, 23.5f, 6, detail);
                break;

            case ProgramMode.LA: // Hisui: split brush hairs, ink binding and red seal.
                Polygon(accent, 1.8f, (1, 1), (9, 4), (8, 2), (24, 11), (17, 13), (22, 18),
                    (18, 22), (13, 17), (10, 24), (6, 15), (5, 18));
                Polygon(Color.FromArgb(255, 247, 214), 0, (2.5f, 2.6f), (9, 5), (21, 11), (14, 11));
                Line(Ink, 1.6f, (11, 16), (17, 11));
                Line(Ink, 1.4f, (14, 17), (18, 14));
                Seal(23, 23, 1);
                break;

            case ProgramMode.LGPE: // Kanto: rounded trail marker and a paw print.
                using (var path = new GraphicsPath())
                {
                    path.AddBezier(1, 1, 6, 1, 18, 5, 23, 9);
                    path.AddBezier(23, 9, 27, 13, 14, 13, 13, 15);
                    path.AddBezier(13, 15, 10, 23, 8, 27, 6, 22);
                    path.AddBezier(6, 22, 4, 17, 1, 6, 1, 1);
                    Fill(path, accent);
                }
                Line(White, 2.1f, (4, 4), (10, 5.5f), (16, 8));
                Paw(21.5f, 22, 1.18f);
                break;

            case ProgramMode.PLZA: // Lumiose: open circuit, cut corners and a forked tail.
                Polygon(accent, 1.8f, (1, 1), (27, 8), (22, 13), (16, 13), (13, 16), (13, 22), (8, 27));
                Polygon(Ink, 0, (6, 6), (18, 10), (13, 10), (10, 13), (10, 18));
                Polygon(White, 0, (2.5f, 2.5f), (24, 8.5f), (17, 8));
                Polygon(detail, 1.5f, (15, 17), (18, 14), (29, 25), (23, 25));
                Polygon(detail, 1.5f, (15, 21), (24, 30), (18, 30), (15, 27));
                break;

            default: // Paldea: compass needle with a four-pointed star.
                Polygon(accent, 1.8f, (1, 1), (27, 12), (15, 15), (9, 26));
                Polygon(White, 0, (2.5f, 2.8f), (24, 12), (14, 13));
                Polygon(Color.FromArgb(15, 147, 176), 0, (4, 6), (13.5f, 14.5f), (9, 22));
                Star(20.5f, 21.5f, 8, detail);
                break;
        }
    }

    private void Hand()
    {
        using var glove = new GraphicsPath();
        glove.AddLine(7.4f, 16, 7.4f, 4);
        glove.AddBezier(7.4f, 4, 7.4f, 0, 13, 0, 13, 4);
        glove.AddLine(13, 4, 13, 10);
        glove.AddBezier(13, 10, 14, 7.6f, 18, 8, 18, 11);
        glove.AddBezier(18, 11, 20, 9, 23, 10, 23, 13);
        glove.AddBezier(23, 13, 24.5f, 11.4f, 28, 12, 28, 15);
        glove.AddBezier(28, 15, 28, 21, 26.5f, 22, 25, 26);
        glove.AddLine(25, 26, 11, 26);
        glove.AddLine(11, 26, 2.5f, 16);
        glove.AddBezier(2.5f, 16, 0, 13, 4.5f, 11, 7.4f, 16);
        Fill(glove, White);
        Line(Ink, 1.5f, (13, 10), (13, 13));
        Line(Ink, 1.5f, (18, 11), (18, 14));
        Line(Ink, 1.5f, (23, 13), (23, 15));
        Polygon(accent, 1.7f, (10, 25), (26, 25), (25, 30), (11, 30));

        switch (mode)
        {
            case ProgramMode.SWSH:
                Polygon(detail, 1, (13, 16), (21, 16), (18, 19), (24, 19), (14, 24), (16, 21), (11, 21));
                Line(Ink, 2, (21, 26), (19, 29));
                break;
            case ProgramMode.BDSP:
                Polygon(detail, 1.4f, (12, 19), (15, 16), (20, 16), (23, 19), (17.5f, 24));
                Line(White, 1.3f, (15, 18), (19, 18));
                break;
            case ProgramMode.LA:
                Seal(17.5f, 19.5f, .7f);
                break;
            case ProgramMode.LGPE:
                Paw(17.5f, 20, .8f);
                break;
            case ProgramMode.PLZA:
                Polygon(detail, 1.4f, (12, 20), (15, 16), (21, 16), (23, 20), (20, 24), (14, 24));
                Line(Ink, 1.6f, (16, 21.5f), (19, 18.5f));
                break;
            default:
                Star(17.5f, 19.5f, 5.2f, detail);
                break;
        }
    }

    private void Star(float x, float y, float r, Color color)
    {
        float d = r * .32f;
        Polygon(color, 1.4f, (x, y - r), (x + d, y - d), (x + r, y), (x + d, y + d),
            (x, y + r), (x - d, y + d), (x - r, y), (x - d, y - d));
    }

    private void Seal(float x, float y, float scale)
    {
        var saved = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(scale, scale);
        g.RotateTransform(-12);
        Polygon(detail, 1.6f, (-5, -5), (5, -5), (5, 5), (-5, 5));
        Line(White, 1.4f, (-2, -2), (2, -2), (2, 2), (-2, 2), (-2, 0));
        g.Restore(saved);
    }

    private void Paw(float x, float y, float scale)
    {
        var saved = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(scale, scale);
        g.RotateTransform(-18);
        using var pads = new GraphicsPath();
        pads.AddEllipse(-5.8f, -3.5f, 3.25f, 3.5f);
        pads.AddEllipse(-1.75f, -5.6f, 3.5f, 4);
        pads.AddEllipse(2.55f, -3.5f, 3.25f, 3.5f);
        pads.AddEllipse(-4, -.75f, 8, 6);
        Fill(pads, detail, 1.25f);
        g.Restore(saved);
    }

    private void Polygon(Color color, float outline, params (float X, float Y)[] points)
    {
        using var path = new GraphicsPath();
        path.AddPolygon(System.Array.ConvertAll(points, p => new PointF(p.X, p.Y)));
        Fill(path, color, outline);
    }

    private void Fill(GraphicsPath path, Color color, float outline = 1.8f)
    {
        if (outline > 0)
        {
            using var rim = new Pen(Color.FromArgb(163, White), outline + 1.35f) { LineJoin = LineJoin.Round };
            g.DrawPath(rim, path);
        }
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
        if (outline == 0) return;
        using var edge = new Pen(Ink, outline) { LineJoin = LineJoin.Round };
        g.DrawPath(edge, path);
    }

    private void Line(Color color, float width, params (float X, float Y)[] points)
    {
        using var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, System.Array.ConvertAll(points, p => new PointF(p.X, p.Y)));
    }
}
