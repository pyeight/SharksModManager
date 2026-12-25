// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SharksModManager;

internal static class Theme
{
    internal static readonly Color Back = Color.FromArgb(20, 20, 28);
    internal static readonly Color Card = Color.FromArgb(31, 31, 43);
    internal static readonly Color Raised = Color.FromArgb(46, 46, 62);
    internal static readonly Color Text = Color.FromArgb(236, 236, 244);
    internal static readonly Color Muted = Color.FromArgb(146, 147, 168);
    internal static readonly Color Accent = Color.FromArgb(232, 84, 132);

    private const int DarkTitleBar = 20;

    internal static T Flat<T>(T button, Color color) where T : ButtonBase
    {
        button.AutoSize  = true;
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = color;
        button.ForeColor = Text;
        button.Cursor    = Cursors.Hand;
        button.Padding   = new Padding(10, 3, 10, 3);

        button.FlatAppearance.BorderSize         = 0;
        button.FlatAppearance.CheckedBackColor   = Accent;
        button.FlatAppearance.MouseOverBackColor = ControlPaint.Light(color, 0.2f);

        return button;
    }

    internal static LinkLabel Link(string text) => new()
    {
        Text = text, AutoSize = true, LinkColor = Accent, ActiveLinkColor = Text, DisabledLinkColor = Muted, LinkBehavior = LinkBehavior.HoverUnderline
    };

    internal static void DarkFrame(Form form)
    {
        var on = 1;
        DwmSetWindowAttribute(form.Handle, DarkTitleBar, ref on, sizeof(int));
    }

    internal static void DarkScrollBar(Control control) => SetWindowTheme(control.Handle, "DarkMode_Explorer", null);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr window, string name, string? ids);
}