using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ZebMaxNinjaRgbStudio
{
    static class Win32
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_NOREPEAT = 0x4000;
        public const int WM_HOTKEY = 0x0312;

        public static string GetForegroundProcessName()
        {
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return "";
                uint pid = 0;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0) return "";
                using (Process p = Process.GetProcessById((int)pid))
                {
                    return p.ProcessName ?? "";
                }
            }
            catch
            {
                return "";
            }
        }

        public static double GetIdleSeconds()
        {
            LASTINPUTINFO info = new LASTINPUTINFO();
            info.cbSize = (uint)Marshal.SizeOf(info);
            if (!GetLastInputInfo(ref info)) return 0;
            uint elapsedMs = unchecked((uint)Environment.TickCount - info.dwTime);
            return elapsedMs / 1000.0;
        }
    }

    static class HidNative
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [DllImport("hid.dll")]
        public static extern void HidD_GetHidGuid(out Guid guid);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_SetFeature(IntPtr handle, byte[] buffer, int length);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetFeature(IntPtr handle, byte[] buffer, int length);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetPreparsedData(IntPtr handle, out IntPtr preparsed);

        [DllImport("hid.dll")]
        public static extern bool HidD_FreePreparsedData(IntPtr preparsed);

        [DllImport("hid.dll")]
        public static extern int HidP_GetCaps(IntPtr preparsed, out HIDP_CAPS caps);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, string enumerator, IntPtr hwndParent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr detailData, uint detailSize, out uint requiredSize, IntPtr deviceInfoData);

        [DllImport("setupapi.dll")]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll")]
        public static extern bool CloseHandle(IntPtr handle);

        // Matches wired 3151:4010 first, then any other VID_3151 (e.g. 2.4 GHz dongle)
        // exposing UsagePage=0xFFFF, Usage=0x0002, FeatureReportByteLength>=65.
        public static string FindKeyboardConfigPath(out string vidPidOut, out bool isWirelessOut)
        {
            vidPidOut = "3151:4010";
            isWirelessOut = false;
            Guid hidGuid;
            HidD_GetHidGuid(out hidGuid);
            IntPtr set = SetupDiGetClassDevs(ref hidGuid, null, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) return null;
            string fallbackPath = null;
            string fallbackVidPid = null;
            try
            {
                var data = new SP_DEVICE_INTERFACE_DATA();
                data.cbSize = Marshal.SizeOf(data);
                for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref data); i++)
                {
                    uint req = 0;
                    SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    if (req == 0) continue;
                    IntPtr buf = Marshal.AllocHGlobal((int)req);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (SetupDiGetDeviceInterfaceDetail(set, ref data, buf, req, out req, IntPtr.Zero))
                        {
                            string path = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
                            string upper = path.ToUpperInvariant();
                            if (!upper.Contains("VID_3151&PID_")) continue;

                            IntPtr probe = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                            if (probe == new IntPtr(-1)) continue;
                            try
                            {
                                IntPtr pp;
                                if (HidD_GetPreparsedData(probe, out pp))
                                {
                                    try
                                    {
                                        HIDP_CAPS caps;
                                        if (HidP_GetCaps(pp, out caps) == 0x00110000 &&
                                            caps.UsagePage == 0xFFFF &&
                                            caps.Usage == 0x0002 &&
                                            caps.FeatureReportByteLength >= 65)
                                        {
                                            int pIdx = upper.IndexOf("PID_");
                                            string pid = (pIdx >= 0 && pIdx + 8 <= upper.Length) ? upper.Substring(pIdx + 4, 4) : "????";
                                            string vp = "3151:" + pid;
                                            if (upper.Contains("PID_4010"))
                                            {
                                                vidPidOut = vp;
                                                isWirelessOut = false;
                                                return path;
                                            }
                                            if (fallbackPath == null)
                                            {
                                                fallbackPath = path;
                                                fallbackVidPid = vp;
                                            }
                                        }
                                    }
                                    finally { HidD_FreePreparsedData(pp); }
                                }
                            }
                            finally { CloseHandle(probe); }
                        }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }

            if (fallbackPath != null)
            {
                vidPidOut = fallbackVidPid;
                isWirelessOut = true;
            }
            return fallbackPath;
        }
    }

    sealed class LedPreset
    {
        public string name;
        public int mode;
        public int speed; // host 0..4
        public int brightness; // 0..4
        public int flag; // 0..8
        public int variant; // 0..3
        public string hex;
    }

    sealed class KeyboardController
    {
        private readonly object _lock = new object();
        private DateTime _lastUserPicUploadUtc = DateTime.MinValue;
        private DateTime _lastLedWriteUtc = DateTime.MinValue;
        private DateTime _lastHandleCloseUtc = DateTime.MinValue;
        private const int REPORT_LEN = 65;

        // Verified original state captured before any modifications:
        // Mode 11 (0x0B), Wire Speed 4, Brightness 1, Option 0x08, RGB #FFFFFF
        public static readonly Dictionary<string, object> OriginalPreset = new Dictionary<string, object>
        {
            { "mode", 11 },
            { "speed", 0 },
            { "wireSpeed", 4 },
            { "brightness", 1 },
            { "option", 8 },
            { "r", 255 },
            { "g", 255 },
            { "b", 255 }
        };

        public static readonly List<LedPreset> BuiltinThemes = new List<LedPreset>
        {
            new LedPreset { name = "Cyberpunk Cyan", mode = 1, speed = 2, brightness = 4, flag = 7, variant = 0, hex = "#00FFFF" },
            new LedPreset { name = "Vaporwave", mode = 4, speed = 2, brightness = 4, flag = 7, variant = 0, hex = "#FF2A9D" },
            new LedPreset { name = "Fireworks Show", mode = 24, speed = 3, brightness = 4, flag = 8, variant = 0, hex = "#FFAA00" },
            new LedPreset { name = "Meteor Shower", mode = 18, speed = 3, brightness = 4, flag = 7, variant = 0, hex = "#60A5FA" },
            new LedPreset { name = "Emerald Matrix", mode = 17, speed = 3, brightness = 4, flag = 7, variant = 0, hex = "#00FF66" },
            new LedPreset { name = "Molten Amber", mode = 2, speed = 1, brightness = 4, flag = 7, variant = 0, hex = "#FF5500" },
            new LedPreset { name = "Arctic Studio", mode = 1, speed = 1, brightness = 3, flag = 7, variant = 0, hex = "#CFE8FF" },
            new LedPreset { name = "Blood Moon", mode = 2, speed = 1, brightness = 4, flag = 7, variant = 0, hex = "#FF1133" },
            new LedPreset { name = "Ultraviolet", mode = 15, speed = 2, brightness = 4, flag = 7, variant = 0, hex = "#A855F7" },
            new LedPreset { name = "Royal Gold", mode = 1, speed = 1, brightness = 4, flag = 7, variant = 0, hex = "#FFB700" },
            new LedPreset { name = "Prism Wave", mode = 16, speed = 3, brightness = 4, flag = 8, variant = 0, hex = "#00E5FF" },
            new LedPreset { name = "Stealth Desk", mode = 1, speed = 0, brightness = 1, flag = 7, variant = 0, hex = "#FF9E44" }
        };

        public static void ParseHex(string hex, out int r, out int g, out int b)
        {
            r = 0; g = 255; b = 255;
            if (string.IsNullOrEmpty(hex)) return;
            string clean = hex.Trim().TrimStart('#');
            if (clean.Length != 6) return;
            try
            {
                r = Convert.ToInt32(clean.Substring(0, 2), 16);
                g = Convert.ToInt32(clean.Substring(2, 2), 16);
                b = Convert.ToInt32(clean.Substring(4, 2), 16);
            }
            catch { }
        }

        private static byte ChecksumBit7(byte[] tx)
        {
            int sum = 0;
            for (int i = 1; i <= 7; i++) sum += tx[i];
            return (byte)(0xFF - (sum & 0xFF));
        }

        private static byte ChecksumBit8(byte[] tx)
        {
            int sum = 0;
            for (int i = 1; i <= 8; i++) sum += tx[i];
            return (byte)(0xFF - (sum & 0xFF));
        }

        private static string ToHex(byte[] buf, int offset, int count)
        {
            var sb = new StringBuilder(count * 3);
            for (int i = 0; i < count; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.AppendFormat("{0:X2}", buf[offset + i]);
            }
            return sb.ToString();
        }

        private IntPtr OpenDevice(out string path, out string vidPid, out bool isWireless, out int error)
        {
            // Give yc500 USB control endpoint a brief breather between back-to-back open/close cycles
            double sinceClose = (DateTime.UtcNow - _lastHandleCloseUtc).TotalMilliseconds;
            if (_lastHandleCloseUtc != DateTime.MinValue && sinceClose >= 0 && sinceClose < 45)
            {
                Thread.Sleep((int)(45 - sinceClose));
            }
            error = 0;
            path = HidNative.FindKeyboardConfigPath(out vidPid, out isWireless);
            if (path == null)
            {
                error = -1;
                return new IntPtr(-1);
            }
            IntPtr h = HidNative.CreateFile(path, 0xC0000000u, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h == new IntPtr(-1))
            {
                error = Marshal.GetLastWin32Error();
            }
            return h;
        }

        private void CloseDevice(IntPtr h)
        {
            HidNative.CloseHandle(h);
            _lastHandleCloseUtc = DateTime.UtcNow;
        }

        private byte[] Transact(IntPtr h, byte[] tx, int delayMs, out bool setOk, out bool getOk, out int err)
        {
            err = 0;
            setOk = HidNative.HidD_SetFeature(h, tx, REPORT_LEN);
            if (!setOk) err = Marshal.GetLastWin32Error();
            if (delayMs > 0) Thread.Sleep(delayMs);
            byte[] rx = new byte[REPORT_LEN];
            rx[0] = 0x00;
            getOk = HidNative.HidD_GetFeature(h, rx, REPORT_LEN);
            if (!getOk && err == 0) err = Marshal.GetLastWin32Error();
            return rx;
        }

        private byte[] SendGet(IntPtr h, byte cmd, byte arg1, byte arg2, int delayMs, out bool ok)
        {
            byte[] tx = new byte[REPORT_LEN];
            tx[0] = 0x00;
            tx[1] = cmd;
            tx[2] = arg1;
            tx[3] = arg2;
            tx[8] = ChecksumBit7(tx);
            bool setOk, getOk;
            int err;
            byte[] rx = Transact(h, tx, delayMs, out setOk, out getOk, out err);
            ok = setOk && getOk;
            return rx;
        }

        // Retries echo-bearing GET opcodes until rx[1] == cmd so stale/zeroed yc500 frames never leak to the UI.
        private byte[] SendGetEcho(IntPtr h, byte cmd, int baseDelayMs, out bool ok)
        {
            byte[] last = new byte[REPORT_LEN];
            ok = false;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                int wait = baseDelayMs + attempt * 35;
                bool tOk;
                byte[] rx = SendGet(h, cmd, 0, 0, wait, out tOk);
                last = rx;
                if (tOk && rx[1] == cmd)
                {
                    ok = true;
                    return rx;
                }
                Thread.Sleep(40);
            }
            return last;
        }

        private Dictionary<string, object> ParseLedResponse(byte[] rx, byte expectedCmd)
        {
            if (rx == null || rx.Length < 10 || rx[1] != expectedCmd) return null;
            int wireSpeed = rx[3];
            int hostSpeed = Math.Max(0, Math.Min(4, 4 - wireSpeed));
            return new Dictionary<string, object>
            {
                { "mode", (int)rx[2] },
                { "wireSpeed", wireSpeed },
                { "speed", hostSpeed },
                { "brightness", (int)rx[4] },
                { "option", (int)rx[5] },
                { "variant", (rx[5] >> 4) & 0x0F },
                { "flag", rx[5] & 0x0F },
                { "r", (int)rx[6] },
                { "g", (int)rx[7] },
                { "b", (int)rx[8] },
                { "hex", string.Format("#{0:X2}{1:X2}{2:X2}", rx[6], rx[7], rx[8]) },
                { "raw", ToHex(rx, 1, 10) }
            };
        }

        public Dictionary<string, object> GetStatus()
        {
            lock (_lock)
            {
                string path, vidPid;
                bool isWireless;
                int err;
                IntPtr h = OpenDevice(out path, out vidPid, out isWireless, out err);
                if (h == new IntPtr(-1))
                {
                    return new Dictionary<string, object>
                    {
                        { "connected", false },
                        { "error", err == -1
                            ? "ZEB-MAX NINJA 200 (VID_3151) not detected. Connect via USB-C cable (or 2.4 GHz dongle if supported)."
                            : "Could not open HID interface (Win32 error " + err + "). Close any conflicting RGB app." },
                        { "vidPid", vidPid },
                        { "original", OriginalPreset }
                    };
                }
                try
                {
                    bool okVer, okRev, okLed, okSled, okProf;
                    byte[] rVer = SendGetEcho(h, 0x8F, 70, out okVer);
                    byte[] rRev = SendGetEcho(h, 0x80, 70, out okRev);
                    byte[] rLed = SendGetEcho(h, 0x87, 70, out okLed);
                    byte[] rSled = SendGetEcho(h, 0x88, 70, out okSled);
                    byte[] rProf = SendGetEcho(h, 0x85, 70, out okProf);

                    string devId = okVer && rVer[1] == 0x8F
                        ? string.Format("0x{0:X2}{1:X2} ({2})", rVer[3], rVer[2], (rVer[3] << 8) | rVer[2])
                        : "unknown";
                    string fw = okRev && rRev[1] == 0x80
                        ? string.Format("{0:X2}.{1:X2}", rRev[2], rRev[3])
                        : "unknown";

                    int cooldownSec = 0;
                    double elapsed = (DateTime.UtcNow - _lastUserPicUploadUtc).TotalSeconds;
                    if (_lastUserPicUploadUtc != DateTime.MinValue && elapsed < 10.0)
                    {
                        cooldownSec = (int)Math.Ceiling(10.0 - elapsed);
                    }

                    return new Dictionary<string, object>
                    {
                        { "connected", true },
                        { "vidPid", vidPid },
                        { "transport", isWireless ? "2.4 GHz Receiver" : "USB-C Wired" },
                        { "family", "yc500" },
                        { "interface", "MI_02 (0xFFFF:0x0002)" },
                        { "path", path },
                        { "deviceId", devId },
                        { "firmware", fw },
                        { "profile", okProf && rProf[1] == 0x85 ? (int)rProf[2] : -1 },
                        { "led", ParseLedResponse(rLed, 0x87) },
                        { "sled", ParseLedResponse(rSled, 0x88) },
                        { "rawVer", ToHex(rVer, 1, 10) },
                        { "rawRev", ToHex(rRev, 1, 10) },
                        { "rawLed", ToHex(rLed, 1, 10) },
                        { "rawSled", ToHex(rSled, 1, 10) },
                        { "userPicCooldownSec", cooldownSec },
                        { "original", OriginalPreset }
                    };
                }
                finally { CloseDevice(h); }
            }
        }

        // yc500 Hardware Tweaks (read-only confirmed on FW 05.05):
        //   0x85 / 0x05 Profile
        //   0x86 / 0x06 KbOptions [op, 0, flags, fnMatrix, powerSave]
        //   0x91 / 0x11 Debounce [op, 0, ms (1..10)]
        //   0x92 / 0x12 SleepTimers (GET reply[1..8], SET payload[8..15] u16 LE x4)
        //   0x97 / 0x17 AutoOS [op, 0|1]
        public Dictionary<string, object> GetHardwareSettings()
        {
            lock (_lock)
            {
                string path, vidPid;
                bool isWireless;
                int err;
                IntPtr h = OpenDevice(out path, out vidPid, out isWireless, out err);
                if (h == new IntPtr(-1))
                {
                    return new Dictionary<string, object>
                    {
                        { "ok", false },
                        { "error", "Keyboard not connected." }
                    };
                }
                try
                {
                    bool okDeb, okSlp, okOpt, okOs, okProf;
                    byte[] rProf = SendGetEcho(h, 0x85, 70, out okProf);
                    byte[] rOpt = SendGetEcho(h, 0x86, 70, out okOpt);
                    byte[] rDeb = SendGetEcho(h, 0x91, 70, out okDeb);
                    byte[] rSlp = SendGetEcho(h, 0x92, 70, out okSlp);
                    byte[] rOs = SendGetEcho(h, 0x97, 70, out okOs);

                    int flags = (okOpt && rOpt[1] == 0x86) ? rOpt[3] : 0;
                    int fnMatrix = (okOpt && rOpt[1] == 0x86) ? rOpt[4] : 0;
                    int powerSave = (okOpt && rOpt[1] == 0x86) ? rOpt[5] : 0;

                    int debounce = (okDeb && rDeb[1] == 0x91) ? rDeb[3] : 1;
                    int sleepBt = 120, sleep24 = 120, deepBt = 1800, deep24 = 1800;
                    if (okSlp && rSlp[1] == 0x92)
                    {
                        sleepBt = rSlp[2] | (rSlp[3] << 8);
                        sleep24 = rSlp[4] | (rSlp[5] << 8);
                        deepBt = rSlp[6] | (rSlp[7] << 8);
                        deep24 = rSlp[8] | (rSlp[9] << 8);
                    }
                    bool autoOs = (okOs && rOs[1] == 0x97) && (rOs[2] == 1);
                    int profile = (okProf && rProf[1] == 0x85) ? rProf[2] : 0;

                    return new Dictionary<string, object>
                    {
                        { "ok", true },
                        { "family", "yc500" },
                        { "profile", profile },
                        { "debounceMs", debounce },
                        { "sleepBtSec", sleepBt },
                        { "sleep24gSec", sleep24 },
                        { "deepBtSec", deepBt },
                        { "deep24gSec", deep24 },
                        { "autoOs", autoOs },
                        { "winLock", (flags & 1) != 0 },
                        { "macMode", (flags & 2) != 0 },
                        { "wasdSwap", (flags & 8) != 0 },
                        { "ledOff", (flags & 16) != 0 },
                        { "sideLedOff", (flags & 32) != 0 },
                        { "rawFlags", flags },
                        { "fnMatrix", fnMatrix },
                        { "powerSave", powerSave },
                        { "rawDeb", ToHex(rDeb, 1, 10) },
                        { "rawSleep", ToHex(rSlp, 1, 12) },
                        { "rawOpt", ToHex(rOpt, 1, 10) },
                        { "rawOs", ToHex(rOs, 1, 10) }
                    };
                }
                finally { CloseDevice(h); }
            }
        }

        public Dictionary<string, object> SetDebounce(int ms)
        {
            lock (_lock)
            {
                ms = Math.Max(1, Math.Min(10, ms));
                string path, vidPid; bool isWireless; int err;
                IntPtr h = OpenDevice(out path, out vidPid, out isWireless, out err);
                if (h == new IntPtr(-1)) return new Dictionary<string, object> { { "ok", false }, { "error", "Keyboard not connected." } };
                try
                {
                    byte[] tx = new byte[REPORT_LEN];
                    tx[0] = 0x00;
                    tx[1] = 0x11; // yc500 SET_DEBOUNCE
                    tx[2] = 0x00;
                    tx[3] = (byte)ms;
                    tx[8] = ChecksumBit7(tx);
                    bool ok = HidNative.HidD_SetFeature(h, tx, REPORT_LEN);
                    Thread.Sleep(70);
                    bool gOk;
                    byte[] rx = SendGet(h, 0x91, 0, 0, 50, out gOk);
                    return new Dictionary<string, object>
                    {
                        { "ok", ok },
                        { "debounceMs", (gOk && rx[1] == 0x91) ? (int)rx[3] : ms },
                        { "rx", ToHex(rx, 1, 10) }
                    };
                }
                finally { CloseDevice(h); }
            }
        }

        public Dictionary<string, object> SetSleepTimers(int sleepBt, int sleep24, int deepBt, int deep24)
        {
            lock (_lock)
            {
                sleepBt = Math.Max(0, Math.Min(65535, sleepBt));
                sleep24 = Math.Max(0, Math.Min(65535, sleep24));
                deepBt = Math.Max(0, Math.Min(65535, deepBt));
                deep24 = Math.Max(0, Math.Min(65535, deep24));
                string path, vidPid; bool isWireless; int err;
                IntPtr h = OpenDevice(out path, out vidPid, out isWireless, out err);
                if (h == new IntPtr(-1)) return new Dictionary<string, object> { { "ok", false }, { "error", "Keyboard not connected." } };
                try
                {
                    byte[] tx = new byte[REPORT_LEN];
                    tx[0] = 0x00;
                    tx[1] = 0x12; // yc500 SET_SLEEPTIME
                    tx[8] = ChecksumBit7(tx);
                    // payload[8..15] => tx[9..16]
                    tx[9]  = (byte)(sleepBt & 0xFF);
                    tx[10] = (byte)((sleepBt >> 8) & 0xFF);
                    tx[11] = (byte)(sleep24 & 0xFF);
                    tx[12] = (byte)((sleep24 >> 8) & 0xFF);
                    tx[13] = (byte)(deepBt & 0xFF);
                    tx[14] = (byte)((deepBt >> 8) & 0xFF);
                    tx[15] = (byte)(deep24 & 0xFF);
                    tx[16] = (byte)((deep24 >> 8) & 0xFF);
                    bool ok = HidNative.HidD_SetFeature(h, tx, REPORT_LEN);
                    Thread.Sleep(80);
                    bool gOk;
                    byte[] rx = SendGet(h, 0x92, 0, 0, 50, out gOk);
                    return new Dictionary<string, object>
                    {
                        { "ok", ok },
                        { "sleepBtSec", (gOk && rx[1] == 0x92) ? (rx[2] | (rx[3] << 8)) : sleepBt },
                        { "sleep24gSec", (gOk && rx[1] == 0x92) ? (rx[4] | (rx[5] << 8)) : sleep24 },
                        { "deepBtSec", (gOk && rx[1] == 0x92) ? (rx[6] | (rx[7] << 8)) : deepBt },
                        { "deep24gSec", (gOk && rx[1] == 0x92) ? (rx[8] | (rx[9] << 8)) : deep24 },
                        { "rx", ToHex(rx, 1, 12) }
                    };
                }
                finally { CloseDevice(h); }
            }
        }

        // Read-modify-write preserving unmodelled bits and NEVER setting bit 7 (128 = keyboard lock).
        public Dictionary<string, object> SetKbOptions(bool? winLock, bool? wasdSwap, bool? ledOff, bool? sideLedOff)
        {
            lock (_lock)
            {
                string path, vidPid; bool isWireless; int err;
                IntPtr h = OpenDevice(out path, out vidPid, out isWireless, out err);
                if (h == new IntPtr(-1)) return new Dictionary<string, object> { { "ok", false }, { "error", "Keyboard not connected." } };
                try
                {
                    bool gOk;
                    byte[] cur = SendGet(h, 0x86, 0, 0, 45, out gOk);
                    int flags = (gOk && cur[1] == 0x86) ? cur[3] : 0;
                    int fnMatrix = (gOk && cur[1] == 0x86) ? cur[4] : 0;
                    int powerSave = (gOk && cur[1] == 0x86) ? cur[5] : 0;

                    if (winLock.HasValue) flags = winLock.Value ? (flags | 1) : (flags & ~1);
                    if (wasdSwap.HasValue) flags = wasdSwap.Value ? (flags | 8) : (flags & ~8);
                    if (ledOff.HasValue) flags = ledOff.Value ? (flags | 16) : (flags & ~16);
                    if (sideLedOff.HasValue) flags = sideLedOff.Value ? (flags | 32) : (flags & ~32);
                    flags &= ~128; // Safety: never lock the keyboard

                    byte[] tx = new byte[REPORT_LEN];
                    tx[0] = 0x00;
                    tx[1] = 0x06; // yc500 SET_KBOPTION
                    tx[2] = 0x00;
                    tx[3] = (byte)flags;
                    tx[4] = (byte)fnMatrix;
                    tx[5] = (byte)powerSave;
                    tx[8] = ChecksumBit7(tx);
                    bool ok = HidNative.HidD_SetFeature(h, tx, REPORT_LEN);
                    Thread.Sleep(70);
                    byte[] rx = SendGet(h, 0x86, 0, 0, 50, out gOk);
                    int nf = (gOk && rx[1] == 0x86) ? rx[3] : flags;
                    return new Dictionary<string, object>
                    {
                        { "ok", ok },
                        { "winLock", (nf & 1) != 0 },
                        { "macMode", (nf & 2) != 0 },
                        { "wasdSwap", (nf & 8) != 0 },
                        { "ledOff", (nf & 16) != 0 },
                        { "sideLedOff", (nf & 32) != 0 },
                        { "rawFlags", nf },
                        { "rx", ToHex(rx, 1, 10) }
                    };
                }
                finally { CloseDevice(h); }
            }
        }

        public Dictionary<string, object> SetAutoOs(bool enabled)
        {
            lock (_lock)
            {
                string path, vidPid; bool isWireless; int err;
                IntPtr h = OpenDevice(out path, out vidPid, out isWireless, out err);
                if (h == new IntPtr(-1)) return new Dictionary<string, object> { { "ok", false }, { "error", "Keyboard not connected." } };
                try
                {
                    byte[] tx = new byte[REPORT_LEN];
                    tx[0] = 0x00;
                    tx[1] = 0x17; // yc500 SET_AUTO_OS
                    tx[2] = (byte)(enabled ? 1 : 0);
                    tx[8] = ChecksumBit7(tx);
                    bool ok = HidNative.HidD_SetFeature(h, tx, REPORT_LEN);
                    Thread.Sleep(70);
                    bool gOk;
                    byte[] rx = SendGet(h, 0x97, 0, 0, 50, out gOk);
                    return new Dictionary<string, object>
                    {
                        { "ok", ok },
                        { "autoOs", (gOk && rx[1] == 0x97) && (rx[2] == 1) },
                        { "rx", ToHex(rx, 1, 10) }
                    };
                }
                finally { CloseDevice(h); }
            }
        }

        public Dictionary<string, object> ReadKeyMatrix(int profile)
        {
            lock (_lock)
            {
                profile = Math.Max(0, Math.Min(3, profile));
                string path, vidPid; bool isWireless; int err;
                IntPtr h = OpenDevice(out path, out vidPid, out isWireless, out err);
                if (h == new IntPtr(-1)) return new Dictionary<string, object> { { "ok", false }, { "error", "Keyboard not connected." } };
                try
                {
                    var slots = new List<Dictionary<string, object>>();
                    for (byte p = 0; p < 8; p++)
                    {
                        bool ok;
                        byte[] rx = SendGet(h, 0x89, (byte)profile, p, 40, out ok);
                        for (int k = 0; k < 16; k++)
                        {
                            int o = 1 + k * 4;
                            int slot = p * 16 + k;
                            if (rx[o] != 0 || rx[o + 1] != 0 || rx[o + 2] != 0 || rx[o + 3] != 0)
                            {
                                slots.Add(new Dictionary<string, object>
                                {
                                    { "slot", slot },
                                    { "col", slot / 6 },
                                    { "row", slot % 6 },
                                    { "bytes", string.Format("{0:X2} {1:X2} {2:X2} {3:X2}", rx[o], rx[o + 1], rx[o + 2], rx[o + 3]) }
                                });
                            }
                        }
                    }
                    return new Dictionary<string, object>
                    {
                        { "ok", true },
                        { "profile", profile },
                        { "count", slots.Count },
                        { "slots", slots }
                    };
                }
                finally { CloseDevice(h); }
            }
        }

        public Dictionary<string, object> SetZone(byte setCmd, byte getCmd, int mode, int wireSpeed, int brightness, int option, int r, int g, int b)
        {
            lock (_lock)
            {
                mode = Math.Max(0, Math.Min(25, mode));
                wireSpeed = Math.Max(0, Math.Min(4, wireSpeed));
                brightness = Math.Max(0, Math.Min(4, brightness));
                option = Math.Max(0, Math.Min(255, option));
                r = Math.Max(0, Math.Min(255, r));
                g = Math.Max(0, Math.Min(255, g));
                b = Math.Max(0, Math.Min(255, b));

                double msSinceLast = (DateTime.UtcNow - _lastLedWriteUtc).TotalMilliseconds;
                if (msSinceLast >= 0 && msSinceLast < 120)
                {
                    Thread.Sleep((int)(120 - msSinceLast));
                }

                string path, vidPid;
                bool isWireless;
                int err;
                IntPtr h = OpenDevice(out path, out vidPid, out isWireless, out err);
                if (h == new IntPtr(-1))
                {
                    return new Dictionary<string, object>
                    {
                        { "ok", false },
                        { "error", "Keyboard not connected in wired USB-C mode (VID_3151 MI_02)." }
                    };
                }
                try
                {
                    byte[] tx = new byte[REPORT_LEN];
                    tx[0] = 0x00;
                    tx[1] = setCmd;
                    tx[2] = (byte)mode;
                    tx[3] = (byte)wireSpeed;
                    tx[4] = (byte)brightness;
                    tx[5] = (byte)option;
                    tx[6] = (byte)r;
                    tx[7] = (byte)g;
                    tx[8] = (byte)b;
                    tx[9] = ChecksumBit8(tx);

                    bool setOk = HidNative.HidD_SetFeature(h, tx, REPORT_LEN);
                    int setErr = setOk ? 0 : Marshal.GetLastWin32Error();
                    _lastLedWriteUtc = DateTime.UtcNow;
                    Thread.Sleep(140);

                    bool getOk;
                    byte[] rx = SendGetEcho(h, getCmd, 80, out getOk);
                    var parsed = ParseLedResponse(rx, getCmd);

                    return new Dictionary<string, object>
                    {
                        { "ok", setOk },
                        { "error", setOk ? null : ("HidD_SetFeature failed (Win32 error " + setErr + ")") },
                        { "tx", ToHex(tx, 1, 10) },
                        { "rx", ToHex(rx, 1, 10) },
                        { "state", parsed }
                    };
                }
                finally { CloseDevice(h); }
            }
        }

        public Dictionary<string, object> ApplyPreset(LedPreset preset)
        {
            int r, g, b;
            ParseHex(preset.hex, out r, out g, out b);
            int opt = ((preset.variant & 0x0F) << 4) | (preset.flag & 0x0F);
            int wireSpeed = 4 - Math.Max(0, Math.Min(4, preset.speed));
            return SetZone(0x07, 0x87, preset.mode, wireSpeed, preset.brightness, opt, r, g, b);
        }

        public Dictionary<string, object> ReadUserPic()
        {
            lock (_lock)
            {
                string path, vidPid; bool isWireless; int err;
                IntPtr h = OpenDevice(out path, out vidPid, out isWireless, out err);
                if (h == new IntPtr(-1))
                {
                    return new Dictionary<string, object> { { "ok", false }, { "error", "Keyboard not connected." } };
                }
                try
                {
                    var pages = new List<string>();
                    var nonZero = new List<Dictionary<string, object>>();
                    // yc500 read: [0x8C, 0, page], 6 raw 64-byte pages (0..5)
                    for (byte p = 0; p < 6; p++)
                    {
                        bool ok;
                        byte[] rx = SendGet(h, 0x8C, 0x00, p, 50, out ok);
                        pages.Add(ToHex(rx, 1, 64));
                        for (int i = 1; i < 65; i++)
                        {
                            if (rx[i] != 0)
                            {
                                nonZero.Add(new Dictionary<string, object>
                                {
                                    { "page", (int)p },
                                    { "offset", i - 1 },
                                    { "value", string.Format("{0:X2}", rx[i]) }
                                });
                            }
                        }
                    }
                    return new Dictionary<string, object>
                    {
                        { "ok", true },
                        { "family", "yc500" },
                        { "pages", pages },
                        { "nonZero", nonZero }
                    };
                }
                finally { CloseDevice(h); }
            }
        }

        // Uploads 384 bytes (128 slots x 3 RGB) using the VERIFIED yc500 SET_USERPIC (0x0C) format:
        //   payload[0] = 0x0C
        //   payload[1] = 0x00
        //   payload[2] = lenLo (0x80 for 384)
        //   payload[3] = lenHi (0x01 for 384)
        //   payload[4] = page (0..6)
        //   payload[5] = 0x00
        //   payload[6] = 0x00
        //   payload[7] = Bit7 checksum
        //   payload[8..] = 56 bytes per page (48 on final page 6)
        public Dictionary<string, object> UploadUserPic(int[] rgbBytes, int brightness, bool switchToMode13)
        {
            lock (_lock)
            {
                brightness = Math.Max(0, Math.Min(4, brightness));
                if (rgbBytes == null || rgbBytes.Length < 378)
                {
                    return new Dictionary<string, object>
                    {
                        { "ok", false },
                        { "error", "Expected at least 378 RGB bytes (126-128 matrix slots x 3 channels)." }
                    };
                }

                double since = (DateTime.UtcNow - _lastUserPicUploadUtc).TotalSeconds;
                if (_lastUserPicUploadUtc != DateTime.MinValue && since < 10.0)
                {
                    int wait = (int)Math.Ceiling(10.0 - since);
                    return new Dictionary<string, object>
                    {
                        { "ok", false },
                        { "cooldownSec", wait },
                        { "error", "Safety cooldown active (" + wait + "s left) to protect USB endpoint and onboard flash." }
                    };
                }

                string path, vidPid; bool isWireless; int err;
                IntPtr h = OpenDevice(out path, out vidPid, out isWireless, out err);
                if (h == new IntPtr(-1))
                {
                    return new Dictionary<string, object> { { "ok", false }, { "error", "Keyboard not connected." } };
                }
                try
                {
                    byte[] data = new byte[384];
                    int copyLen = Math.Min(384, rgbBytes.Length);
                    for (int i = 0; i < copyLen; i++)
                    {
                        data[i] = (byte)Math.Max(0, Math.Min(255, rgbBytes[i]));
                    }

                    var logs = new List<string>();
                    for (int page = 0; page < 7; page++)
                    {
                        int start = page * 56;
                        int pageLen = Math.Min(56, 384 - start);

                        byte[] tx = new byte[REPORT_LEN];
                        tx[0] = 0x00;
                        tx[1] = 0x0C;       // SET_USERPIC (yc500)
                        tx[2] = 0x00;
                        tx[3] = 0x80;       // 384 & 0xFF
                        tx[4] = 0x01;       // 384 >> 8
                        tx[5] = (byte)page; // page 0..6
                        tx[6] = 0x00;
                        tx[7] = 0x00;
                        tx[8] = ChecksumBit7(tx);
                        if (pageLen > 0) Array.Copy(data, start, tx, 9, pageLen);

                        bool ok = HidNative.HidD_SetFeature(h, tx, REPORT_LEN);
                        if (!ok)
                        {
                            int wErr = Marshal.GetLastWin32Error();
                            _lastUserPicUploadUtc = DateTime.UtcNow;
                            return new Dictionary<string, object>
                            {
                                { "ok", false },
                                { "error", "Page " + page + " upload failed (Win32 error " + wErr + "). Replug USB if endpoint stalled." },
                                { "logs", logs }
                            };
                        }
                        logs.Add(string.Format("yc500 page {0}: len={1} hdr={2}", page, pageLen, ToHex(tx, 1, 8)));
                        Thread.Sleep(105);
                    }

                    _lastUserPicUploadUtc = DateTime.UtcNow;
                    if (switchToMode13)
                    {
                        Thread.Sleep(450);
                        byte[] modeTx = new byte[REPORT_LEN];
                        modeTx[0] = 0x00;
                        modeTx[1] = 0x07;
                        modeTx[2] = 13;                 // Mode 13: User Picture
                        modeTx[3] = 2;
                        modeTx[4] = (byte)brightness;
                        modeTx[5] = 0x00;
                        modeTx[6] = 0xFF;
                        modeTx[7] = 0xFF;
                        modeTx[8] = 0xFF;
                        modeTx[9] = ChecksumBit8(modeTx);
                        bool mOk = HidNative.HidD_SetFeature(h, modeTx, REPORT_LEN);
                        _lastLedWriteUtc = DateTime.UtcNow;
                        logs.Add("switch mode 13 ok=" + mOk);
                    }

                    return new Dictionary<string, object>
                    {
                        { "ok", true },
                        { "family", "yc500" },
                        { "cooldownSec", 10 },
                        { "logs", logs }
                    };
                }
                finally { CloseDevice(h); }
            }
        }
    }

    sealed class AppRule
    {
        public string process { get; set; }
        public bool enabled { get; set; }
        public int mode { get; set; }
        public int speed { get; set; }
        public int brightness { get; set; }
        public int flag { get; set; }
        public int variant { get; set; }
        public string hex { get; set; }
        public string label { get; set; }
    }

    sealed class HotkeySlot
    {
        public int id { get; set; }
        public string combo { get; set; }
        public bool enabled { get; set; }
        public string label { get; set; }
        public int mode { get; set; }
        public int speed { get; set; }
        public int brightness { get; set; }
        public int flag { get; set; }
        public int variant { get; set; }
        public string hex { get; set; }
    }

    sealed class AutomationConfig
    {
        public bool autoSwitchEnabled { get; set; }
        public bool idleDimEnabled { get; set; }
        public int idleMinutes { get; set; }
        public int idleBrightness { get; set; }
        public bool hotkeysEnabled { get; set; }
        public List<AppRule> rules { get; set; }
        public List<HotkeySlot> hotkeys { get; set; }

        public static AutomationConfig CreateDefault()
        {
            return new AutomationConfig
            {
                autoSwitchEnabled = false,
                idleDimEnabled = false,
                idleMinutes = 5,
                idleBrightness = 0,
                hotkeysEnabled = true,
                rules = new List<AppRule>
                {
                    new AppRule { process = "Code", enabled = true, mode = 1, speed = 1, brightness = 3, flag = 7, variant = 0, hex = "#CFE8FF", label = "Arctic Studio" },
                    new AppRule { process = "vlc", enabled = true, mode = 1, speed = 0, brightness = 1, flag = 7, variant = 0, hex = "#FF9E44", label = "Stealth Desk" },
                    new AppRule { process = "VALORANT-Win64-Shipping", enabled = true, mode = 1, speed = 2, brightness = 4, flag = 7, variant = 0, hex = "#FFB700", label = "Royal Gold" }
                },
                hotkeys = new List<HotkeySlot>
                {
                    new HotkeySlot { id = 1, combo = "Ctrl+Alt+1", enabled = true, label = "Cyberpunk Cyan", mode = 1, speed = 2, brightness = 4, flag = 7, variant = 0, hex = "#00FFFF" },
                    new HotkeySlot { id = 2, combo = "Ctrl+Alt+2", enabled = true, label = "Fireworks Show", mode = 24, speed = 3, brightness = 4, flag = 8, variant = 0, hex = "#FFAA00" },
                    new HotkeySlot { id = 3, combo = "Ctrl+Alt+3", enabled = true, label = "Emerald Matrix", mode = 17, speed = 3, brightness = 4, flag = 7, variant = 0, hex = "#00FF66" },
                    new HotkeySlot { id = 4, combo = "Ctrl+Alt+4", enabled = true, label = "Arctic Studio", mode = 1, speed = 1, brightness = 3, flag = 7, variant = 0, hex = "#CFE8FF" },
                    new HotkeySlot { id = 5, combo = "Ctrl+Alt+5", enabled = true, label = "Stealth Desk", mode = 1, speed = 0, brightness = 1, flag = 7, variant = 0, hex = "#FF9E44" }
                }
            };
        }
    }

    sealed class StartupHelper
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "ZebMaxNinjaRgbStudio";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    return k != null && k.GetValue(ValueName) != null;
                }
            }
            catch { return false; }
        }

        public static bool SetEnabled(bool enable)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return false;
                    if (enable) k.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" --no-browser");
                    else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName);
                    return true;
                }
            }
            catch { return false; }
        }
    }

    sealed class HotkeyForm : Form
    {
        private readonly Action<int> _onHotkey;
        public HotkeyForm(Action<int> onHotkey)
        {
            _onHotkey = onHotkey;
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;
            Opacity = 0;
            FormBorderStyle = FormBorderStyle.None;
            CreateHandle();
        }

        public void SyncHotkeys(bool enabled, List<HotkeySlot> slots)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => SyncHotkeys(enabled, slots)));
                return;
            }
            for (int id = 1; id <= 5; id++)
            {
                Win32.UnregisterHotKey(Handle, id);
            }
            if (!enabled || slots == null) return;
            foreach (var s in slots)
            {
                if (s != null && s.enabled && s.id >= 1 && s.id <= 5)
                {
                    uint vk = (uint)('0' + s.id); // VK_1 .. VK_5
                    Win32.RegisterHotKey(Handle, s.id, Win32.MOD_CONTROL | Win32.MOD_ALT | Win32.MOD_NOREPEAT, vk);
                }
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32.WM_HOTKEY && _onHotkey != null)
            {
                _onHotkey(m.WParam.ToInt32());
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            for (int id = 1; id <= 5; id++) Win32.UnregisterHotKey(Handle, id);
            base.OnFormClosing(e);
        }
    }

    sealed class AutomationEngine
    {
        private readonly KeyboardController _kb;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private readonly string _path;
        private readonly object _lock = new object();
        private readonly Action<string> _notify;
        private AutomationConfig _cfg;
        private string _lastAppliedApp = "";
        private bool _isDimmed = false;
        private Dictionary<string, object> _preDimLed = null;
        private string _statusText = "Idle";
        private HotkeyForm _hotkeyForm;

        public AutomationEngine(KeyboardController kb, string path, Action<string> notify)
        {
            _kb = kb;
            _path = path;
            _notify = notify;
            _cfg = Load();
        }

        public void AttachHotkeyForm(HotkeyForm f)
        {
            _hotkeyForm = f;
            SyncHotkeys();
        }

        public void SyncHotkeys()
        {
            if (_hotkeyForm == null) return;
            lock (_lock)
            {
                _hotkeyForm.SyncHotkeys(_cfg.hotkeysEnabled, _cfg.hotkeys);
            }
        }

        private AutomationConfig Load()
        {
            try
            {
                if (File.Exists(_path))
                {
                    var loaded = _json.Deserialize<AutomationConfig>(File.ReadAllText(_path, Encoding.UTF8));
                    if (loaded != null)
                    {
                        if (loaded.rules == null) loaded.rules = new List<AppRule>();
                        if (loaded.hotkeys == null || loaded.hotkeys.Count == 0) loaded.hotkeys = AutomationConfig.CreateDefault().hotkeys;
                        if (loaded.idleMinutes < 1) loaded.idleMinutes = 5;
                        return loaded;
                    }
                }
            }
            catch { }
            return AutomationConfig.CreateDefault();
        }

        public void Save(AutomationConfig next)
        {
            lock (_lock)
            {
                if (next.rules == null) next.rules = new List<AppRule>();
                if (next.hotkeys == null || next.hotkeys.Count == 0) next.hotkeys = AutomationConfig.CreateDefault().hotkeys;
                next.idleMinutes = Math.Max(1, Math.Min(120, next.idleMinutes));
                next.idleBrightness = Math.Max(0, Math.Min(2, next.idleBrightness));
                _cfg = next;
                _lastAppliedApp = "";
                File.WriteAllText(_path, _json.Serialize(_cfg), Encoding.UTF8);
            }
            SyncHotkeys();
        }

        public Dictionary<string, object> GetState()
        {
            lock (_lock)
            {
                return new Dictionary<string, object>
                {
                    { "config", _cfg },
                    { "statusText", _statusText },
                    { "isDimmed", _isDimmed },
                    { "lastApp", _lastAppliedApp },
                    { "foreground", Win32.GetForegroundProcessName() },
                    { "startup", StartupHelper.IsEnabled() }
                };
            }
        }

        public void HandleHotkey(int id)
        {
            HotkeySlot slot = null;
            lock (_lock)
            {
                if (!_cfg.hotkeysEnabled || _cfg.hotkeys == null) return;
                foreach (var s in _cfg.hotkeys)
                {
                    if (s.id == id && s.enabled) { slot = s; break; }
                }
            }
            if (slot == null) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var p = new LedPreset
                {
                    name = slot.label,
                    mode = slot.mode,
                    speed = slot.speed,
                    brightness = slot.brightness,
                    flag = slot.flag,
                    variant = slot.variant,
                    hex = slot.hex
                };
                var res = _kb.ApplyPreset(p);
                bool ok = res.ContainsKey("ok") && Convert.ToBoolean(res["ok"]);
                lock (_lock)
                {
                    _isDimmed = false;
                    _statusText = ok ? ("Hotkey " + slot.combo + " -> " + slot.label) : "Hotkey failed (keyboard disconnected)";
                }
                if (_notify != null && ok) _notify(slot.combo + ": " + slot.label);
            });
        }

        public void Tick()
        {
            AutomationConfig snap;
            lock (_lock) { snap = _cfg; }
            if (!snap.autoSwitchEnabled && !snap.idleDimEnabled)
            {
                lock (_lock) { _statusText = "Monitoring paused"; }
                return;
            }

            // 1. Idle Auto-Dim takes priority
            if (snap.idleDimEnabled)
            {
                double idleSec = Win32.GetIdleSeconds();
                double threshold = Math.Max(1, snap.idleMinutes) * 60.0;
                if (idleSec >= threshold && !_isDimmed)
                {
                    var st = _kb.GetStatus();
                    if (st.ContainsKey("connected") && Convert.ToBoolean(st["connected"]) && st.ContainsKey("led") && st["led"] != null)
                    {
                        var led = st["led"] as Dictionary<string, object>;
                        _preDimLed = led;
                        int m = Convert.ToInt32(led["mode"]);
                        int ws = Convert.ToInt32(led["wireSpeed"]);
                        int opt = Convert.ToInt32(led["option"]);
                        int r = Convert.ToInt32(led["r"]);
                        int g = Convert.ToInt32(led["g"]);
                        int b = Convert.ToInt32(led["b"]);
                        _kb.SetZone(0x07, 0x87, m, ws, snap.idleBrightness, opt, r, g, b);
                        lock (_lock)
                        {
                            _isDimmed = true;
                            _statusText = "Idle dimmed (bri " + snap.idleBrightness + ")";
                        }
                        return;
                    }
                }
                else if (idleSec < 5.0 && _isDimmed)
                {
                    if (_preDimLed != null)
                    {
                        int m = Convert.ToInt32(_preDimLed["mode"]);
                        int ws = Convert.ToInt32(_preDimLed["wireSpeed"]);
                        int bri = Convert.ToInt32(_preDimLed["brightness"]);
                        int opt = Convert.ToInt32(_preDimLed["option"]);
                        int r = Convert.ToInt32(_preDimLed["r"]);
                        int g = Convert.ToInt32(_preDimLed["g"]);
                        int b = Convert.ToInt32(_preDimLed["b"]);
                        _kb.SetZone(0x07, 0x87, m, ws, bri, opt, r, g, b);
                    }
                    lock (_lock)
                    {
                        _isDimmed = false;
                        _lastAppliedApp = "";
                        _statusText = "Restored from idle";
                    }
                    return;
                }
                if (_isDimmed) return;
            }

            // 2. Foreground App Auto-Switch (writes ONLY on rule change)
            if (snap.autoSwitchEnabled && snap.rules != null && snap.rules.Count > 0)
            {
                string fg = Win32.GetForegroundProcessName();
                if (string.IsNullOrEmpty(fg) || fg.Equals("ZebMaxNinjaRgbStudio", StringComparison.OrdinalIgnoreCase)) return;
                if (fg.Equals(_lastAppliedApp, StringComparison.OrdinalIgnoreCase)) return;

                AppRule match = null;
                foreach (var r in snap.rules)
                {
                    if (r.enabled && !string.IsNullOrEmpty(r.process) && r.process.Equals(fg, StringComparison.OrdinalIgnoreCase))
                    {
                        match = r;
                        break;
                    }
                }
                if (match != null)
                {
                    var p = new LedPreset
                    {
                        name = match.label ?? match.process,
                        mode = match.mode,
                        speed = match.speed,
                        brightness = match.brightness,
                        flag = match.flag,
                        variant = match.variant,
                        hex = match.hex
                    };
                    var res = _kb.ApplyPreset(p);
                    if (res.ContainsKey("ok") && Convert.ToBoolean(res["ok"]))
                    {
                        lock (_lock)
                        {
                            _lastAppliedApp = fg;
                            _statusText = "Active rule: " + fg + " -> " + (match.label ?? ("M" + match.mode));
                        }
                    }
                }
                else
                {
                    lock (_lock)
                    {
                        _lastAppliedApp = fg;
                    }
                }
            }
        }
    }

    static class Program
    {
        private static readonly KeyboardController Controller = new KeyboardController();
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 2 * 1024 * 1024 };
        private static AutomationEngine Automation;
        private static string UiDir;
        private static string ProfilesPath;
        private static string AutomationPath;
        private static bool DevMode = false;
        private static volatile bool Running = true;
        private static int BoundPort = 0;
        private static string AppUrl = "";
        private static NotifyIcon TrayIcon;
        private static EventWaitHandle ReopenEvent;

        private const string MutexName = @"Local\ZebMaxNinjaRgbStudio.SingleInstance";
        private const string ReopenEventName = @"Local\ZebMaxNinjaRgbStudio.Reopen";

        static string FindEdgePath()
        {
            string[] candidates =
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe")
            };
            foreach (var c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            return null;
        }

        static void OpenStudioWindow()
        {
            if (string.IsNullOrEmpty(AppUrl)) return;
            try
            {
                string edge = FindEdgePath();
                if (edge != null)
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = edge,
                        Arguments = "--app=" + AppUrl + " --window-size=1280,880",
                        UseShellExecute = false
                    });
                }
                else
                {
                    Process.Start(new ProcessStartInfo { FileName = AppUrl, UseShellExecute = true });
                }
            }
            catch
            {
                try { Process.Start(new ProcessStartInfo { FileName = AppUrl, UseShellExecute = true }); } catch { }
            }
        }

        static byte[] ReadStaticAsset(string relName)
        {
            string normalized = relName.Replace('\\', '/').TrimStart('/');
            if (DevMode)
            {
                string full = Path.Combine(UiDir, normalized.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(full)) return File.ReadAllBytes(full);
            }

            string resName = "ui." + normalized.Replace('/', '.');
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName))
            {
                if (s != null)
                {
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        return ms.ToArray();
                    }
                }
            }

            string fallback = Path.Combine(UiDir, normalized.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(fallback)) return File.ReadAllBytes(fallback);
            return null;
        }

        static string GetMime(string ext)
        {
            switch (ext.ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".js": return "application/javascript; charset=utf-8";
                case ".json": return "application/json; charset=utf-8";
                case ".svg": return "image/svg+xml";
                case ".png": return "image/png";
                default: return "application/octet-stream";
            }
        }

        static void WriteResponse(NetworkStream stream, int code, string statusText, string contentType, byte[] body)
        {
            var sb = new StringBuilder();
            sb.AppendFormat("HTTP/1.1 {0} {1}\r\n", code, statusText);
            sb.AppendFormat("Content-Type: {0}\r\n", contentType);
            sb.AppendFormat("Content-Length: {0}\r\n", body.Length);
            sb.Append("Cache-Control: no-store\r\n");
            sb.Append("X-Content-Type-Options: nosniff\r\n");
            sb.Append("Connection: close\r\n\r\n");
            byte[] header = Encoding.ASCII.GetBytes(sb.ToString());
            stream.Write(header, 0, header.Length);
            if (body.Length > 0) stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        static void WriteJson(NetworkStream stream, int code, object obj)
        {
            string text = Json.Serialize(obj);
            WriteResponse(stream, code, code == 200 ? "OK" : "Error", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(text));
        }

        static int GetInt(Dictionary<string, object> d, string key, int defVal)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return defVal;
            return Convert.ToInt32(d[key]);
        }

        static bool? GetNullableBool(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return null;
            return Convert.ToBoolean(d[key]);
        }

        static bool GetBool(Dictionary<string, object> d, string key, bool defVal)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return defVal;
            return Convert.ToBoolean(d[key]);
        }

        static string ReadProfilesJson()
        {
            if (!File.Exists(ProfilesPath)) return "[]";
            try { return File.ReadAllText(ProfilesPath, Encoding.UTF8); }
            catch { return "[]"; }
        }

        static List<string> ListWindowedApps()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrEmpty(p.ProcessName))
                    {
                        if (!p.ProcessName.Equals("ZebMaxNinjaRgbStudio", StringComparison.OrdinalIgnoreCase))
                        {
                            set.Add(p.ProcessName);
                        }
                    }
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
            var list = new List<string>(set);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        static void ShowTrayBalloon(string text)
        {
            if (TrayIcon == null) return;
            try { TrayIcon.ShowBalloonTip(1400, "ZEB-MAX NINJA 200", text, ToolTipIcon.Info); } catch { }
        }

        static void HandleClient(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 5000;
                    client.SendTimeout = 5000;
                    NetworkStream ns = client.GetStream();

                    var ms = new MemoryStream();
                    byte[] tmp = new byte[4096];
                    int headerEnd = -1;
                    while (headerEnd < 0 && ms.Length < 65536)
                    {
                        int read = ns.Read(tmp, 0, tmp.Length);
                        if (read <= 0) return;
                        ms.Write(tmp, 0, read);
                        byte[] arr = ms.ToArray();
                        for (int i = 0; i <= arr.Length - 4; i++)
                        {
                            if (arr[i] == 13 && arr[i + 1] == 10 && arr[i + 2] == 13 && arr[i + 3] == 10)
                            {
                                headerEnd = i;
                                break;
                            }
                        }
                    }
                    if (headerEnd < 0) { WriteResponse(ns, 400, "Bad Request", "text/plain", Encoding.ASCII.GetBytes("Bad header")); return; }

                    byte[] all = ms.ToArray();
                    string headerText = Encoding.ASCII.GetString(all, 0, headerEnd);
                    string[] lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
                    if (lines.Length == 0) return;
                    string[] reqParts = lines[0].Split(' ');
                    if (reqParts.Length < 2) return;
                    string method = reqParts[0].ToUpperInvariant();
                    string rawPath = reqParts[1];
                    int qIdx = rawPath.IndexOf('?');
                    string path = qIdx >= 0 ? rawPath.Substring(0, qIdx) : rawPath;

                    int contentLen = 0;
                    string studioHeader = null;
                    string originHeader = null;
                    for (int i = 1; i < lines.Length; i++)
                    {
                        int c = lines[i].IndexOf(':');
                        if (c <= 0) continue;
                        string name = lines[i].Substring(0, c).Trim().ToLowerInvariant();
                        string val = lines[i].Substring(c + 1).Trim();
                        if (name == "content-length") int.TryParse(val, out contentLen);
                        else if (name == "x-studio") studioHeader = val;
                        else if (name == "origin") originHeader = val;
                    }

                    int bodyStart = headerEnd + 4;
                    var bodyStream = new MemoryStream();
                    if (all.Length > bodyStart) bodyStream.Write(all, bodyStart, all.Length - bodyStart);
                    while (bodyStream.Length < contentLen && contentLen <= 2 * 1024 * 1024)
                    {
                        int read = ns.Read(tmp, 0, tmp.Length);
                        if (read <= 0) break;
                        bodyStream.Write(tmp, 0, read);
                    }
                    string bodyText = Encoding.UTF8.GetString(bodyStream.ToArray(), 0, Math.Min(contentLen, (int)bodyStream.Length));

                    if (method == "POST")
                    {
                        string expectedOrigin = "http://127.0.0.1:" + BoundPort;
                        if (studioHeader != "1" || (!string.IsNullOrEmpty(originHeader) && !originHeader.Equals(expectedOrigin, StringComparison.OrdinalIgnoreCase)))
                        {
                            WriteJson(ns, 403, new { ok = false, error = "Forbidden origin or missing X-Studio header." });
                            return;
                        }
                    }

                    if (path == "/api/status" && method == "GET")
                    {
                        WriteJson(ns, 200, Controller.GetStatus());
                        return;
                    }
                    if (path == "/api/led" && method == "POST")
                    {
                        var d = Json.Deserialize<Dictionary<string, object>>(bodyText) ?? new Dictionary<string, object>();
                        int mode = GetInt(d, "mode", 1);
                        int wireSpeed = d.ContainsKey("wireSpeed") ? GetInt(d, "wireSpeed", 2) : (4 - Math.Max(0, Math.Min(4, GetInt(d, "speed", 2))));
                        int brightness = GetInt(d, "brightness", 4);
                        int option = d.ContainsKey("option")
                            ? GetInt(d, "option", 8)
                            : ((Math.Max(0, Math.Min(15, GetInt(d, "variant", 0))) << 4) | (Math.Max(0, Math.Min(15, GetInt(d, "flag", 8)))));
                        int r = GetInt(d, "r", 0);
                        int g = GetInt(d, "g", 255);
                        int b = GetInt(d, "b", 255);
                        WriteJson(ns, 200, Controller.SetZone(0x07, 0x87, mode, wireSpeed, brightness, option, r, g, b));
                        return;
                    }
                    if (path == "/api/sled" && method == "POST")
                    {
                        var d = Json.Deserialize<Dictionary<string, object>>(bodyText) ?? new Dictionary<string, object>();
                        int mode = Math.Max(0, Math.Min(5, GetInt(d, "mode", 1)));
                        int wireSpeed = d.ContainsKey("wireSpeed") ? GetInt(d, "wireSpeed", 2) : (4 - Math.Max(0, Math.Min(4, GetInt(d, "speed", 2))));
                        int brightness = GetInt(d, "brightness", 4);
                        int option = GetInt(d, "option", 8);
                        int r = GetInt(d, "r", 0);
                        int g = GetInt(d, "g", 255);
                        int b = GetInt(d, "b", 255);
                        WriteJson(ns, 200, Controller.SetZone(0x08, 0x88, mode, wireSpeed, brightness, option, r, g, b));
                        return;
                    }
                    if (path == "/api/restore" && method == "POST")
                    {
                        WriteJson(ns, 200, Controller.SetZone(0x07, 0x87, 11, 4, 1, 8, 255, 255, 255));
                        return;
                    }
                    if (path == "/api/hardware" && method == "GET")
                    {
                        WriteJson(ns, 200, Controller.GetHardwareSettings());
                        return;
                    }
                    if (path == "/api/hardware/debounce" && method == "POST")
                    {
                        var d = Json.Deserialize<Dictionary<string, object>>(bodyText) ?? new Dictionary<string, object>();
                        WriteJson(ns, 200, Controller.SetDebounce(GetInt(d, "debounceMs", 1)));
                        return;
                    }
                    if (path == "/api/hardware/sleep" && method == "POST")
                    {
                        var d = Json.Deserialize<Dictionary<string, object>>(bodyText) ?? new Dictionary<string, object>();
                        WriteJson(ns, 200, Controller.SetSleepTimers(
                            GetInt(d, "sleepBtSec", 120),
                            GetInt(d, "sleep24gSec", 120),
                            GetInt(d, "deepBtSec", 1800),
                            GetInt(d, "deep24gSec", 1800)
                        ));
                        return;
                    }
                    if (path == "/api/hardware/options" && method == "POST")
                    {
                        var d = Json.Deserialize<Dictionary<string, object>>(bodyText) ?? new Dictionary<string, object>();
                        WriteJson(ns, 200, Controller.SetKbOptions(
                            GetNullableBool(d, "winLock"),
                            GetNullableBool(d, "wasdSwap"),
                            GetNullableBool(d, "ledOff"),
                            GetNullableBool(d, "sideLedOff")
                        ));
                        return;
                    }
                    if (path == "/api/hardware/autoos" && method == "POST")
                    {
                        var d = Json.Deserialize<Dictionary<string, object>>(bodyText) ?? new Dictionary<string, object>();
                        WriteJson(ns, 200, Controller.SetAutoOs(GetBool(d, "autoOs", true)));
                        return;
                    }
                    if (path == "/api/hardware/matrix" && method == "GET")
                    {
                        WriteJson(ns, 200, Controller.ReadKeyMatrix(0));
                        return;
                    }
                    if (path == "/api/automation" && method == "GET")
                    {
                        WriteJson(ns, 200, Automation.GetState());
                        return;
                    }
                    if (path == "/api/automation" && method == "POST")
                    {
                        var cfg = Json.Deserialize<AutomationConfig>(bodyText);
                        if (cfg == null)
                        {
                            WriteJson(ns, 400, new { ok = false, error = "Invalid automation JSON." });
                            return;
                        }
                        Automation.Save(cfg);
                        WriteJson(ns, 200, new { ok = true, state = Automation.GetState() });
                        return;
                    }
                    if (path == "/api/apps" && method == "GET")
                    {
                        WriteJson(ns, 200, new { apps = ListWindowedApps() });
                        return;
                    }
                    if (path == "/api/startup" && method == "POST")
                    {
                        var d = Json.Deserialize<Dictionary<string, object>>(bodyText) ?? new Dictionary<string, object>();
                        bool en = GetBool(d, "enabled", false);
                        bool ok = StartupHelper.SetEnabled(en);
                        WriteJson(ns, 200, new { ok = ok, enabled = StartupHelper.IsEnabled() });
                        return;
                    }
                    if (path == "/api/userpic/read" && method == "GET")
                    {
                        WriteJson(ns, 200, Controller.ReadUserPic());
                        return;
                    }
                    if (path == "/api/userpic/upload" && method == "POST")
                    {
                        var d = Json.Deserialize<Dictionary<string, object>>(bodyText) ?? new Dictionary<string, object>();
                        int brightness = GetInt(d, "brightness", 4);
                        bool switchMode = GetBool(d, "switchToMode13", true);
                        int[] rgb = null;
                        if (d.ContainsKey("rgb") && d["rgb"] != null)
                        {
                            var arr = d["rgb"] as System.Collections.ArrayList;
                            if (arr != null)
                            {
                                rgb = new int[arr.Count];
                                for (int i = 0; i < arr.Count; i++) rgb[i] = Convert.ToInt32(arr[i]);
                            }
                        }
                        WriteJson(ns, 200, Controller.UploadUserPic(rgb, brightness, switchMode));
                        return;
                    }
                    if (path == "/api/profiles" && method == "GET")
                    {
                        WriteResponse(ns, 200, "OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(ReadProfilesJson()));
                        return;
                    }
                    if (path == "/api/profiles" && method == "POST")
                    {
                        var parsed = Json.Deserialize<object>(bodyText);
                        if (parsed == null)
                        {
                            WriteJson(ns, 400, new { ok = false, error = "Invalid JSON." });
                            return;
                        }
                        File.WriteAllText(ProfilesPath, Json.Serialize(parsed), Encoding.UTF8);
                        WriteJson(ns, 200, new { ok = true });
                        return;
                    }
                    if (path == "/api/quit" && method == "POST")
                    {
                        WriteJson(ns, 200, new { ok = true });
                        RequestExit();
                        return;
                    }

                    string rel = (path == "/" || string.IsNullOrEmpty(path)) ? "index.html" : path.TrimStart('/');
                    if (rel.Contains(".."))
                    {
                        WriteResponse(ns, 403, "Forbidden", "text/plain", Encoding.ASCII.GetBytes("Forbidden"));
                        return;
                    }
                    byte[] fileBytes = ReadStaticAsset(rel);
                    if (fileBytes == null)
                    {
                        WriteResponse(ns, 404, "Not Found", "text/plain", Encoding.ASCII.GetBytes("Not Found"));
                        return;
                    }
                    WriteResponse(ns, 200, "OK", GetMime(Path.GetExtension(rel)), fileBytes);
                }
                catch (Exception ex)
                {
                    try { WriteJson(client.GetStream(), 500, new { ok = false, error = ex.Message }); } catch { }
                }
            }
        }

        static void RequestExit()
        {
            Running = false;
            try { if (TrayIcon != null) TrayIcon.Visible = false; } catch { }
            try { Application.Exit(); } catch { }
        }

        static void ApplyQuickTheme(LedPreset p)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var res = Controller.ApplyPreset(p);
                bool ok = res.ContainsKey("ok") && Convert.ToBoolean(res["ok"]);
                ShowTrayBalloon(ok ? ("Applied " + p.name) : "Keyboard not connected (USB-C required).");
            });
        }

        static NotifyIcon BuildTrayIcon()
        {
            var menu = new ContextMenuStrip();
            var openItem = new ToolStripMenuItem("Open RGB Studio", null, (_, __) => OpenStudioWindow()) { Font = new Font(Control.DefaultFont, FontStyle.Bold) };
            menu.Items.Add(openItem);
            menu.Items.Add(new ToolStripSeparator());

            var themesMenu = new ToolStripMenuItem("Quick Themes");
            foreach (var th in KeyboardController.BuiltinThemes)
            {
                LedPreset captured = th;
                themesMenu.DropDownItems.Add(captured.name, null, (_, __) => ApplyQuickTheme(captured));
            }
            menu.Items.Add(themesMenu);

            var startupItem = new ToolStripMenuItem("Start with Windows");
            startupItem.Checked = StartupHelper.IsEnabled();
            startupItem.Click += (_, __) =>
            {
                bool next = !startupItem.Checked;
                if (StartupHelper.SetEnabled(next)) startupItem.Checked = StartupHelper.IsEnabled();
            };
            menu.Items.Add(startupItem);

            menu.Items.Add("Restore Original", null, (_, __) => ApplyQuickTheme(new LedPreset { name = "Original State", mode = 11, speed = 0, brightness = 1, flag = 8, variant = 0, hex = "#FFFFFF" }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit Studio", null, (_, __) => RequestExit());

            Icon icon = SystemIcons.Application;
            try
            {
                Icon extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (extracted != null) icon = extracted;
            }
            catch { }

            var tray = new NotifyIcon
            {
                Icon = icon,
                Text = "ZEB-MAX NINJA 200 — RGB Studio",
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.DoubleClick += (_, __) => OpenStudioWindow();
            return tray;
        }

        [STAThread]
        static void Main(string[] args)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            UiDir = Path.Combine(baseDir, "ui");
            ProfilesPath = Path.Combine(baseDir, "profiles.json");
            AutomationPath = Path.Combine(baseDir, "automation.json");

            bool noBrowser = false;
            bool noTray = false;
            int requestedPort = 0;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--no-browser") noBrowser = true;
                else if (args[i] == "--no-tray") noTray = true;
                else if (args[i] == "--dev") DevMode = true;
                else if (args[i] == "--port" && i + 1 < args.Length) int.TryParse(args[++i], out requestedPort);
            }

            Mutex singleMutex = null;
            if (requestedPort == 0)
            {
                bool createdNew;
                singleMutex = new Mutex(true, MutexName, out createdNew);
                if (!createdNew)
                {
                    try
                    {
                        EventWaitHandle existing = EventWaitHandle.OpenExisting(ReopenEventName);
                        existing.Set();
                    }
                    catch { }
                    return;
                }
                ReopenEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ReopenEventName);
                new Thread(() =>
                {
                    while (Running)
                    {
                        if (ReopenEvent.WaitOne(500) && Running) OpenStudioWindow();
                    }
                }) { IsBackground = true }.Start();
            }

            Automation = new AutomationEngine(Controller, AutomationPath, ShowTrayBalloon);

            TcpListener listener = new TcpListener(IPAddress.Loopback, requestedPort);
            listener.Start();
            BoundPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            AppUrl = "http://127.0.0.1:" + BoundPort + "/";

            var serverThread = new Thread(() =>
            {
                while (Running)
                {
                    try
                    {
                        if (!listener.Pending()) { Thread.Sleep(25); continue; }
                        TcpClient client = listener.AcceptTcpClient();
                        ThreadPool.QueueUserWorkItem(_ => HandleClient(client));
                    }
                    catch { if (!Running) break; }
                }
                try { listener.Stop(); } catch { }
            }) { IsBackground = true };
            serverThread.Start();

            // Gentle 1.5s automation monitor (writes to HID only on state transitions)
            var autoThread = new Thread(() =>
            {
                while (Running)
                {
                    try { Automation.Tick(); } catch { }
                    for (int i = 0; i < 15 && Running; i++) Thread.Sleep(100);
                }
            }) { IsBackground = true };
            autoThread.Start();

            if (!noBrowser) OpenStudioWindow();

            if (!noTray)
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                TrayIcon = BuildTrayIcon();
                var hkForm = new HotkeyForm(id => Automation.HandleHotkey(id));
                Automation.AttachHotkeyForm(hkForm);
                if (!noBrowser) ShowTrayBalloon("Running in System Tray. Hotkeys Ctrl+Alt+1..5 active.");
                Application.Run();
                try { hkForm.Close(); hkForm.Dispose(); } catch { }
                try { TrayIcon.Visible = false; TrayIcon.Dispose(); } catch { }
            }
            else
            {
                while (Running) Thread.Sleep(150);
            }

            Running = false;
            serverThread.Join(1000);
            if (singleMutex != null) { try { singleMutex.ReleaseMutex(); singleMutex.Dispose(); } catch { } }
            if (ReopenEvent != null) { try { ReopenEvent.Dispose(); } catch { } }
        }
    }
}
