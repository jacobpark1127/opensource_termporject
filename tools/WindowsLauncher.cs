using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

internal static class WindowsLauncher
{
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
                game.WaitForExit();
                return game.ExitCode;
            }
        }
        catch (Exception error)
        {
            MessageBox.Show("게임을 실행하지 못했습니다.\n\n" + error.Message,
                "테크뇽 AI 학습 시뮬레이터", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
