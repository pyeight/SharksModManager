// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SharksModManager;

internal sealed class Tick : CheckBox
{
    protected override void OnPaint(PaintEventArgs e)
    {
        var size   = Width - 3f;
        var corner = size * 0.45f;

        e.Graphics.Clear(Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.TranslateTransform(1f, 1f);

        using var box = new GraphicsPath();
        box.AddArc(0f, 0f, corner, corner, 180f, 90f);
        box.AddArc(size - corner, 0f, corner, corner, 270f, 90f);
        box.AddArc(size - corner, size - corner, corner, corner, 0f, 90f);
        box.AddArc(0f, size - corner, corner, corner, 90f, 90f);
        box.CloseFigure();

        var color = Enabled ? Theme.Accent : Theme.Muted;

        using var fill   = new SolidBrush(Checked ? color : Theme.Back);
        using var border = new Pen(Checked ? color : Theme.Muted, size / 14f);
        using var mark   = new Pen(Color.White, size / 8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

        e.Graphics.FillPath(fill, box);
        e.Graphics.DrawPath(border, box);

        if (Checked) e.Graphics.DrawLines(mark, new[] { new PointF(size * 0.26f, size * 0.52f), new PointF(size * 0.43f, size * 0.69f), new PointF(size * 0.75f, size * 0.33f) });
    }
}