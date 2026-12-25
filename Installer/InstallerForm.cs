// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SharksModManager;

internal sealed class InstallerForm : Form
{
    private readonly FlowLayoutPanel tabs = new() { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
    private readonly TableLayoutPanel page = new() { Dock = DockStyle.Fill };
    private readonly RadioButton second;
    private readonly RadioButton first;
    private readonly TextBox folder = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right, BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Card, ForeColor = Theme.Text };
    private readonly Button browse = Theme.Flat(new Button { Text = "Browse" }, Theme.Raised);
    private readonly Label status = new() { AutoSize = true, Margin = Padding.Empty, ForeColor = Theme.Muted };
    private readonly Label loader = new() { AutoSize = true, Visible = false, Margin = new Padding(0, 4, 0, 0), ForeColor = Theme.Accent };
    private readonly FlowLayoutPanel cards = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
    private readonly Label compatible = new() { Text = "Compatible mods", AutoSize = true, Visible = false, Margin = new Padding(0, 10, 0, 8) };
    private readonly TextBox output = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Theme.Card, ForeColor = Theme.Text };
    private readonly Button install = Theme.Flat(new Button { Text = "Install", Dock = DockStyle.Fill }, Theme.Accent);

    private Game game = Game.SlimeRancher2;
    private Catalog? catalog;
    private bool busy;
    private bool installing;

    internal InstallerForm()
    {
        Text          = "Shark's Mod Manager";
        Icon          = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font          = new Font("Segoe UI", 9.5f);
        BackColor     = Theme.Back;
        ForeColor     = Theme.Text;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize    = new Size(800, 760);
        MaximizeBox   = false;

        FormBorderStyle = FormBorderStyle.FixedSingle;

        compatible.Font = new Font(Font.FontFamily, 12f, FontStyle.Bold);
        install.Font    = new Font(Font.FontFamily, 11f, FontStyle.Bold);

        var path = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 12, 0, 0) };
        path.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        path.Controls.Add(folder, 0, 0);
        path.Controls.Add(browse, 1, 0);

        var header = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.Controls.Add(new Label { Text = Text, AutoSize = true, Margin = new Padding(-3, 0, 0, 0), Font = new Font(Font.FontFamily, 20f, FontStyle.Bold) }, 0, 0);
        header.Controls.Add(tabs, 1, 0);

        var log = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 8), Padding = new Padding(8, 6, 8, 6), BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Card };
        log.Controls.Add(output);

        AddRow(path, SizeType.AutoSize);
        AddRow(status, SizeType.AutoSize);
        AddRow(loader, SizeType.AutoSize);
        AddRow(cards, SizeType.Percent, 100);
        AddRow(log, SizeType.Absolute, 116);
        AddRow(install, SizeType.Absolute, 44);

        var faq = new Faq(Font);

        second = Tab("Slime Rancher 2", () => Open(Game.SlimeRancher2));
        first  = Tab("Slime Rancher 1", () => Open(Game.SlimeRancher1));
        Tab("FAQ", () => (page.Visible, faq.Visible) = (false, true));

        first.Visible  = false;
        second.Checked = true;

        Padding = new Padding(16);
        Controls.AddRange(new Control[] { page, faq, header });
        ActiveControl = install;

        browse.Click            += (_, _) => Browse();
        install.Click           += async (_, _) => await (catalog == null ? LoadAsync() : InstallAsync());
        install.Paint           += (_, e) =>
        {
            if (install.Enabled) return;

            e.Graphics.Clear(install.BackColor);
            TextRenderer.DrawText(e.Graphics, install.Text, install.Font, install.ClientRectangle, Theme.Muted);
        };
        faq.VisibleChanged      += (_, _) => Theme.DarkScrollBar(faq);
        folder.TextChanged      += (_, _) => ShowState();
        cards.ClientSizeChanged += (_, _) => FitCards();
        Shown                   += async (_, _) => await LoadAsync();
        FormClosing             += (_, e) => e.Cancel = installing && e.CloseReason == CloseReason.UserClosing;

        Theme.DarkFrame(this);
        Theme.DarkScrollBar(cards);
        folder.Text = game.Find();

        void AddRow(Control control, SizeType type, int height = 0) => page.Controls.Add(control, 0, page.RowStyles.Add(new RowStyle(type, height)));

        void Open(Game known)
        {
            (page.Visible, faq.Visible) = (true, false);
            Show(known);
        }
    }

    private RadioButton Tab(string text, Action open)
    {
        var tab = Theme.Flat(new RadioButton { Text = text, Appearance = Appearance.Button }, Theme.Raised);

        tab.CheckedChanged += (_, _) =>
        {
            if (tab.Checked) open();
        };
        tabs.Controls.Add(tab);

        return tab;
    }

    private IEnumerable<ModCard> AllCards => cards.Controls.OfType<ModCard>();

    private IEnumerable<ModCard> Cards => AllCards.Where(card => card.Mod.Game == game.Id);

    private async Task LoadAsync()
    {
        output.Clear();
        SetBusy(true);

        var list = await Web.CatalogAsync();

        if (IsDisposed) return;

        try
        {
            if (await SelfUpdate.RunAsync(list?.Installer?.Windows))
            {
                Close();
                return;
            }
        }
        catch (Exception ex)
        {
            Log($"The app could not be updated: {ex.Message}");
        }

        catalog = list;

        if (list == null) Log("The mod list could not be loaded. Try again later.");
        else ShowCards(list);

        await Task.WhenAll(AllCards.Select(FindLatestAsync));

        if (IsDisposed) return;

        SetBusy(false);

        await Task.WhenAll(AllCards.Select(ShowBannerAsync));
    }

    private void ShowCards(Catalog list)
    {
        foreach (var mod in list.Mods) cards.Controls.Add(new ModCard(mod, Font));
        if (list.Starlight != null) cards.Controls.Add(new ModCard(list.Starlight, Font));

        cards.Controls.Add(compatible);
        foreach (var mod in list.Compatible) cards.Controls.Add(new ModCard(mod, Font));

        foreach (var card in AllCards)
        {
            card.Changed = ShowState;
            card.Removed = () => Uninstall(card);
        }

        first.Visible = list.Mods.Any(mod => mod.Game == Game.SlimeRancher1.Id);
        Show(game);
    }

    private void Show(Game next)
    {
        if (next != game)
        {
            (game, folder.Text) = (next, next.Find());
            output.Clear();
        }

        foreach (var card in AllCards) card.Visible = card.Mod.Game == game.Id;

        compatible.Visible = Cards.Any(card => catalog!.Compatible.Contains(card.Mod));
        FitCards();
        ShowState();
    }

    private async Task FindLatestAsync(ModCard card)
    {
        try
        {
            card.Latest = (card.Mod == catalog!.Starlight ? await Web.StarlightAsync() : await Web.LatestAsync(card.Mod)).Version;
        }
        catch (Exception)
        {
            card.Latest = null;
        }
    }

    private static async Task ShowBannerAsync(ModCard card)
    {
        try
        {
            if (card.Mod.Banner != null) card.ShowBanner(await Web.GetAsync(card.Mod.Banner));
        }
        catch (Exception)
        {
            card.ShowBanner(null);
        }
    }

    private void FitCards()
    {
        foreach (var card in AllCards) card.Fit(cards.ClientSize.Width - 4);

        cards.PerformLayout();
    }

    private void Browse()
    {
        using var dialog = new OpenFileDialog { Filter = $"{game.Name}|{game.Executable}" };

        if (dialog.ShowDialog(this) == DialogResult.OK) folder.Text = Path.GetDirectoryName(dialog.FileName);
    }

    private void SetBusy(bool value)
    {
        busy            = value;
        browse.Enabled  = !value;
        folder.ReadOnly = value;

        (game == Game.SlimeRancher1 ? second : first).Enabled = !value;

        foreach (var card in AllCards) card.Locked = value;

        ShowState();
        install.Focus();
    }

    private void ShowState()
    {
        var valid = game.IsIn(folder.Text);
        var setup = new Setup(game, folder.Text, Log);
        var old   = valid && catalog != null && setup.MelonLoader is { } version && version < Dll.Parse(catalog.MelonLoader.Version);

        loader.Visible = old;
        loader.Text    = old ? $"MelonLoader {setup.MelonLoader} is installed and will be updated to {catalog!.MelonLoader.Version}" : string.Empty;

        status.Text = valid ? $"{game.Name} found" : $"Select the folder that contains {game.Executable}";

        foreach (var card in Cards) card.ShowState(valid ? setup.Installed(card.Mod.File) : null);

        var starlight = Cards.FirstOrDefault(card => card.Mod == catalog?.Starlight);
        var users     = Cards.Where(card => card != starlight && card.Mod.Starlight).ToList();

        foreach (var card in Cards) card.Removable = card != starlight || !users.Any(user => user.Installed);

        if (starlight != null) starlight.Needed = users.Any(user => user.Picked);

        var installed = Cards.Any(card => card.Installed);
        var adding    = Cards.Any(card => card.Picked && !card.Installed);
        var updating  = Cards.Any(card => card.Picked && card.Outdated) || ((installed || old) && catalog != null && !setup.Ready(catalog));

        install.Text = busy ? "Working..."
            : catalog == null ? "Try again"
            : adding && updating ? "Install and update"
            : adding ? "Install"
            : updating || Cards.Any(card => card.Outdated) ? "Update"
            : installed ? "Up to date" : "Install";
        install.Enabled   = !busy && (catalog == null || (valid && (adding || updating)));
        install.BackColor = install.Enabled ? Theme.Accent : Theme.Raised;
    }

    private void Log(string line) => output.AppendText(line + Environment.NewLine);

    private void Uninstall(ModCard card)
    {
        output.Clear();

        try
        {
            new Setup(game, folder.Text, Log).Uninstall(card.Mod);
            ShowState();
            card.Picked = false;
        }
        catch (Exception ex)
        {
            Log($"{card.Mod.Name} could not be uninstalled: {ex.Message}");
        }

        ShowState();
    }

    private async Task InstallAsync()
    {
        output.Clear();
        installing = true;
        SetBusy(true);

        try
        {
            await new Setup(game, folder.Text, Log).RunAsync(catalog!, Cards.Where(card => card.Picked).Select(card => card.Mod).ToList());
        }
        catch (Exception ex)
        {
            Log($"The installation failed: {ex.Message}");
        }

        installing = false;
        SetBusy(false);
    }
}