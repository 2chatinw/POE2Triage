// The one file for friends (19 Dec, owner: "just click and it opens", no installer): POE2Triage.exe with the friend package
// (dist\POE2Triage.zip) inside. Double-click: the first time (or when this file is a newer version) it unpacks the program
// to %LOCALAPPDATA%\POE2Triage — keeping the friend's own config.json / price.json / slots-custom.json — then starts it.
// Arguments pass through (--watch …). "/unpack <folder>" = unpack only (for testing).
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Portable
{
    static readonly string[] Keep = { "config.json", "price.json", "slots-custom.json" };

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "/unpack") { try { Unpack(args[1]); return 0; } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; } }
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "POE2Triage");
        var exe = Path.Combine(dir, "POE2Triage.exe");
        try
        {
            string stamp = Stamp(), have = null;
            try { have = File.ReadAllText(Path.Combine(dir, ".version")); } catch { }
            if (!File.Exists(exe) || have != stamp)
            {
                if (Running()) { if (!File.Exists(exe)) throw new Exception("POE2Triage เปิดอยู่"); }   // an older copy runs: start/show that one, update next time
                else { Unpack(dir); File.WriteAllText(Path.Combine(dir, ".version"), stamp); }
            }
            Process.Start(new ProcessStartInfo(exe, string.Join(" ", args.Select(a => a.Contains(" ") ? "\"" + a + "\"" : a))) { WorkingDirectory = dir });
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("เปิด POE2Triage ไม่ได้: " + ex.Message + "\n\nโฟลเดอร์โปรแกรม: " + dir, "POE2Triage", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }

    static string Stamp()
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("stamp.txt")) using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd().Trim();
    }

    static bool Running() { bool fresh; using (var m = new Mutex(false, @"Local\POE2Triage_Mutex", out fresh)) return !fresh; }

    static void Unpack(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
        using (var z = new ZipArchive(s, ZipArchiveMode.Read))
            foreach (var e in z.Entries)
            {
                var name = e.FullName.Replace('\\', '/');
                if (name.StartsWith("POE2Triage/", StringComparison.OrdinalIgnoreCase)) name = name.Substring(11);
                if (name.Length == 0 || name.EndsWith("/")) continue;
                var path = Path.GetFullPath(Path.Combine(dir, name.Replace('/', Path.DirectorySeparatorChar)));
                if (!path.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) continue;
                if (Keep.Contains(name, StringComparer.OrdinalIgnoreCase) && File.Exists(path)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var src = e.Open()) using (var dst = File.Create(path)) src.CopyTo(dst);
            }
    }
}
