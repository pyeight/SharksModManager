// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace SharksModManager;

internal sealed class ModCard : Panel
{
    private readonly Label banner = new() { BackColor = Theme.Raised, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleCenter, BackgroundImageLayout = ImageLayout.Zoom };
    private readonly Label title = new() { AutoSize = true, UseMnemonic = false };
    private readonly Label state = new() { AutoSize = true, ForeColor = Theme.Muted };
    private readonly Label about = new() { UseMnemonic = false };
    private readonly Label author = new() { AutoSize = true, UseMnemonic = false, ForeColor = Theme.Muted };
    private readonly LinkLabel source = Theme.Link("Source code");
    private readonly LinkLabel remove = Theme.Link("Uninstall");
    private readonly Tick pick = new() { Cursor = Cursors.Hand, AutoCheck = false };

    private bool wanted;
    private bool needed;
    private bool locked;

    internal readonly Mod Mod;
    internal string? Latest;
    internal bool Installed;
    internal bool Outdated;

    private bool Choice => !Installed || Outdated;
    internal Action? Changed;
    internal Action? Removed;

    internal bool Picked
    {
        get => Choice && (wanted || needed);
        set
        {
            wanted = value;
            ShowPick();
        }
    }

    internal bool Needed
    {
        set
        {
            needed = value;
            ShowPick();
        }
    }

    internal bool Removable
    {
        set => remove.Visible = Installed && value;
    }

    internal bool Locked
    {
        set
        {
            locked         = value;
            remove.Enabled = !value;
            ShowPick();
        }
    }

    internal ModCard(Mod mod, Font font)
    {
        Mod = mod;

        BackColor      = Theme.Card;
        Margin         = new Padding(0, 0, 0, LogicalToDeviceUnits(8));
        title.Font     = new Font(font.FontFamily, font.Size * 1.25f, FontStyle.Bold);
        title.Text     = mod.Name;
        about.Text     = mod.Description;
        author.Text    = $"by {mod.Author}";
        banner.Text    = mod.Banner == null ? "No banner" : string.Empty;
        source.Visible = mod.Source.Length > 0;

        pick.Size      = LogicalToDeviceUnits(new Size(22, 22));
        remove.Visible = false;

        Controls.AddRange(new Control[] { banner, title, state, about, author, source, remove, pick });

        source.LinkClicked  += (_, _) => Process.Start(mod.Source);
        remove.LinkClicked  += (_, _) => Removed?.Invoke();
        pick.Click          += (_, _) =>
        {
            Picked = !wanted;
            Changed?.Invoke();
        };

        Picked = mod.Ticked;
    }

    private void ShowPick()
    {
        pick.Checked = Picked;
        pick.Enabled = !locked && !needed;
    }

    internal void Fit(int width)
    {
        var gap   = LogicalToDeviceUnits(12);
        var left  = LogicalToDeviceUnits(294) + (2 * gap);
        var space = Math.Max(gap, width - left - gap);

        banner.SetBounds(gap, gap, LogicalToDeviceUnits(294), LogicalToDeviceUnits(84));
        title.Location = new Point(Choice ? left + pick.Width + (gap / 2) : left, gap - 3);
        state.Location = new Point(left, title.Bottom);
        pick.Location  = new Point(left + 3, title.Top + ((title.Height - pick.Height) / 2));
        about.SetBounds(left, state.Bottom + 4, space, TextRenderer.MeasureText(about.Text, Font, new Size(space, 0), TextFormatFlags.WordBreak).Height);
        source.Location = new Point(gap - 3, banner.Bottom + (gap / 2));
        author.Location = new Point(Mod.Source.Length > 0 ? source.Right + gap : source.Left, source.Top);
        remove.Location = new Point(gap + banner.Width - remove.Width, source.Top);
        Size            = new Size(width, Math.Max(author.Bottom, about.Bottom) + gap);
    }

    internal void ShowBanner(byte[]? png)
    {
        banner.Text            = png == null ? "No banner" : string.Empty;
        banner.BackColor       = png == null ? Theme.Raised : Theme.Card;
        banner.BackgroundImage = png == null ? null : new Bitmap(new MemoryStream(png));
    }

    internal void ShowState(Version? installed)
    {
        var before = (Installed, Outdated);

        Installed = installed != null;
        Outdated  = installed != null && Dll.Parse(Latest) > installed;

        if (before != (Installed, Outdated)) Picked = Outdated || (!Installed && Mod.Ticked);

        pick.Visible   = Choice;

        state.ForeColor = Outdated ? Theme.Accent : Theme.Muted;
        state.Text      = Outdated ? $"{installed} installed, update to {Latest}"
            : Installed ? $"{installed} installed"
            : Latest == null ? "Not installed" : $"{Latest} available";

        Fit(Width);
    }
}