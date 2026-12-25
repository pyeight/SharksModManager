// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace SharksModManager;

internal sealed class Faq : FlowLayoutPanel
{
    private const string Policy = "https://slimerancher.com/fan-content-policy";

    internal Faq(Font font)
    {
        Dock          = DockStyle.Fill;
        FlowDirection = FlowDirection.TopDown;
        WrapContents  = false;
        AutoScroll    = true;
        Visible       = false;

        var bold = new Font(font.FontFamily, 12f, FontStyle.Bold);

        Add(bold, "Is this official?",
            "No. Shark's Mod Manager is unofficial Fan Content permitted under the Fan Content Policy.\nNot approved/endorsed by Monomi Park. "
            + "Portions of the materials used are property of Monomi Park, LLC. ©Monomi Park LLC.",
            ("Fan Content Policy", Policy));
        Add(bold, "What am I allowed to do with it?", License());
    }

    private void Add(Font bold, string question, string answer, params (string Text, string Url)[] links)
    {
        Controls.Add(new Label { Text = question, UseMnemonic = false, Font = bold, AutoSize = true, Margin = new Padding(0, 20, 0, 6) });
        Controls.Add(new Label { Text = answer, UseMnemonic = false, AutoSize = true, MaximumSize = new Size(LogicalToDeviceUnits(748), 0), Margin = new Padding(1, 0, 0, 0) });

        var row = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(1, 4, 0, 0) };

        foreach (var (text, url) in links)
        {
            var link = Theme.Link(text);

            link.Margin       = new Padding(0, 0, 16, 0);
            link.LinkClicked += (_, _) => Process.Start(url);
            row.Controls.Add(link);
        }

        Controls.Add(row);
    }

    private static string License()
    {
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("LICENSE.md")!);

        var text = reader.ReadToEnd().Replace("**", string.Empty).Replace("\\\n", "\n");

        return Regex.Replace(Regex.Replace(text, "^#+ ", string.Empty, RegexOptions.Multiline), @"^\* ", "•  ", RegexOptions.Multiline).Trim();
    }
}