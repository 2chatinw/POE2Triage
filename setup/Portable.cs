// The one file for friends (19 Dec, owner: "just click and it opens", no installer): POE2Triage.exe with the friend package
// (dist\POE2Triage.zip) inside. Double-click: the first time (or when this file is newer than the copy on the PC) it unpacks the
// program to %LOCALAPPDATA%\POE2Triage — keeping the friend's own config.json / price.json / slots-custom.json. Then it looks for
// a newer release (Update.cs, 24 Dec) and starts the program. Arguments pass through (--watch …).
// "/unpack <folder>" = unpack only (for testing).
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Poe2Triage;

static class Portable
{
    [STAThread]
    static int Main(string[] args)
    {
        var me = Update.VersionOf(Assembly.GetExecutingAssembly().Location);
        if (args.Length >= 2 && args[0] == "/unpack") { try { Unpack(args[1], me); return 0; } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; } }
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "POE2Triage");
#if LOCALTEST
        dir = Environment.GetEnvironmentVariable("POE2T_DIR");
#endif
        var exe = Path.Combine(dir, "POE2Triage.exe");
        try
        {
            bool mine;
            using (var mx = new Mutex(true, Update.AppMutex, out mine))   // held while files change: the game watcher does not start the program meanwhile
            {
                if (mine)
                {
                    if (!File.Exists(exe) || Update.VersionOf(exe) < me)
                        try { Unpack(dir, me); } catch (Exception ex) { if (!File.Exists(exe)) throw; Log(dir, "unpack: " + ex.Message); }
                    Update.Run(dir, s => Log(dir, s));
                }
                else if (!File.Exists(exe)) throw new Exception("POE2Triage เปิดอยู่");
                Process.Start(new ProcessStartInfo(exe, string.Join(" ", args.Select(a => a.Contains(" ") ? "\"" + a + "\"" : a)) + (mine ? " --fresh" : "")) { WorkingDirectory = dir, UseShellExecute = false });
                if (mine) mx.ReleaseMutex();
            }
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("เปิด POE2Triage ไม่ได้: " + ex.Message + "\n\nโฟลเดอร์โปรแกรม: " + dir, "POE2Triage", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }

    static void Unpack(string dir, Version me)
    {
        Directory.CreateDirectory(dir);
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip")) Update.Install(s, dir, me);
    }

    static void Log(string dir, string s) { try { File.AppendAllText(Path.Combine(dir, "log.txt"), DateTime.Now.ToString("dd/MM HH:mm:ss") + " [open] " + s + "\r\n", Encoding.UTF8); } catch { } }
}
