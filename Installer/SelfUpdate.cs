// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SharksModManager;

internal static class SelfUpdate
{
    private const string Updated = "--updated";

    internal static async Task<bool> RunAsync(Download? newest)
    {
        var own = Application.ExecutablePath;
        var old = own + ".old";

        try
        {
            File.Delete(old);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        if (newest == null || Dll.Parse(newest.Version) <= Dll.Parse(Assembly.GetExecutingAssembly().GetName().Version.ToString())
            || Environment.GetCommandLineArgs().Contains(Updated)) return false;

        var bytes = await Web.GetAsync(newest);

        File.Move(own, old);

        try
        {
            File.WriteAllBytes(own, bytes);
            Process.Start(own, Updated);
        }
        catch (Exception)
        {
            File.Delete(own);
            File.Move(old, own);
            throw;
        }

        return true;
    }
}