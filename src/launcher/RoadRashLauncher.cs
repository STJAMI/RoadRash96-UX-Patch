// RoadRash Launcher & UX Settings Utility (Native .NET Framework 4.0 WinForms, DPI-Aware)
// Lightweight front-door for Road Rash (1996) — zero game redesign.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RoadRashLauncher
{
    static class Native
    {
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        public static extern uint GetPrivateProfileStringA(
            string section, string key, string def, StringBuilder retVal, uint size, string filePath);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        public static extern bool WritePrivateProfileStringA(
            string section, string key, string val, string filePath);
    }

    public class LauncherForm : Form
    {
        private readonly string gameDir;
        private readonly string ddrawIni;
        private readonly string uxIni;
        private readonly string savesDir;
        private readonly float dpiScale;
        private const string RegSubKey = @"SOFTWARE\Electronic Arts\RoadRash 95";

        private Font fontReg;
        private Font fontBold;
        private Font fontSmall;
        private Font fontTitle;

        // Display controls
        private ComboBox cbWindowMode;
        private ComboBox cbAspect;
        private ComboBox cbShader;
        private CheckBox chkVsync;
        private CheckBox chkFps60;
        private CheckBox chkSingleCpu;

        // Game Visuals & Language controls
        private ComboBox cbRaceRes;
        private ComboBox cbVideos;
        private ComboBox cbLanguage;
        private CheckBox chkHiBikers;
        private CheckBox chkHiCars;
        private CheckBox chkOpponents;
        private CheckBox chkMiniDash;

        // Audio controls
        private ComboBox cbMidiMode;
        private ComboBox cbSoundFont;
        private NumericUpDown numMidiGain;

        // Input controls
        private CheckBox chkXInput;
        private ComboBox cbXInputPreset;
        private NumericUpDown numDeadzone;
        private ComboBox cbKeyPreset;
        private Label lblKeyHint;

        // Status
        private Label lblStatus;

        private static readonly string[] ShaderPaths = new[]
        {
            @"Shaders\interpolation\catmull-rom-bilinear.glsl",
            @"Shaders\nearest-neighbor.glsl",
            @"Shaders\interpolation\lanczos2-sharp.glsl",
            @"Shaders\crt\crt-lottes-fast-no-warp-bilinear.glsl",
            @"Shaders\interpolation\bilinear.glsl"
        };

        private static readonly string[] LangCodes = new[] { "auto", "ENU", "DEU", "ESP", "FRA", "ITA" };

        private int S(int px) { return (int)Math.Round(px * dpiScale); }

        public LauncherForm()
        {
            gameDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            ddrawIni = Path.Combine(gameDir, "ddraw.ini");
            uxIni = Path.Combine(gameDir, "roadrash_ux.ini");
            savesDir = Path.Combine(gameDir, "SAVES");

            using (Graphics g = CreateGraphics())
            {
                dpiScale = g.DpiX / 96.0f;
            }
            if (dpiScale < 1.0f) dpiScale = 1.0f;

            fontReg   = new Font("Segoe UI", 9.0f, FontStyle.Regular);
            fontBold  = new Font("Segoe UI", 9.0f, FontStyle.Bold);
            fontSmall = new Font("Segoe UI", 8.0f, FontStyle.Regular);
            fontTitle = new Font("Segoe UI", 13.5f, FontStyle.Bold);

            AutoScaleMode = AutoScaleMode.None;
            Text = "Road Rash (1996) — Launcher & UX Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(744), S(564));
            BackColor = Color.FromArgb(24, 26, 30);
            ForeColor = Color.FromArgb(236, 238, 242);
            Font = fontReg;

            string exePath = Path.Combine(gameDir, "ROADRASH.EXE");
            if (File.Exists(exePath))
            {
                try { Icon = Icon.ExtractAssociatedIcon(exePath); } catch { }
            }

            BuildUI();
            LoadAllSettings();
            UpdateSaveSummary();
        }

        private void BuildUI()
        {
            // Header
            Panel header = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(S(744), S(62)),
                BackColor = Color.FromArgb(16, 18, 22)
            };

            PictureBox pic = new PictureBox
            {
                Location = new Point(S(16), S(14)),
                Size = new Size(S(34), S(34)),
                SizeMode = PictureBoxSizeMode.StretchImage
            };
            if (Icon != null) pic.Image = Icon.ToBitmap();

            Label lblTitle = new Label
            {
                Text = "ROAD RASH (1996)",
                Font = fontTitle,
                ForeColor = Color.FromArgb(255, 198, 66),
                Location = new Point(S(60), S(10)),
                AutoSize = true
            };
            Label lblSub = new Label
            {
                Text = "Original PC Game  •  Windows 11 UX Enhancement Suite (Portable Mode)",
                Font = fontSmall,
                ForeColor = Color.FromArgb(160, 168, 180),
                Location = new Point(S(62), S(36)),
                AutoSize = true
            };
            header.Controls.AddRange(new Control[] { pic, lblTitle, lblSub });
            Controls.Add(header);

            // Top-Left: Display & Scaling
            GroupBox grpDisplay = MakeGroup("Display && Scaling (cnc-ddraw)", 14, 74, 352, 214);
            AddLabel(grpDisplay, "Mode:", 14, 28);
            cbWindowMode = MakeCombo(grpDisplay, 112, 24, 226, new[]
            {
                "Borderless Fullscreen (Best)",
                "Windowed (Resizable)",
                "Exclusive Fullscreen"
            });

            AddLabel(grpDisplay, "Aspect Ratio:", 14, 58);
            cbAspect = MakeCombo(grpDisplay, 112, 54, 226, new[]
            {
                "4:3 Original (Recommended)",
                "Stretch to Full Screen"
            });

            AddLabel(grpDisplay, "Upscaler:", 14, 88);
            cbShader = MakeCombo(grpDisplay, 112, 84, 226, new[]
            {
                "Sharp Smooth (Catmull-Rom)",
                "Crisp Pixels (Nearest Neighbor)",
                "Lanczos Sharp",
                "Classic CRT Scanlines",
                "Soft Bilinear"
            });

            chkVsync = MakeCheck(grpDisplay, "VSync (Tear-Free)", 14, 118, 155);
            chkFps60 = MakeCheck(grpDisplay, "60 FPS Cap (144Hz)", 174, 118, 164);
            chkSingleCpu = MakeCheck(grpDisplay, "Single-Core CPU Lock (Prevents Freezes)", 14, 144, 324);

            grpDisplay.Controls.Add(new Label
            {
                Text = "Hotkeys: Alt+Enter = Fullscreen/Windowed\nPrintScreen = Save screenshot to .\\Screenshots\\",
                Font = fontSmall,
                ForeColor = Color.FromArgb(145, 154, 168),
                Location = new Point(S(14), S(172)),
                Size = new Size(S(324), S(34))
            });
            Controls.Add(grpDisplay);

            // Top-Right: Game Options & Language
            GroupBox grpGame = MakeGroup("Original Game Defaults && Language", 378, 74, 352, 214);
            AddLabel(grpGame, "Race Res:", 14, 28);
            cbRaceRes = MakeCombo(grpGame, 112, 24, 226, new[]
            {
                "640×480 High-Res (Best)",
                "320×240 Classic"
            });

            AddLabel(grpGame, "Cutscenes:", 14, 58);
            cbVideos = MakeCombo(grpGame, 112, 54, 226, new[]
            {
                "Large Fullscreen Videos",
                "Small Matted Videos",
                "Skip Videos (Fast Boot)"
            });

            AddLabel(grpGame, "Language:", 14, 88);
            cbLanguage = MakeCombo(grpGame, 112, 84, 226, new[]
            {
                "Auto (Windows Locale)",
                "English (ENU)",
                "Deutsch (DEU)",
                "Español (ESP)",
                "Français (FRA)",
                "Italiano (ITA)"
            });

            chkHiBikers  = MakeCheck(grpGame, "High-Res Bikers", 14, 118, 155);
            chkHiCars    = MakeCheck(grpGame, "High-Res Cars", 174, 118, 155);
            chkOpponents = MakeCheck(grpGame, "Opponent List", 14, 144, 155);
            chkMiniDash  = MakeCheck(grpGame, "Mini Dashboard", 174, 144, 155);

            grpGame.Controls.Add(new Label
            {
                Text = "Settings stay in HKCU (no Admin needed).\nAsset path && .\\SAVES\\ auto-sync on launch.",
                Font = fontSmall,
                ForeColor = Color.FromArgb(145, 154, 168),
                Location = new Point(S(14), S(172)),
                Size = new Size(S(324), S(34))
            });
            Controls.Add(grpGame);

            // Bottom-Left: Audio
            GroupBox grpAudio = MakeGroup("Audio && In-Race Music", 14, 298, 352, 160);
            AddLabel(grpAudio, "MIDI Synth:", 14, 28);
            cbMidiMode = MakeCombo(grpAudio, 108, 24, 230, new[]
            {
                "Built-in SoundFont (Best)",
                "System MIDI (Vol Fix)",
                "Unmodified Passthrough"
            });

            AddLabel(grpAudio, "SoundFont:", 14, 60);
            cbSoundFont = new ComboBox
            {
                Location = new Point(S(108), S(56)),
                Size = new Size(S(230), S(24)),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = fontReg,
                BackColor = Color.FromArgb(38, 41, 48),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            PopulateSoundFonts();
            grpAudio.Controls.Add(cbSoundFont);

            AddLabel(grpAudio, "Music Gain:", 14, 92);
            numMidiGain = new NumericUpDown
            {
                Location = new Point(S(108), S(88)),
                Size = new Size(S(74), S(24)),
                Minimum = 25,
                Maximum = 250,
                Increment = 5,
                Value = 100,
                Font = fontReg,
                BackColor = Color.FromArgb(38, 41, 48),
                ForeColor = Color.White
            };
            grpAudio.Controls.Add(numMidiGain);
            AddLabel(grpAudio, "%  (independent of SFX)", 188, 92);

            grpAudio.Controls.Add(new Label
            {
                Text = "Fixes the Windows 10/11 bug where MIDI volume\nchanges SFX && menu soundtrack volume.",
                Font = fontSmall,
                ForeColor = Color.FromArgb(145, 154, 168),
                Location = new Point(S(14), S(120)),
                Size = new Size(S(324), S(32))
            });
            Controls.Add(grpAudio);

            // Bottom-Right: Controls
            GroupBox grpInput = MakeGroup("Modern Controls (Gamepad + Keyboard)", 378, 298, 352, 160);
            chkXInput = MakeCheck(grpInput, "Enable Plug-and-Play XInput Gamepad", 14, 24, 324);

            AddLabel(grpInput, "Pad Layout:", 14, 54);
            cbXInputPreset = MakeCombo(grpInput, 104, 50, 138, new[] { "Modern (RT/LT)", "Classic (Stick Y)" });

            AddLabel(grpInput, "DZ:", 252, 54);
            numDeadzone = new NumericUpDown
            {
                Location = new Point(S(280), S(50)),
                Size = new Size(S(56), S(24)),
                Minimum = 5,
                Maximum = 50,
                Value = 22,
                Font = fontReg,
                BackColor = Color.FromArgb(38, 41, 48),
                ForeColor = Color.White
            };
            grpInput.Controls.Add(numDeadzone);

            AddLabel(grpInput, "Keyboard:", 14, 86);
            cbKeyPreset = MakeCombo(grpInput, 104, 82, 234, new[]
            {
                "Keep Current Bindings",
                "Classic 1996 (Enter=Kick, Space=Punch)",
                "Modern Arrows (Z/X/C/Space)",
                "Modern WASD (J/K/L/Space)"
            });
            cbKeyPreset.SelectedIndexChanged += (s, e) => UpdateKeyHint();

            lblKeyHint = new Label
            {
                Font = fontSmall,
                ForeColor = Color.FromArgb(150, 190, 232),
                Location = new Point(S(14), S(114)),
                Size = new Size(S(324), S(38))
            };
            grpInput.Controls.Add(lblKeyHint);
            Controls.Add(grpInput);

            // Footer Utility & Launch Bar
            Button btnSaves = MakeSecBtn("Open SAVES Folder", 14, 472, 148);
            btnSaves.Click += (s, e) =>
            {
                Directory.CreateDirectory(savesDir);
                Process.Start("explorer.exe", savesDir);
            };

            Button btnIpx = MakeSecBtn("LAN / IPX Setup", 170, 472, 128);
            btnIpx.Click += (s, e) =>
            {
                string p = Path.Combine(gameDir, @"UX\tools\ipxconfig.exe");
                if (File.Exists(p)) Process.Start(p);
                else MessageBox.Show("ipxconfig.exe not found in UX\\tools\\", "LAN Setup");
            };

            Button btnDdraw = MakeSecBtn("Advanced Display", 306, 472, 140);
            btnDdraw.Click += (s, e) =>
            {
                SaveAllSettings();
                string p = Path.Combine(gameDir, "cnc-ddraw config.exe");
                if (File.Exists(p))
                {
                    Process pr = Process.Start(p);
                    if (pr != null) { pr.WaitForExit(); LoadAllSettings(); }
                }
            };

            Button btnSave = MakeSecBtn("Save Only", 454, 472, 108);
            btnSave.Click += (s, e) =>
            {
                SaveAllSettings();
                lblStatus.Text = "Settings saved! You can also double-click ROADRASH.EXE directly anytime.";
            };

            Button btnPlay = new Button
            {
                Text = "▶  PLAY ROAD RASH",
                Location = new Point(S(570), S(470)),
                Size = new Size(S(160), S(36)),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(228, 152, 28),
                ForeColor = Color.FromArgb(18, 18, 20),
                Font = new Font("Segoe UI", 9.75f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnPlay.FlatAppearance.BorderSize = 0;
            btnPlay.Click += (s, e) => LaunchGame();

            Controls.AddRange(new Control[] { btnSaves, btnIpx, btnDdraw, btnSave, btnPlay });

            // Status bar
            lblStatus = new Label
            {
                Location = new Point(S(14), S(520)),
                Size = new Size(S(716), S(30)),
                Font = fontSmall,
                ForeColor = Color.FromArgb(160, 168, 180)
            };
            Controls.Add(lblStatus);
            AcceptButton = btnPlay;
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

        private void AddLabel(Control parent, string text, int x, int y)
        {
            parent.Controls.Add(new Label
            {
                Text = text,
                Location = new Point(S(x), S(y)),
                AutoSize = true,
                Font = fontReg,
                ForeColor = Color.FromArgb(210, 214, 222)
            });
        }

        private ComboBox MakeCombo(Control parent, int x, int y, int w, string[] items)
        {
            ComboBox cb = new ComboBox
            {
                Location = new Point(S(x), S(y)),
                Size = new Size(S(w), S(24)),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = fontReg,
                BackColor = Color.FromArgb(38, 41, 48),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            cb.Items.AddRange(items);
            parent.Controls.Add(cb);
            return cb;
        }

        private CheckBox MakeCheck(Control parent, string text, int x, int y, int w)
        {
            CheckBox chk = new CheckBox
            {
                Text = text,
                Location = new Point(S(x), S(y)),
                Size = new Size(S(w), S(22)),
                Font = fontReg,
                ForeColor = Color.FromArgb(224, 228, 236)
            };
            parent.Controls.Add(chk);
            return chk;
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

        private void PopulateSoundFonts()
        {
            cbSoundFont.Items.Clear();
            string sfDir = Path.Combine(gameDir, @"AUDIO\SOUNDFONTS");
            if (Directory.Exists(sfDir))
            {
                foreach (string f in Directory.GetFiles(sfDir, "*.sf2"))
                    cbSoundFont.Items.Add(Path.GetFileName(f));
            }
            if (cbSoundFont.Items.Count == 0)
                cbSoundFont.Items.Add("GeneralUser_GS.sf2");
            cbSoundFont.SelectedIndex = 0;
        }

        private string ReadIni(string file, string sec, string key, string def)
        {
            StringBuilder sb = new StringBuilder(512);
            Native.GetPrivateProfileStringA(sec, key, def, sb, (uint)sb.Capacity, file);
            return sb.ToString().Trim();
        }

        private void LoadAllSettings()
        {
            bool fs = ReadIni(ddrawIni, "ddraw", "fullscreen", "true").Equals("true", StringComparison.OrdinalIgnoreCase);
            bool win = ReadIni(ddrawIni, "ddraw", "windowed", "true").Equals("true", StringComparison.OrdinalIgnoreCase);
            cbWindowMode.SelectedIndex = (fs && win) ? 0 : (win ? 1 : 2);

            bool maintas = ReadIni(ddrawIni, "ddraw", "maintas", "true").Equals("true", StringComparison.OrdinalIgnoreCase);
            cbAspect.SelectedIndex = maintas ? 0 : 1;

            string sh = ReadIni(ddrawIni, "ddraw", "shader", ShaderPaths[0]);
            int shIdx = 0;
            for (int i = 0; i < ShaderPaths.Length; i++)
                if (sh.Equals(ShaderPaths[i], StringComparison.OrdinalIgnoreCase)) shIdx = i;
            cbShader.SelectedIndex = shIdx;

            chkVsync.Checked = ReadIni(ddrawIni, "ddraw", "vsync", "true").Equals("true", StringComparison.OrdinalIgnoreCase);
            chkFps60.Checked = ReadIni(ddrawIni, "ddraw", "maxfps", "60") == "60";
            chkSingleCpu.Checked = ReadIni(ddrawIni, "ddraw", "singlecpu", "true").Equals("true", StringComparison.OrdinalIgnoreCase);

            string mm = ReadIni(uxIni, "Audio", "MidiMode", "soundfont").ToLowerInvariant();
            cbMidiMode.SelectedIndex = (mm == "system") ? 1 : (mm == "passthrough" ? 2 : 0);

            string sf = Path.GetFileName(ReadIni(uxIni, "Audio", "SoundFont", "GeneralUser_GS.sf2"));
            int sfIdx = cbSoundFont.Items.IndexOf(sf);
            if (sfIdx >= 0) cbSoundFont.SelectedIndex = sfIdx;

            int gain;
            if (!int.TryParse(ReadIni(uxIni, "Audio", "MidiGainPercent", "100"), out gain)) gain = 100;
            numMidiGain.Value = Math.Max(25, Math.Min(250, gain));

            chkXInput.Checked = ReadIni(uxIni, "Controller", "EnableXInput", "1") != "0";
            cbXInputPreset.SelectedIndex = ReadIni(uxIni, "Controller", "XInputPreset", "modern")
                .Equals("classic", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            int dz;
            if (!int.TryParse(ReadIni(uxIni, "Controller", "DeadzonePercent", "22"), out dz)) dz = 22;
            numDeadzone.Value = Math.Max(5, Math.Min(50, dz));

            string lang = ReadIni(uxIni, "Language", "Override", "auto");
            int lIdx = 0;
            for (int i = 0; i < LangCodes.Length; i++)
                if (lang.Equals(LangCodes[i], StringComparison.OrdinalIgnoreCase)) lIdx = i;
            cbLanguage.SelectedIndex = lIdx;

            using (RegistryKey rk = Registry.CurrentUser.CreateSubKey(RegSubKey))
            {
                chkHiBikers.Checked = ReadRegByte(rk, "HiResBikers", 1) != 0;
                chkHiCars.Checked = ReadRegByte(rk, "HiResCars", 1) != 0;
                chkOpponents.Checked = ReadRegByte(rk, "OpponentList", 1) != 0;
                chkMiniDash.Checked = ReadRegByte(rk, "MiniDash", 0) == 1;
                cbRaceRes.SelectedIndex = ReadRegByte(rk, "HiRes", 1) != 0 ? 0 : 1;

                int vm = ReadRegDword(rk, "VideoMode", 2);
                cbVideos.SelectedIndex = (vm == 0) ? 2 : (vm == 1 ? 1 : 0);
            }

            cbKeyPreset.SelectedIndex = 0;
            UpdateKeyHint();
        }

        private static byte ReadRegByte(RegistryKey rk, string name, byte def)
        {
            object v = rk.GetValue(name);
            byte[] arr = v as byte[];
            if (arr != null && arr.Length > 0) return arr[0];
            if (v is int) return (byte)(int)v;
            return def;
        }

        private static int ReadRegDword(RegistryKey rk, string name, int def)
        {
            object v = rk.GetValue(name);
            if (v is int) return (int)v;
            byte[] arr = v as byte[];
            if (arr != null && arr.Length >= 4) return BitConverter.ToInt32(arr, 0);
            return def;
        }

        private void UpdateKeyHint()
        {
            switch (cbKeyPreset.SelectedIndex)
            {
                case 1:
                    lblKeyHint.Text = "Arrows=Drive  Space=Punch  Enter=Kick  Ins/Num0=Swing\nN=Nitro  Home/PgUp=Lean  D=Dismount  (Gamepad active too)";
                    break;
                case 2:
                    lblKeyHint.Text = "Arrows=Drive  Z=Swing  X=Kick  C=Backhand\nSpace=Nitro  Q/E=Lean  D=Dismount  (Gamepad active too)";
                    break;
                case 3:
                    lblKeyHint.Text = "W/A/S/D=Drive  J=Swing  K=Kick  L=Backhand\nSpace=Nitro  Q/E=Lean  R=Dismount  (Gamepad active too)";
                    break;
                default:
                    lblKeyHint.Text = "Keeps your current keys && in-game bindings.\nPad: Stick/DPad=Steer, RT/A=Gas, LT/B=Brake, X/Y/LB/RB.";
                    break;
            }
        }

        private void SaveAllSettings()
        {
            string fs = (cbWindowMode.SelectedIndex != 1) ? "true" : "false";
            string win = (cbWindowMode.SelectedIndex != 2) ? "true" : "false";
            Native.WritePrivateProfileStringA("ddraw", "fullscreen", fs, ddrawIni);
            Native.WritePrivateProfileStringA("ddraw", "windowed", win, ddrawIni);
            Native.WritePrivateProfileStringA("ddraw", "maintas", cbAspect.SelectedIndex == 0 ? "true" : "false", ddrawIni);
            Native.WritePrivateProfileStringA("ddraw", "aspect_ratio", cbAspect.SelectedIndex == 0 ? "4:3" : "", ddrawIni);
            Native.WritePrivateProfileStringA("ddraw", "shader", ShaderPaths[cbShader.SelectedIndex], ddrawIni);
            Native.WritePrivateProfileStringA("ddraw", "vsync", chkVsync.Checked ? "true" : "false", ddrawIni);
            Native.WritePrivateProfileStringA("ddraw", "maxfps", chkFps60.Checked ? "60" : "-1", ddrawIni);
            Native.WritePrivateProfileStringA("ddraw", "singlecpu", chkSingleCpu.Checked ? "true" : "false", ddrawIni);
            Native.WritePrivateProfileStringA("RoadRash", "singlecpu", chkSingleCpu.Checked ? "true" : "false", ddrawIni);

            string mm = cbMidiMode.SelectedIndex == 1 ? "system" : (cbMidiMode.SelectedIndex == 2 ? "passthrough" : "soundfont");
            Native.WritePrivateProfileStringA("Audio", "MidiMode", mm, uxIni);
            Native.WritePrivateProfileStringA("Audio", "SoundFont", @"AUDIO\SOUNDFONTS\" + cbSoundFont.SelectedItem, uxIni);
            Native.WritePrivateProfileStringA("Audio", "MidiGainPercent", ((int)numMidiGain.Value).ToString(), uxIni);

            Native.WritePrivateProfileStringA("Controller", "EnableXInput", chkXInput.Checked ? "1" : "0", uxIni);
            Native.WritePrivateProfileStringA("Controller", "XInputPreset", cbXInputPreset.SelectedIndex == 1 ? "classic" : "modern", uxIni);
            Native.WritePrivateProfileStringA("Controller", "DeadzonePercent", ((int)numDeadzone.Value).ToString(), uxIni);

            Native.WritePrivateProfileStringA("Language", "Override", LangCodes[cbLanguage.SelectedIndex], uxIni);

            using (RegistryKey rk = Registry.CurrentUser.CreateSubKey(RegSubKey))
            {
                rk.SetValue("Path", gameDir, RegistryValueKind.String);
                rk.SetValue("HiRes", new byte[] { cbRaceRes.SelectedIndex == 0 ? (byte)1 : (byte)0 }, RegistryValueKind.Binary);
                rk.SetValue("Inset", new byte[] { 0 }, RegistryValueKind.Binary);
                rk.SetValue("HiResBikers", new byte[] { chkHiBikers.Checked ? (byte)1 : (byte)0 }, RegistryValueKind.Binary);
                rk.SetValue("HiResCars", new byte[] { chkHiCars.Checked ? (byte)1 : (byte)0 }, RegistryValueKind.Binary);
                rk.SetValue("OpponentList", new byte[] { chkOpponents.Checked ? (byte)1 : (byte)0 }, RegistryValueKind.Binary);
                rk.SetValue("MiniDash", new byte[] { chkMiniDash.Checked ? (byte)1 : (byte)0 }, RegistryValueKind.Binary);
                rk.SetValue("CheckDialup", new byte[] { 0 }, RegistryValueKind.Binary);

                int vm = cbVideos.SelectedIndex == 2 ? 0 : (cbVideos.SelectedIndex == 1 ? 1 : 2);
                rk.SetValue("VideoMode", vm, RegistryValueKind.DWord);

                if (cbKeyPreset.SelectedIndex > 0)
                {
                    byte[] joyCodes = { 0x25, 0x27, 0x28, 0x2A, 0x04, 0x01, 0x02, 0x03, 0x05, 0x26, 0x29 };
                    byte[] keyCodes;
                    if (cbKeyPreset.SelectedIndex == 1)
                        keyCodes = new byte[] { 0x94, 0x96, 0x93, 0x84, 0x6E, 0x85, 0x0D, 0x20, 0x64, 0x95, 0x81 };
                    else if (cbKeyPreset.SelectedIndex == 2)
                        keyCodes = new byte[] { 0x94, 0x96, 0x93, 0x71, 0x20, 0x7A, 0x78, 0x63, 0x64, 0x95, 0x65 };
                    else
                        keyCodes = new byte[] { 0x77, 0x73, 0x61, 0x71, 0x20, 0x6A, 0x6B, 0x6C, 0x72, 0x64, 0x65 };

                    byte[] ctrls = new byte[22];
                    for (int i = 0; i < 11; i++)
                    {
                        ctrls[i * 2] = joyCodes[i];
                        ctrls[i * 2 + 1] = keyCodes[i];
                    }
                    rk.SetValue("Controls", ctrls, RegistryValueKind.Binary);
                }
            }
        }

        private void UpdateSaveSummary()
        {
            int saves = Directory.Exists(savesDir) ? Directory.GetFiles(savesDir, "*.rrs").Length : 0;
            string bakDir = Path.Combine(savesDir, "_backups");
            int baks = Directory.Exists(bakDir) ? Directory.GetFiles(bakDir, "*.bak*").Length : 0;
            lblStatus.Text = string.Format("Folder: {0}   |   Saves: {1} (.RRS)   |   Auto-Backups: {2}", gameDir, saves, baks);
        }

        private void LaunchGame()
        {
            SaveAllSettings();
            Directory.CreateDirectory(savesDir);
            string exePath = Path.Combine(gameDir, "ROADRASH.EXE");
            if (!File.Exists(exePath))
            {
                MessageBox.Show("ROADRASH.EXE was not found in:\n" + gameDir, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = gameDir,
                UseShellExecute = true
            };
            Process.Start(psi);
            Close();
        }

        [STAThread]
        static void Main()
        {
            try { Native.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new LauncherForm());
        }
    }
}
