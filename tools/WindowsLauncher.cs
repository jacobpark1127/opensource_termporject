using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("테크뇽 AI 학습 시뮬레이터")]
[assembly: AssemblyProduct("테크뇽 AI 학습 시뮬레이터")]
[assembly: AssemblyDescription("테크뇽 AI 학습 시뮬레이터 (Windows 64비트)")]

internal static class WindowsLauncher
{
    private const string AppTitle = "테크뇽 AI 학습 시뮬레이터";

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SetWindowTextW(IntPtr hWnd, string lpString);

    [STAThread]
    private static int Main()
    {
        string gameDirectory = Path.Combine(Path.GetTempPath(), "Technyong-" + Guid.NewGuid().ToString("N"));
        try
        {
            ExtractGame(gameDirectory);
            var startInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(gameDirectory, "Technyong.exe"),
                WorkingDirectory = gameDirectory,
                UseShellExecute = false
            };
            using (Process game = Process.Start(startInfo))
            {
                for (int i = 0; i < 80 && !game.HasExited; i++)
                {
                    game.Refresh();
                    if (game.MainWindowHandle != IntPtr.Zero)
                    {
                        SetWindowTextW(game.MainWindowHandle, AppTitle);
                        break;
                    }
                    Thread.Sleep(50);
                }
                game.WaitForExit();
                return game.ExitCode;
            }
        }
        catch (Exception error)
        {
            MessageBox.Show("게임을 실행하지 못했습니다.\n\n" + error.Message,
                AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        finally
        {
            if (Directory.Exists(gameDirectory))
            {
                try
                {
                    Directory.Delete(gameDirectory, true);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static void ExtractGame(string gameDirectory)
    {
        using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("TechnyongGame"))
        using (var archive = new ZipArchive(payload, ZipArchiveMode.Read))
        {
            archive.ExtractToDirectory(gameDirectory);
        }
    }
}
