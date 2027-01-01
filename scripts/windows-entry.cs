using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Forms;

internal static class LauncherEntry
{
    // Quote each argument for Windows CommandLineToArgvW. No shell is used.
    private static string Quote(string value)
    {
        var result = new StringBuilder("\"");
        int slashes = 0;
        foreach (char ch in value) {
            if (ch == '\\') { slashes++; continue; }
            result.Append('\\', ch == '\"' ? 2 * slashes + 1 : slashes);
            result.Append(ch);
            slashes = 0;
        }
        result.Append('\\', 2 * slashes).Append('\"');
        return result.ToString();
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try {
            string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtime");
            string binary = Path.Combine(folder, "SDVG-runtime.exe");
            if (!File.Exists(binary)) throw new FileNotFoundException();
            var info = new ProcessStartInfo(binary) {
                WorkingDirectory = folder,
                UseShellExecute = false,
                Arguments = string.Join(" ", Array.ConvertAll(args, Quote))
            };
            using (var app = Process.Start(info)) {
                if (app == null) throw new InvalidOperationException();
                app.WaitForExit();
                return app.ExitCode;
            }
        } catch {
            if (!String.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.Ordinal))
                MessageBox.Show("Не удалось запустить SDVGlauncher. Если это ZIP, извлеки все файлы. Если это установленная версия, запусти установщик ещё раз.",
                    "SDVGlauncher", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
