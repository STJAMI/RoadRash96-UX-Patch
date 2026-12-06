// Standalone lightweight Uninstaller placed in <GameDir>\UX\Uninstall RoadRash UX.exe
// Restores original Road Rash (1996) files byte-for-byte while preserving SAVES\.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RoadRashUninstaller
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            bool silent = false;
            foreach (string a in args)
                if (a.Equals("--silent", StringComparison.OrdinalIgnoreCase)) silent = true;

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();

            string selfPath = Application.ExecutablePath;
            string uxDir = Path.GetDirectoryName(selfPath).TrimEnd('\\');
            string gameDir = Path.GetDirectoryName(uxDir).TrimEnd('\\');

            if (!File.Exists(Path.Combine(gameDir, "ROADRASH.EXE")))
            {
                if (!silent)
                    MessageBox.Show("Could not locate ROADRASH.EXE in parent folder:\n" + gameDir,
                        "Road Rash UX Uninstaller", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }

            if (Process.GetProcessesByName("ROADRASH").Length > 0)
            {
                if (!silent)
                    MessageBox.Show("ROADRASH.EXE is currently running. Please close the game before uninstalling.",
                        "Road Rash UX Uninstaller", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 2;
            }

            if (!silent)
            {
                DialogResult dr = MessageBox.Show(
                    "Restore original Road Rash (1996) files in:\n" + gameDir + "\n\n" +
                    "• Restores backed-up AWEMAN32.DLL (and original ROADRASH.EXE if patched)\n" +
                    "• Restores any files archived in _legacy_backup\\\n" +
                    "• Removes added UX wrappers, launcher, configs, and shortcuts\n" +
                    "• Keeps your SAVES\\ folder completely safe\n\n" +
                    "Continue?",
                    "Uninstall Road Rash UX Suite",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return 0;
            }

            try
            {
                string manifestPath = Path.Combine(uxDir, "install_manifest.txt");
                var files = new List<string>();
                var dirs = new List<string>();
                var archived = new List<string>();
                var shortcuts = new List<string>();
                string backupAwe = @"UX\AWEMAN32_orig.dll";
                string backupNoCd = "";

                if (File.Exists(manifestPath))
                {
                    foreach (string raw in File.ReadAllLines(manifestPath))
                    {
                        string line = raw.Trim();
                        if (line.StartsWith("BACKUP_AWE=")) backupAwe = line.Substring(11);
                        else if (line.StartsWith("NOCD_BACKUP=")) backupNoCd = line.Substring(12);
                        else if (line.StartsWith("FILE=")) files.Add(line.Substring(5));
                        else if (line.StartsWith("DIR=")) dirs.Add(line.Substring(4));
                        else if (line.StartsWith("ARCHIVED=")) archived.Add(line.Substring(9));
                        else if (line.StartsWith("SHORTCUT=")) shortcuts.Add(line.Substring(9));
                    }
                }

                // 1. Shortcuts
                foreach (string s in shortcuts)
                {
                    try
                    {
                        if (File.Exists(s)) File.Delete(s);
                        string sDir = Path.GetDirectoryName(s);
                        if (!string.IsNullOrEmpty(sDir) && sDir.EndsWith("Road Rash (1996) UX", StringComparison.OrdinalIgnoreCase) &&
                            Directory.Exists(sDir) && Directory.GetFileSystemEntries(sDir).Length == 0)
                            Directory.Delete(sDir);
                    }
                    catch { }
                }

                // 2. Added UX files (skip self and AWEMAN32.DLL)
                foreach (string f in files)
                {
                    if (f.Equals("AWEMAN32.DLL", StringComparison.OrdinalIgnoreCase)) continue;
                    string full = Path.Combine(gameDir, f);
                    if (full.Equals(selfPath, StringComparison.OrdinalIgnoreCase)) continue;
                    try { if (File.Exists(full)) File.Delete(full); } catch { }
                }

                // 3. Restore original AWEMAN32.DLL
                string aweOrig = Path.Combine(gameDir, backupAwe);
                string aweDest = Path.Combine(gameDir, "AWEMAN32.DLL");
                string aweBak2 = Path.Combine(gameDir, @"_legacy_backup\AWEMAN32.DLL");
                if (File.Exists(aweOrig))
                {
                    File.Copy(aweOrig, aweDest, true);
                    try { File.Delete(aweOrig); } catch { }
                    try { if (File.Exists(aweBak2)) File.Delete(aweBak2); } catch { }
                }
                else if (File.Exists(aweBak2))
                {
                    File.Copy(aweBak2, aweDest, true);
                    try { File.Delete(aweBak2); } catch { }
                }

                // 4. Restore original ROADRASH.EXE if No-CD patched
                if (!string.IsNullOrEmpty(backupNoCd))
                {
                    string exeOrig = Path.Combine(gameDir, backupNoCd);
                    if (File.Exists(exeOrig))
                    {
                        File.Copy(exeOrig, Path.Combine(gameDir, "ROADRASH.EXE"), true);
                        try { File.Delete(exeOrig); } catch { }
                    }
                }

                // 5. Restore archived legacy clutter
                foreach (string a in archived)
                {
                    string src = Path.Combine(gameDir, @"_legacy_backup\" + a);
                    string dst = Path.Combine(gameDir, a);
                    if (File.Exists(src))
                    {
                        if (File.Exists(dst)) File.Delete(dst);
                        File.Move(src, dst);
                    }
                }

                // 6. Clean logs, manifest, and empty directories (never SAVES\)
                try { if (File.Exists(Path.Combine(uxDir, "roadrash_ux.log"))) File.Delete(Path.Combine(uxDir, "roadrash_ux.log")); } catch { }
                try { if (File.Exists(manifestPath)) File.Delete(manifestPath); } catch { }

                dirs.Add(@"AUDIO\SOUNDFONTS");
                dirs.Add(@"UX\tools");
                dirs.Add("Shaders");
                dirs.Add("_legacy_backup");
                dirs.Sort((a, b) => b.Length.CompareTo(a.Length));
                foreach (string d in dirs)
                    TryDeleteEmptyTree(Path.Combine(gameDir, d));

                if (!silent)
                {
                    MessageBox.Show(
                        "Road Rash (1996) has been restored to its original files!\nYour SAVES\\ folder was preserved.",
                        "Uninstall Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                // Schedule clean self-delete of UX\Uninstall RoadRash UX.exe and empty UX\ folder after exit
                string cmd = string.Format("/c ping -n 2 127.0.0.1 >nul & del /f /q \"{0}\" & rmdir \"{1}\"", selfPath, uxDir);
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = cmd,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                return 0;
            }
            catch (Exception ex)
            {
                if (!silent)
                    MessageBox.Show("Uninstall error:\n" + ex.Message, "Road Rash UX Uninstaller", MessageBoxButtons.OK, MessageBoxIcon.Error);
                else
                    Console.Error.WriteLine(ex.Message);
                return 3;
            }
        }

        static void TryDeleteEmptyTree(string path)
        {
            if (!Directory.Exists(path)) return;
            try
            {
                foreach (string sub in Directory.GetDirectories(path))
                    TryDeleteEmptyTree(sub);
                if (Directory.GetFileSystemEntries(path).Length == 0)
                    Directory.Delete(path);
            }
            catch { }
        }
    }
}
