// Road Rash (1996) UX Enhancement Suite — Standalone Single-File Setup & Uninstaller
// Native .NET Framework 4.5+ WinForms (DPI-aware), zero copyrighted EA assets.
// Embeds compressed payload as managed resource "RoadRashPayload.zip".
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RoadRashSetup
{
    static class Native
    {
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        public static extern bool WritePrivateProfileStringA(
            string section, string key, string val, string filePath);
    }

    enum ExeNoCdState { Missing, UnpatchedV10A, AlreadyPatchedV10A, UnknownVersion }

    static class SetupEngine
    {
        public const string Version = "1.0.0";
        public const string RegSubKey = @"SOFTWARE\Electronic Arts\RoadRash 95";
        public const int NoCdOffset = 0x48BC0;

        private static readonly byte[] SigUnpatched = new byte[]
        {
            0x81, 0xEC, 0x04, 0x01, 0x00, 0x00, 0xA1, 0xE8, 0x55, 0x47, 0x00
        };
        private static readonly byte[] SigPatched = new byte[]
        {
            0x90, 0x90, 0x90, 0x90, 0x90, 0xC3, 0xA1, 0xE8, 0x55, 0x47, 0x00
        };

        public static readonly string[] LegacyClutterFiles = new[]
        {
            "RASHME.EXE", "RASHICON.DLL", "RASHPROP.DLL", "ROADRASH.BAK",
            "QuickSFV.EXE", "QuickSFV.ini", "KISS.sfv", "Verifiy Game Files.bat",
            "unins000.exe", "unins000.dat"
        };

        public static bool IsValidGameDir(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return false;
            string exe = Path.Combine(dir, "ROADRASH.EXE");
            if (!File.Exists(exe)) return false;
            return Directory.Exists(Path.Combine(dir, "DATA")) ||
                   Directory.Exists(Path.Combine(dir, "AUDIO")) ||
                   Directory.Exists(Path.Combine(dir, "IMAGES"));
        }

        public static string AutoDetectGameDir()
        {
            var candidates = new List<string>();
            TryAddRegPath(candidates, Registry.CurrentUser, RegSubKey);
            TryAddRegPath(candidates, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Electronic Arts\RoadRash 95");
            TryAddRegPath(candidates, Registry.LocalMachine, RegSubKey);

            // Also check current directory in case user dropped installer inside or next to game folder
            string selfDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            candidates.Add(selfDir);
            string parentDir = Path.GetDirectoryName(selfDir);
            if (!string.IsNullOrEmpty(parentDir)) candidates.Add(parentDir);

            string[] common = new[]
            {
                @"C:\ROADRASH",
                @"C:\Road Rash",
                @"C:\Games\ROADRASH",
                @"C:\Games\Road Rash",
                @"C:\Program Files (x86)\Electronic Arts\Road Rash",
                @"C:\Program Files (x86)\Road Rash",
                @"D:\ROADRASH",
                @"D:\Games\ROADRASH",
                @"D:\Games\Road Rash"
            };
            candidates.AddRange(common);

            foreach (string c in candidates)
            {
                if (IsValidGameDir(c)) return c.TrimEnd('\\');
            }
            return "";
        }

        private static void TryAddRegPath(List<string> list, RegistryKey root, string subKey)
        {
            try
            {
                using (RegistryKey rk = root.OpenSubKey(subKey))
                {
                    if (rk != null)
                    {
                        string p = rk.GetValue("Path") as string;
                        if (!string.IsNullOrWhiteSpace(p)) list.Add(p.Trim().TrimEnd('\\'));
                    }
                }
            }
            catch { }
        }

        public static bool CanWriteToDir(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".rr_ux_write_test_" + Process.GetCurrentProcess().Id + ".tmp");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static ExeNoCdState InspectNoCdState(string dir)
        {
            string exe = Path.Combine(dir, "ROADRASH.EXE");
            if (!File.Exists(exe)) return ExeNoCdState.Missing;
            try
            {
                using (FileStream fs = File.OpenRead(exe))
                {
                    if (fs.Length < NoCdOffset + SigUnpatched.Length) return ExeNoCdState.UnknownVersion;
                    fs.Seek(NoCdOffset, SeekOrigin.Begin);
                    byte[] buf = new byte[SigUnpatched.Length];
                    if (fs.Read(buf, 0, buf.Length) != buf.Length) return ExeNoCdState.UnknownVersion;
                    if (BytesEqual(buf, SigUnpatched)) return ExeNoCdState.UnpatchedV10A;
                    if (BytesEqual(buf, SigPatched)) return ExeNoCdState.AlreadyPatchedV10A;
                    return ExeNoCdState.UnknownVersion;
                }
            }
            catch
            {
                return ExeNoCdState.UnknownVersion;
            }
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static bool IsAlreadyInstalled(string dir)
        {
            return File.Exists(Path.Combine(dir, @"UX\install_manifest.txt")) ||
                   File.Exists(Path.Combine(dir, @"UX\AWEMAN32_orig.dll"));
        }

        public static bool IsGameRunning()
        {
            return Process.GetProcessesByName("ROADRASH").Length > 0;
        }

        public static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description, string iconLocation)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath));
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            object lnk = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
            Type lnkType = lnk.GetType();
            lnkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { targetPath });
            lnkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { workingDir });
            lnkType.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { description });
            if (!string.IsNullOrEmpty(iconLocation))
                lnkType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { iconLocation });
            lnkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
        }

        public class InstallOptions
        {
            public string GameDir;
            public bool IncludeSoundFont = true;
            public bool CreateShortcuts = true;
            public bool ArchiveLegacy = false;
            public bool ApplyNoCd = false;
            public bool OverwriteConfigs = false;
        }

        public static void PerformInstall(InstallOptions opt, Action<string, int> report)
        {
            string dir = opt.GameDir.TrimEnd('\\');
            if (!IsValidGameDir(dir))
                throw new InvalidOperationException("Selected folder does not contain a valid Road Rash installation.");
            if (IsGameRunning())
                throw new InvalidOperationException("ROADRASH.EXE is currently running. Please close the game before installing.");

            string manifestPath = Path.Combine(dir, @"UX\install_manifest.txt");
            var existingFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var existingDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var existingArchived = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var existingShortcuts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string backupAwe = "";
            string backupNoCd = "";

            // Preserve prior manifest records if upgrading
            if (File.Exists(manifestPath))
            {
                foreach (string raw in File.ReadAllLines(manifestPath))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("BACKUP_AWE=")) backupAwe = line.Substring(11);
                    else if (line.StartsWith("NOCD_BACKUP=")) backupNoCd = line.Substring(12);
                    else if (line.StartsWith("FILE=")) existingFiles.Add(line.Substring(5));
                    else if (line.StartsWith("DIR=")) existingDirs.Add(line.Substring(4));
                    else if (line.StartsWith("ARCHIVED=")) existingArchived.Add(line.Substring(9));
                    else if (line.StartsWith("SHORTCUT=")) existingShortcuts.Add(line.Substring(9));
                }
            }

            report("Backing up original AWEMAN32.DLL...", 10);
            string uxDir = Path.Combine(dir, "UX");
            string bakDir = Path.Combine(dir, "_legacy_backup");
            Directory.CreateDirectory(uxDir);
            Directory.CreateDirectory(Path.Combine(dir, "SAVES"));

            string awePath = Path.Combine(dir, "AWEMAN32.DLL");
            string aweOrig = Path.Combine(uxDir, "AWEMAN32_orig.dll");
            if (!File.Exists(aweOrig) && File.Exists(awePath))
            {
                File.Copy(awePath, aweOrig, false);
                Directory.CreateDirectory(bakDir);
                string aweBak2 = Path.Combine(bakDir, "AWEMAN32.DLL");
                if (!File.Exists(aweBak2)) File.Copy(awePath, aweBak2, false);
                backupAwe = @"UX\AWEMAN32_orig.dll";
            }
            else if (File.Exists(aweOrig))
            {
                backupAwe = @"UX\AWEMAN32_orig.dll";
            }

            report("Extracting Road Rash UX Enhancement Suite...", 25);
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream resStream = asm.GetManifestResourceStream("RoadRashPayload.zip"))
            {
                if (resStream == null)
                    throw new InvalidOperationException("Embedded payload archive 'RoadRashPayload.zip' is missing.");

                using (ZipArchive zip = new ZipArchive(resStream, ZipArchiveMode.Read))
                {
                    int total = zip.Entries.Count;
                    int idx = 0;
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        idx++;
                        string relPath = entry.FullName.Replace('/', '\\').TrimStart('\\');
                        if (string.IsNullOrEmpty(relPath)) continue;

                        // Skip SoundFont if user unchecked it
                        if (!opt.IncludeSoundFont &&
                            relPath.StartsWith(@"AUDIO\SOUNDFONTS\", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (entry.FullName.EndsWith("/"))
                        {
                            string dRel = relPath.TrimEnd('\\');
                            Directory.CreateDirectory(Path.Combine(dir, dRel));
                            existingDirs.Add(dRel);
                            continue;
                        }

                        string destPath = Path.Combine(dir, relPath);
                        string parentRel = Path.GetDirectoryName(relPath);
                        if (!string.IsNullOrEmpty(parentRel))
                        {
                            Directory.CreateDirectory(Path.Combine(dir, parentRel));
                            AddParentDirs(existingDirs, parentRel);
                        }

                        // Preserve existing user configs on upgrade unless OverwriteConfigs is checked
                        bool isUserCfg = relPath.Equals("ddraw.ini", StringComparison.OrdinalIgnoreCase) ||
                                         relPath.Equals("roadrash_ux.ini", StringComparison.OrdinalIgnoreCase);
                        if (isUserCfg && File.Exists(destPath) && !opt.OverwriteConfigs)
                        {
                            existingFiles.Add(relPath);
                            continue;
                        }

                        entry.ExtractToFile(destPath, true);
                        existingFiles.Add(relPath);

                        int pct = 25 + (int)((idx * 50.0) / Math.Max(1, total));
                        report("Extracting " + relPath + "...", pct);
                    }
                }
            }

            // If SoundFont was unchecked, switch MidiMode to system (still volume-bug protected!)
            string uxIni = Path.Combine(dir, "roadrash_ux.ini");
            if (!opt.IncludeSoundFont && File.Exists(uxIni))
            {
                Native.WritePrivateProfileStringA("Audio", "MidiMode", "system", uxIni);
            }

            // Optional No-CD Patch (strictly signature-verified v1.0A!)
            if (opt.ApplyNoCd && InspectNoCdState(dir) == ExeNoCdState.UnpatchedV10A)
            {
                report("Backing up and applying safe v1.0A No-CD patch...", 80);
                Directory.CreateDirectory(bakDir);
                string exePath = Path.Combine(dir, "ROADRASH.EXE");
                string exeOrig = Path.Combine(bakDir, "ROADRASH.EXE.orig");
                if (!File.Exists(exeOrig)) File.Copy(exePath, exeOrig, false);
                using (FileStream fs = new FileStream(exePath, FileMode.Open, FileAccess.ReadWrite))
                {
                    fs.Seek(NoCdOffset, SeekOrigin.Begin);
                    fs.Write(new byte[] { 0x90, 0x90, 0x90, 0x90, 0x90, 0xC3 }, 0, 6);
                }
                backupNoCd = @"_legacy_backup\ROADRASH.EXE.orig";
            }

            // Optional Legacy Clutter Archiving
            if (opt.ArchiveLegacy)
            {
                report("Archiving legacy/repack clutter to _legacy_backup\\...", 85);
                Directory.CreateDirectory(bakDir);
                foreach (string name in LegacyClutterFiles)
                {
                    string src = Path.Combine(dir, name);
                    if (File.Exists(src))
                    {
                        string dst = Path.Combine(bakDir, name);
                        if (File.Exists(dst)) File.Delete(dst);
                        File.Move(src, dst);
                        existingArchived.Add(name);
                    }
                }
            }

            // Seed optimal HKCU defaults (preserving user's existing Controls if already set)
            report("Configuring portable HKCU game settings...", 90);
            SeedRegistryDefaults(dir);

            // Optional Desktop & Start Menu shortcuts
            if (opt.CreateShortcuts)
            {
                report("Creating Desktop and Start Menu shortcuts...", 94);
                string launcherExe = Path.Combine(dir, "RoadRash Launcher.exe");
                string uninstExe = Path.Combine(dir, @"UX\Uninstall RoadRash UX.exe");
                string gameExe = Path.Combine(dir, "ROADRASH.EXE");
                string iconLoc = File.Exists(gameExe) ? gameExe + ",0" : launcherExe + ",0";

                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Road Rash (1996).lnk");
                CreateShortcut(desktopLnk, launcherExe, dir, "Road Rash (1996) Launcher & UX Settings", iconLoc);
                existingShortcuts.Add(desktopLnk);

                string smDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Road Rash (1996) UX");
                string smPlay = Path.Combine(smDir, "Road Rash (1996).lnk");
                string smUninst = Path.Combine(smDir, "Uninstall Road Rash UX.lnk");
                CreateShortcut(smPlay, launcherExe, dir, "Road Rash (1996) Launcher & UX Settings", iconLoc);
                existingShortcuts.Add(smPlay);
                if (File.Exists(uninstExe))
                {
                    CreateShortcut(smUninst, uninstExe, dir, "Restore Original Road Rash (1996)", uninstExe + ",0");
                    existingShortcuts.Add(smUninst);
                }
            }

            // Write clean install manifest
            report("Writing installation manifest...", 98);
            var lines = new List<string>();
            lines.Add("VERSION=" + Version);
            if (!string.IsNullOrEmpty(backupAwe)) lines.Add("BACKUP_AWE=" + backupAwe);
            if (!string.IsNullOrEmpty(backupNoCd)) lines.Add("NOCD_BACKUP=" + backupNoCd);
            foreach (string a in existingArchived) lines.Add("ARCHIVED=" + a);
            foreach (string f in existingFiles) lines.Add("FILE=" + f);
            foreach (string d in existingDirs) lines.Add("DIR=" + d);
            foreach (string s in existingShortcuts) lines.Add("SHORTCUT=" + s);
            File.WriteAllLines(manifestPath, lines.ToArray(), Encoding.UTF8);

            report("Installation complete!", 100);
        }

        private static void AddParentDirs(HashSet<string> dirs, string relDir)
        {
            string cur = relDir.TrimEnd('\\');
            while (!string.IsNullOrEmpty(cur))
            {
                // Never record core original EA folders or SAVES for deletion
                if (!cur.Equals("AUDIO", StringComparison.OrdinalIgnoreCase) &&
                    !cur.Equals("DATA", StringComparison.OrdinalIgnoreCase) &&
                    !cur.Equals("IMAGES", StringComparison.OrdinalIgnoreCase) &&
                    !cur.Equals("TEXT", StringComparison.OrdinalIgnoreCase) &&
                    !cur.Equals("VIDEO", StringComparison.OrdinalIgnoreCase) &&
                    !cur.Equals("SAVES", StringComparison.OrdinalIgnoreCase))
                {
                    dirs.Add(cur);
                }
                int idx = cur.LastIndexOf('\\');
                cur = (idx > 0) ? cur.Substring(0, idx) : "";
            }
        }

        private static void SeedRegistryDefaults(string gameDir)
        {
            using (RegistryKey rk = Registry.CurrentUser.CreateSubKey(RegSubKey))
            {
                rk.SetValue("Path", gameDir, RegistryValueKind.String);
                SetIfMissing(rk, "HiRes", new byte[] { 1 }, RegistryValueKind.Binary);
                SetIfMissing(rk, "Inset", new byte[] { 0 }, RegistryValueKind.Binary);
                SetIfMissing(rk, "HiResBikers", new byte[] { 1 }, RegistryValueKind.Binary);
                SetIfMissing(rk, "HiResCars", new byte[] { 1 }, RegistryValueKind.Binary);
                SetIfMissing(rk, "CheckDialup", new byte[] { 0 }, RegistryValueKind.Binary);
                SetIfMissing(rk, "OpponentList", new byte[] { 1 }, RegistryValueKind.Binary);
                SetIfMissing(rk, "MiniDash", new byte[] { 0 }, RegistryValueKind.Binary);
                SetIfMissing(rk, "ChatState", new byte[] { 2 }, RegistryValueKind.Binary);
                SetIfMissing(rk, "AlternateArtwork", new byte[] { 0 }, RegistryValueKind.Binary);
                SetIfMissing(rk, "VideoMode", 2, RegistryValueKind.DWord);

                // Authentic Classic 1996 keyboard + simultaneous XInput gamepad defaults
                byte[] classicPlusXInput = new byte[]
                {
                    0x25, 0x94,  // Accel: Up
                    0x27, 0x96,  // Brake: Down
                    0x28, 0x93,  // Turn Left: Left
                    0x2A, 0x84,  // Lean Left: Home
                    0x04, 0x6E,  // Nitro: N
                    0x01, 0x85,  // Swing: Insert / Num0
                    0x02, 0x0D,  // Kick: Enter
                    0x03, 0x20,  // Backhand (Punch): Space
                    0x05, 0x64,  // Dismount: D
                    0x26, 0x95,  // Turn Right: Right
                    0x29, 0x81   // Lean Right: PageUp
                };
                SetIfMissing(rk, "Controls", classicPlusXInput, RegistryValueKind.Binary);
            }
        }

        private static void SetIfMissing(RegistryKey rk, string name, object val, RegistryValueKind kind)
        {
            if (rk.GetValue(name) == null) rk.SetValue(name, val, kind);
        }

        public static void PerformUninstall(string gameDir, Action<string, int> report)
        {
            string dir = gameDir.TrimEnd('\\');
            if (IsGameRunning())
                throw new InvalidOperationException("ROADRASH.EXE is currently running. Please close the game first.");

            string manifestPath = Path.Combine(dir, @"UX\install_manifest.txt");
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
            else
            {
                // Fallback list if manifest was manually removed
                files.AddRange(new[]
                {
                    "RoadRash Launcher.exe", "ddraw.dll", "ddraw.ini", "cnc-ddraw config.exe",
                    "roadrash_ux.ini", "ipxwrapper.dll", "wsock32.dll", "mswsock.dll", "dpwsockx.dll",
                    @"AUDIO\SOUNDFONTS\GeneralUser_GS.sf2", @"AUDIO\SOUNDFONTS\GeneralUser_GS_LICENSE.txt",
                    @"UX\Uninstall RoadRash UX.exe", @"UX\tools\ipxconfig.exe", @"UX\tools\ipxwrapper_license.txt"
                });
            }

            report("Removing shortcuts...", 15);
            foreach (string s in shortcuts)
            {
                try
                {
                    if (File.Exists(s)) File.Delete(s);
                    string sDir = Path.GetDirectoryName(s);
                    if (!string.IsNullOrEmpty(sDir) && sDir.EndsWith("Road Rash (1996) UX", StringComparison.OrdinalIgnoreCase) &&
                        Directory.Exists(sDir) && Directory.GetFileSystemEntries(sDir).Length == 0)
                    {
                        Directory.Delete(sDir);
                    }
                }
                catch { }
            }

            report("Removing UX enhancement files...", 35);
            foreach (string f in files)
            {
                if (f.Equals("AWEMAN32.DLL", StringComparison.OrdinalIgnoreCase)) continue; // Restored next
                string full = Path.Combine(dir, f);
                try { if (File.Exists(full)) File.Delete(full); } catch { }
            }

            report("Restoring original AWEMAN32.DLL...", 55);
            string aweOrigFull = Path.Combine(dir, backupAwe);
            string aweDest = Path.Combine(dir, "AWEMAN32.DLL");
            string aweBak2 = Path.Combine(dir, @"_legacy_backup\AWEMAN32.DLL");
            if (File.Exists(aweOrigFull))
            {
                File.Copy(aweOrigFull, aweDest, true);
                try { File.Delete(aweOrigFull); } catch { }
                try { if (File.Exists(aweBak2)) File.Delete(aweBak2); } catch { }
            }
            else if (File.Exists(aweBak2))
            {
                File.Copy(aweBak2, aweDest, true);
                try { File.Delete(aweBak2); } catch { }
            }

            if (!string.IsNullOrEmpty(backupNoCd))
            {
                report("Restoring original unpatched ROADRASH.EXE...", 70);
                string exeOrigFull = Path.Combine(dir, backupNoCd);
                if (File.Exists(exeOrigFull))
                {
                    File.Copy(exeOrigFull, Path.Combine(dir, "ROADRASH.EXE"), true);
                    try { File.Delete(exeOrigFull); } catch { }
                }
            }

            report("Restoring archived legacy files...", 80);
            foreach (string a in archived)
            {
                string src = Path.Combine(dir, @"_legacy_backup\" + a);
                string dst = Path.Combine(dir, a);
                if (File.Exists(src))
                {
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Move(src, dst);
                }
            }

            report("Cleaning up empty UX directories (keeping SAVES\\ safe)...", 92);
            try { if (File.Exists(Path.Combine(dir, @"UX\roadrash_ux.log"))) File.Delete(Path.Combine(dir, @"UX\roadrash_ux.log")); } catch { }
            try { if (File.Exists(manifestPath)) File.Delete(manifestPath); } catch { }

            dirs.Add(@"AUDIO\SOUNDFONTS");
            dirs.Add(@"UX\tools");
            dirs.Add("UX");
            dirs.Add("Shaders");
            dirs.Add("_legacy_backup");
            // Delete deepest subdirectories first, only if empty
            dirs.Sort((a, b) => b.Length.CompareTo(a.Length));
            foreach (string d in dirs)
            {
                string full = Path.Combine(dir, d);
                TryDeleteEmptyTree(full);
            }

            report("Original game restored cleanly! (SAVES\\ preserved)", 100);
        }

        private static void TryDeleteEmptyTree(string path)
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

    public class SetupForm : Form
    {
        private readonly float dpiScale;
        private Font fontReg, fontBold, fontSmall, fontTitle;

        private TextBox txtDir;
        private Button btnBrowse;
        private Button btnElevate;
        private Label lblDetectStatus;
        private Label lblNoCdStatus;

        private CheckBox chkCore;
        private CheckBox chkSoundFont;
        private CheckBox chkShortcuts;
        private CheckBox chkArchiveLegacy;
        private CheckBox chkNoCd;
        private CheckBox chkOverwriteCfg;
        private Label lblChkCore;
        private Label lblChkNoCd;
        private Label lblChkOverwrite;

        private ProgressBar progressBar;
        private Label lblProgress;
        private Button btnUninstall;
        private Button btnInstall;

        private int S(int px) { return (int)Math.Round(px * dpiScale); }

        public SetupForm(string initialDir)
        {
            using (Graphics g = CreateGraphics()) dpiScale = g.DpiX / 96.0f;
            if (dpiScale < 1.0f) dpiScale = 1.0f;

            fontReg   = new Font("Segoe UI", 9.0f, FontStyle.Regular);
            fontBold  = new Font("Segoe UI", 9.0f, FontStyle.Bold);
            fontSmall = new Font("Segoe UI", 8.2f, FontStyle.Regular);
            fontTitle = new Font("Segoe UI", 13.0f, FontStyle.Bold);

            AutoScaleMode = AutoScaleMode.None;
            Text = "Road Rash (1996) — Windows 10/11 UX Patch Installer v" + SetupEngine.Version;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(640), S(528));
            BackColor = Color.FromArgb(24, 26, 30);
            ForeColor = Color.FromArgb(236, 238, 242);
            Font = fontReg;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUI();

            string detected = !string.IsNullOrEmpty(initialDir) ? initialDir : SetupEngine.AutoDetectGameDir();
            txtDir.Text = detected;
            RefreshFolderState();
        }

        private void BuildUI()
        {
            // Header
            Panel header = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(S(640), S(68)),
                BackColor = Color.FromArgb(16, 18, 22)
            };
            PictureBox pic = new PictureBox
            {
                Location = new Point(S(16), S(16)),
                Size = new Size(S(36), S(36)),
                SizeMode = PictureBoxSizeMode.StretchImage
            };
            if (Icon != null) pic.Image = Icon.ToBitmap();

            header.Controls.Add(pic);
            header.Controls.Add(new Label
            {
                Text = "ROAD RASH (1996) — UX ENHANCEMENT INSTALLER",
                Font = fontTitle,
                ForeColor = Color.FromArgb(255, 198, 66),
                Location = new Point(S(62), S(11)),
                AutoSize = true
            });
            header.Controls.Add(new Label
            {
                Text = "Zero-Redesign Windows 10/11 UX Patch  •  100% Reversible  •  Original Game Required",
                Font = fontSmall,
                ForeColor = Color.FromArgb(160, 168, 180),
                Location = new Point(S(64), S(38)),
                AutoSize = true
            });
            Controls.Add(header);

            // Step 1: Game Folder Selection
            GroupBox grpDir = MakeGroup("1. Select Your Original Road Rash (1996) Game Folder", 16, 80, 608, 120);
            txtDir = new TextBox
            {
                Location = new Point(S(14), S(28)),
                Size = new Size(S(476), S(26)),
                BackColor = Color.FromArgb(36, 39, 46),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = fontReg
            };
            txtDir.TextChanged += (s, e) => RefreshFolderState();

            btnBrowse = MakeSecBtn("Browse...", 498, 26, 96);
            btnBrowse.Click += (s, e) => BrowseForFolder();

            lblDetectStatus = new Label
            {
                Location = new Point(S(14), S(60)),
                Size = new Size(S(440), S(22)),
                Font = fontSmall
            };
            lblNoCdStatus = new Label
            {
                Location = new Point(S(14), S(84)),
                Size = new Size(S(440), S(22)),
                Font = fontSmall,
                ForeColor = Color.FromArgb(160, 168, 180)
            };

            btnElevate = new Button
            {
                Text = "Restart as Admin",
                Location = new Point(S(464), S(66)),
                Size = new Size(S(130), S(30)),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(186, 118, 22),
                ForeColor = Color.FromArgb(18, 18, 20),
                Font = fontBold,
                Visible = false,
                Cursor = Cursors.Hand
            };
            btnElevate.FlatAppearance.BorderSize = 0;
            btnElevate.Click += (s, e) => RestartElevated();

            grpDir.Controls.AddRange(new Control[] { txtDir, btnBrowse, lblDetectStatus, lblNoCdStatus, btnElevate });
            Controls.Add(grpDir);

            // Step 2: Options
            GroupBox grpOpts = MakeGroup("2. Enhancement Components && Options", 16, 212, 608, 198);
            chkCore = MakeCheckRow(grpOpts, "Core UX Suite (cnc-ddraw 4:3, MIDI Fix, XInput Pad, Portable, Alt+F4, LAN, Launcher)", 14, 26, 582, out lblChkCore);
            chkCore.Checked = true;
            SetCheckEnabled(chkCore, lblChkCore, false);

            Label tmpLbl;
            chkSoundFont = MakeCheckRow(grpOpts, "Install GeneralUser GS v1.471 SoundFont (31 MB — rich rock guitars && drums)", 14, 54, 582, out tmpLbl);
            chkSoundFont.Checked = true;

            chkShortcuts = MakeCheckRow(grpOpts, "Create Desktop && Start Menu shortcuts to RoadRash Launcher.exe", 14, 82, 582, out tmpLbl);
            chkShortcuts.Checked = true;

            chkArchiveLegacy = MakeCheckRow(grpOpts, "Move unused legacy/repack clutter (RASHME.EXE, QuickSFV, etc.) into _legacy_backup\\", 14, 110, 582, out tmpLbl);
            chkArchiveLegacy.Checked = false;

            chkNoCd = MakeCheckRow(grpOpts, "Apply safe v1.0A No-CD patch (backs up original ROADRASH.EXE to _legacy_backup\\)", 14, 138, 582, out lblChkNoCd);
            chkNoCd.Checked = false;

            chkOverwriteCfg = MakeCheckRow(grpOpts, "Reset existing ddraw.ini && roadrash_ux.ini to defaults (only applies when upgrading)", 14, 166, 582, out lblChkOverwrite);
            chkOverwriteCfg.Checked = false;

            Controls.Add(grpOpts);

            // Progress area
            lblProgress = new Label
            {
                Text = "Ready. Your original files are automatically backed up; SAVES\\ is never deleted.",
                Location = new Point(S(18), S(422)),
                Size = new Size(S(604), S(20)),
                Font = fontSmall,
                ForeColor = Color.FromArgb(165, 174, 188)
            };
            progressBar = new ProgressBar
            {
                Location = new Point(S(16), S(446)),
                Size = new Size(S(608), S(16)),
                Style = ProgressBarStyle.Continuous
            };

            // Action Buttons
            btnUninstall = MakeSecBtn("Uninstall / Restore Original", 16, 476, 210);
            btnUninstall.Click += (s, e) => RunUninstall();

            Button btnClose = MakeSecBtn("Close", 356, 476, 92);
            btnClose.Click += (s, e) => Close();

            btnInstall = new Button
            {
                Text = "Install UX Suite",
                Location = new Point(S(458), S(474)),
                Size = new Size(S(166), S(36)),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(228, 152, 28),
                ForeColor = Color.FromArgb(18, 18, 20),
                Font = new Font("Segoe UI", 9.75f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnInstall.FlatAppearance.BorderSize = 0;
            btnInstall.Click += (s, e) => RunInstall();

            Controls.AddRange(new Control[] { lblProgress, progressBar, btnUninstall, btnClose, btnInstall });
        }

        private GroupBox MakeGroup(string title, int x, int y, int w, int h)
        {
            return new GroupBox
            {
                Text = title,
                Location = new Point(S(x), S(y)),
                Size = new Size(S(w), S(h)),
                ForeColor = Color.FromArgb(220, 224, 232),
                Font = fontBold
            };
        }

        private CheckBox MakeCheckRow(Control parent, string text, int x, int y, int w, out Label lbl)
        {
            CheckBox chk = new CheckBox
            {
                Text = "",
                Location = new Point(S(x), S(y + 1)),
                Size = new Size(S(18), S(20))
            };
            lbl = new Label
            {
                Text = text,
                Location = new Point(S(x + 22), S(y + 2)),
                Size = new Size(S(w - 22), S(22)),
                Font = fontReg,
                ForeColor = Color.FromArgb(228, 232, 240),
                Cursor = Cursors.Hand
            };
            lbl.Click += (s, e) => { if (chk.Enabled) chk.Checked = !chk.Checked; };
            parent.Controls.Add(chk);
            parent.Controls.Add(lbl);
            return chk;
        }

        private static void SetCheckEnabled(CheckBox chk, Label lbl, bool enabled)
        {
            chk.Enabled = enabled;
            if (lbl != null)
            {
                lbl.ForeColor = enabled ? Color.FromArgb(228, 232, 240) : Color.FromArgb(148, 156, 170);
                lbl.Cursor = enabled ? Cursors.Hand : Cursors.Default;
            }
        }

        private Button MakeSecBtn(string text, int x, int y, int w)
        {
            Button btn = new Button
            {
                Text = text,
                Location = new Point(S(x), S(y)),
                Size = new Size(S(w), S(32)),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(44, 48, 58),
                ForeColor = Color.FromArgb(236, 238, 242),
                Font = fontReg,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(72, 78, 92);
            return btn;
        }

        private void BrowseForFolder()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Select your original Road Rash (1996) folder (containing ROADRASH.EXE)";
                dlg.ShowNewFolderButton = false;
                if (Directory.Exists(txtDir.Text)) dlg.SelectedPath = txtDir.Text;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    txtDir.Text = dlg.SelectedPath;
                }
            }
        }

        private void RefreshFolderState()
        {
            string dir = txtDir.Text.Trim();
            btnElevate.Visible = false;

            if (string.IsNullOrEmpty(dir))
            {
                lblDetectStatus.ForeColor = Color.FromArgb(255, 198, 66);
                lblDetectStatus.Text = "Game folder not auto-detected — click Browse to select your Road Rash folder.";
                lblNoCdStatus.Text = "";
                btnInstall.Enabled = false;
                btnUninstall.Enabled = false;
                SetCheckEnabled(chkNoCd, lblChkNoCd, false);
                SetCheckEnabled(chkOverwriteCfg, lblChkOverwrite, false);
                return;
            }

            if (!SetupEngine.IsValidGameDir(dir))
            {
                lblDetectStatus.ForeColor = Color.FromArgb(240, 108, 108);
                lblDetectStatus.Text = "ROADRASH.EXE + game assets were not found in this folder.";
                lblNoCdStatus.Text = "Please browse to the folder containing your original ROADRASH.EXE.";
                btnInstall.Enabled = false;
                btnUninstall.Enabled = false;
                SetCheckEnabled(chkNoCd, lblChkNoCd, false);
                SetCheckEnabled(chkOverwriteCfg, lblChkOverwrite, false);
                return;
            }

            bool writable = SetupEngine.CanWriteToDir(dir);
            bool installed = SetupEngine.IsAlreadyInstalled(dir);
            ExeNoCdState nocd = SetupEngine.InspectNoCdState(dir);

            if (!writable)
            {
                lblDetectStatus.ForeColor = Color.FromArgb(255, 198, 66);
                lblDetectStatus.Text = "Valid Road Rash folder found, but Administrator access is required to modify it.";
                btnElevate.Visible = true;
                btnInstall.Enabled = false;
                btnUninstall.Enabled = false;
            }
            else
            {
                lblDetectStatus.ForeColor = Color.FromArgb(118, 224, 148);
                lblDetectStatus.Text = installed
                    ? "Valid Road Rash folder — UX Suite is already installed (Upgrade or Uninstall ready)."
                    : "Valid Road Rash (1996) installation detected — ready to install!";
                btnInstall.Enabled = true;
                btnInstall.Text = installed ? "Upgrade / Repair UX" : "Install UX Suite";
                btnUninstall.Enabled = installed;
            }

            SetCheckEnabled(chkOverwriteCfg, lblChkOverwrite, installed);
            if (!installed) chkOverwriteCfg.Checked = false;

            switch (nocd)
            {
                case ExeNoCdState.UnpatchedV10A:
                    lblNoCdStatus.Text = "ROADRASH.EXE: Unpatched original v1.0A detected (optional No-CD patch available).";
                    SetCheckEnabled(chkNoCd, lblChkNoCd, writable);
                    break;
                case ExeNoCdState.AlreadyPatchedV10A:
                    lblNoCdStatus.Text = "ROADRASH.EXE: v1.0A is already No-CD patched.";
                    chkNoCd.Checked = false;
                    SetCheckEnabled(chkNoCd, lblChkNoCd, false);
                    break;
                default:
                    lblNoCdStatus.Text = "ROADRASH.EXE: Custom/other EXE build (No-CD patch skipped safely).";
                    chkNoCd.Checked = false;
                    SetCheckEnabled(chkNoCd, lblChkNoCd, false);
                    break;
            }
        }

        private void RestartElevated()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    Arguments = "--dir=\"" + txtDir.Text.Trim() + "\"",
                    Verb = "runas",
                    UseShellExecute = true
                };
                Process.Start(psi);
                Close();
            }
            catch { }
        }

        private void RunInstall()
        {
            var opt = new SetupEngine.InstallOptions
            {
                GameDir = txtDir.Text.Trim(),
                IncludeSoundFont = chkSoundFont.Checked,
                CreateShortcuts = chkShortcuts.Checked,
                ArchiveLegacy = chkArchiveLegacy.Checked,
                ApplyNoCd = chkNoCd.Checked && chkNoCd.Enabled,
                OverwriteConfigs = chkOverwriteCfg.Checked && chkOverwriteCfg.Enabled
            };

            SetBusy(true);
            try
            {
                SetupEngine.PerformInstall(opt, (msg, pct) =>
                {
                    lblProgress.Text = msg;
                    progressBar.Value = Math.Max(0, Math.Min(100, pct));
                    Application.DoEvents();
                });

                RefreshFolderState();
                DialogResult dr = MessageBox.Show(this,
                    "Road Rash (1996) UX Enhancement Suite was installed successfully!\n\n" +
                    "• Original AWEMAN32.DLL backed up safely.\n" +
                    "• SAVES\\ folder configured with automatic backups.\n" +
                    "• Launch anytime via 'RoadRash Launcher.exe' or 'ROADRASH.EXE'.\n\n" +
                    "Would you like to open RoadRash Launcher now?",
                    "Installation Complete",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);

                if (dr == DialogResult.Yes)
                {
                    string launcher = Path.Combine(opt.GameDir, "RoadRash Launcher.exe");
                    if (File.Exists(launcher))
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = launcher,
                            WorkingDirectory = opt.GameDir,
                            UseShellExecute = true
                        });
                    }
                    Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Installation failed:\n" + ex.Message, "Install Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
                RefreshFolderState();
            }
        }

        private void RunUninstall()
        {
            string dir = txtDir.Text.Trim();
            DialogResult confirm = MessageBox.Show(this,
                "Restore original Road Rash files in:\n" + dir + "\n\n" +
                "• Restores backed-up AWEMAN32.DLL (and ROADRASH.EXE if No-CD patched)\n" +
                "• Restores archived legacy files & removes added UX files/shortcuts\n" +
                "• Keeps your SAVES\\ folder completely untouched\n\n" +
                "Proceed with Uninstall?",
                "Confirm Uninstall / Restore Original",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            SetBusy(true);
            try
            {
                SetupEngine.PerformUninstall(dir, (msg, pct) =>
                {
                    lblProgress.Text = msg;
                    progressBar.Value = Math.Max(0, Math.Min(100, pct));
                    Application.DoEvents();
                });

                MessageBox.Show(this,
                    "Original Road Rash game files have been restored cleanly!\nYour SAVES\\ folder was kept safe.",
                    "Uninstall Complete",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Uninstall failed:\n" + ex.Message, "Uninstall Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
                RefreshFolderState();
            }
        }

        private void SetBusy(bool busy)
        {
            btnInstall.Enabled = !busy;
            btnUninstall.Enabled = !busy;
            btnBrowse.Enabled = !busy;
            txtDir.Enabled = !busy;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
        }

        [STAThread]
        static int Main(string[] args)
        {
            string dirArg = "";
            bool silentInstall = false;
            bool silentUninstall = false;
            bool optSf = true, optShortcuts = false, optArchive = false, optNoCd = false, optOverwrite = false;

            foreach (string a in args)
            {
                if (a.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
                    dirArg = a.Substring(6).Trim('"');
                else if (a.Equals("--silent-install", StringComparison.OrdinalIgnoreCase))
                    silentInstall = true;
                else if (a.Equals("--silent-uninstall", StringComparison.OrdinalIgnoreCase))
                    silentUninstall = true;
                else if (a.Equals("--soundfont=0", StringComparison.OrdinalIgnoreCase))
                    optSf = false;
                else if (a.Equals("--shortcuts=1", StringComparison.OrdinalIgnoreCase))
                    optShortcuts = true;
                else if (a.Equals("--archive=1", StringComparison.OrdinalIgnoreCase))
                    optArchive = true;
                else if (a.Equals("--nocd=1", StringComparison.OrdinalIgnoreCase))
                    optNoCd = true;
                else if (a.Equals("--overwrite=1", StringComparison.OrdinalIgnoreCase))
                    optOverwrite = true;
            }

            if (silentInstall)
            {
                try
                {
                    var opt = new SetupEngine.InstallOptions
                    {
                        GameDir = dirArg,
                        IncludeSoundFont = optSf,
                        CreateShortcuts = optShortcuts,
                        ArchiveLegacy = optArchive,
                        ApplyNoCd = optNoCd,
                        OverwriteConfigs = optOverwrite
                    };
                    SetupEngine.PerformInstall(opt, (m, p) => { });
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.Message);
                    return 1;
                }
            }

            if (silentUninstall)
            {
                try
                {
                    SetupEngine.PerformUninstall(dirArg, (m, p) => { });
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.Message);
                    return 1;
                }
            }

            try { Native.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(dirArg));
            return 0;
        }
    }
}
