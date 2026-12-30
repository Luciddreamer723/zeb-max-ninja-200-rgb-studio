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

namespace ZebMaxNinjaRgbStudio
{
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

        public static string FindKeyboardConfigPath()
        {
            Guid hidGuid;
            HidD_GetHidGuid(out hidGuid);
            IntPtr set = SetupDiGetClassDevs(ref hidGuid, null, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) return null;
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
                            if (upper.Contains("VID_3151&PID_4010") && upper.Contains("MI_02"))
                            {
                                IntPtr probe = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                                if (probe != new IntPtr(-1))
                                {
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
                                                    return path;
                                                }
                                            }
                                            finally { HidD_FreePreparsedData(pp); }
                                        }
                                    }
                                    finally { CloseHandle(probe); }
                                }
                            }
                        }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return null;
        }
    }

    sealed class KeyboardController
    {
        private readonly object _lock = new object();
        private DateTime _lastUserPicUploadUtc = DateTime.MinValue;
        private DateTime _lastLedWriteUtc = DateTime.MinValue;
        private const int REPORT_LEN = 65;

        // Verified original state captured before any modifications:
        // Mode 11 (0x0B), Speed 4 (wire), Brightness 1, Option 0x08, RGB #FFFFFF
        public static readonly Dictionary<string, object> OriginalPreset = new Dictionary<string, object>
        {
            { "mode", 11 },
            { "speed", 0 },      // host speed 0 => wire 4 (4 - 0)
            { "wireSpeed", 4 },
            { "brightness", 1 },
            { "option", 8 },     // 0x08
            { "r", 255 },
            { "g", 255 },
            { "b", 255 }
        };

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

        private IntPtr OpenDevice(out string path, out int error)
        {
            error = 0;
            path = HidNative.FindKeyboardConfigPath();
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

        private Dictionary<string, object> ParseLedResponse(byte[] rx, byte expectedCmd)
        {
            if (rx == null || rx.Length < 10) return null;
            int offset = (rx[1] == expectedCmd) ? 1 : -1;
            if (offset < 0) return null;
            int wireSpeed = rx[offset + 2];
            int hostSpeed = Math.Max(0, Math.Min(4, 4 - wireSpeed));
            return new Dictionary<string, object>
            {
                { "mode", (int)rx[offset + 1] },
                { "wireSpeed", wireSpeed },
                { "speed", hostSpeed },
                { "brightness", (int)rx[offset + 3] },
                { "option", (int)rx[offset + 4] },
                { "variant", (rx[offset + 4] >> 4) & 0x0F },
                { "flag", rx[offset + 4] & 0x0F },
                { "r", (int)rx[offset + 5] },
                { "g", (int)rx[offset + 6] },
                { "b", (int)rx[offset + 7] },
                { "hex", string.Format("#{0:X2}{1:X2}{2:X2}", rx[offset + 5], rx[offset + 6], rx[offset + 7]) },
                { "raw", ToHex(rx, 1, 10) }
            };
        }

        public Dictionary<string, object> GetStatus()
        {
            lock (_lock)
            {
                string path;
                int err;
                IntPtr h = OpenDevice(out path, out err);
                if (h == new IntPtr(-1))
                {
                    return new Dictionary<string, object>
                    {
                        { "connected", false },
                        { "error", err == -1
                            ? "ZEB-MAX NINJA 200 (VID_3151&PID_4010 MI_02) not detected. Connect it in wired USB-C mode."
                            : "Could not open HID interface (Win32 error " + err + "). Close any conflicting RGB app." },
                        { "vidPid", "3151:4010" },
                        { "original", OriginalPreset }
                    };
                }
                try
                {
                    bool okVer, okRev, okLed, okSled, okProf;
                    byte[] rVer = SendGet(h, 0x8F, 0, 0, 40, out okVer);
                    byte[] rRev = SendGet(h, 0x80, 0, 0, 40, out okRev);
                    byte[] rLed = SendGet(h, 0x87, 0, 0, 50, out okLed);
                    byte[] rSled = SendGet(h, 0x88, 0, 0, 45, out okSled);
                    byte[] rProf = SendGet(h, 0x85, 0, 0, 40, out okProf);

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
                        { "vidPid", "3151:4010" },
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
                finally { HidNative.CloseHandle(h); }
            }
        }

        public Dictionary<string, object> SetZone(byte setCmd, byte getCmd, int mode, int wireSpeed, int brightness, int option, int r, int g, int b)
        {
            lock (_lock)
            {
                // Clamp values defensively
                mode = Math.Max(0, Math.Min(25, mode));
                wireSpeed = Math.Max(0, Math.Min(4, wireSpeed));
                brightness = Math.Max(0, Math.Min(4, brightness));
                option = Math.Max(0, Math.Min(255, option));
                r = Math.Max(0, Math.Min(255, r));
                g = Math.Max(0, Math.Min(255, g));
                b = Math.Max(0, Math.Min(255, b));

                // Gentle spacing to protect onboard state/flash
                double msSinceLast = (DateTime.UtcNow - _lastLedWriteUtc).TotalMilliseconds;
                if (msSinceLast >= 0 && msSinceLast < 120)
                {
                    Thread.Sleep((int)(120 - msSinceLast));
                }

                string path;
                int err;
                IntPtr h = OpenDevice(out path, out err);
                if (h == new IntPtr(-1))
                {
                    return new Dictionary<string, object>
                    {
                        { "ok", false },
                        { "error", "Keyboard not connected in wired USB-C mode (VID_3151&PID_4010 MI_02)." }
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
                    Thread.Sleep(90);

                    bool getOk;
                    byte[] rx = SendGet(h, getCmd, 0, 0, 60, out getOk);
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
                finally { HidNative.CloseHandle(h); }
            }
        }

        public Dictionary<string, object> ReadUserPic(int slot)
        {
            lock (_lock)
            {
                slot = Math.Max(0, Math.Min(4, slot));
                string path;
                int err;
                IntPtr h = OpenDevice(out path, out err);
                if (h == new IntPtr(-1))
                {
                    return new Dictionary<string, object>
                    {
                        { "ok", false },
                        { "error", "Keyboard not connected in wired USB-C mode." }
                    };
                }
                try
                {
                    var pages = new List<string>();
                    var nonZero = new List<Dictionary<string, object>>();
                    for (byte p = 0; p < 7; p++)
                    {
                        bool ok;
                        byte[] rx = SendGet(h, 0x8C, (byte)slot, p, 50, out ok);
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
                        { "slot", slot },
                        { "pages", pages },
                        { "nonZero", nonZero }
                    };
                }
                finally { HidNative.CloseHandle(h); }
            }
        }

        // Uploads 378 bytes (126 slots * 3 bytes RGB, column*6+row) using gen2 SET_USERPIC (0x0C).
        // Follows sharkfin PROTOCOL.md safety cadence:
        // - 10s minimum cooldown between uploads (prevents USB control endpoint stalls & excessive flash writes)
        // - 100ms spacing between pages
        // - byte 2 MUST be 0xFF (else firmware skips copy and commits blank)
        // - switches to Mode 13 with slot option nibble after settle
        public Dictionary<string, object> UploadUserPic(int slot, int[] rgbBytes, int brightness, bool switchToMode13)
        {
            lock (_lock)
            {
                slot = Math.Max(0, Math.Min(0, slot)); // Keep slot 0 for safety (shared flash page)
                brightness = Math.Max(0, Math.Min(4, brightness));
                if (rgbBytes == null || rgbBytes.Length < 378)
                {
                    return new Dictionary<string, object>
                    {
                        { "ok", false },
                        { "error", "Expected 378 RGB bytes (126 matrix slots x 3 channels)." }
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

                string path;
                int err;
                IntPtr h = OpenDevice(out path, out err);
                if (h == new IntPtr(-1))
                {
                    return new Dictionary<string, object>
                    {
                        { "ok", false },
                        { "error", "Keyboard not connected in wired USB-C mode." }
                    };
                }
                try
                {
                    byte[] data = new byte[378];
                    for (int i = 0; i < 378; i++)
                    {
                        data[i] = (byte)Math.Max(0, Math.Min(255, rgbBytes[i]));
                    }

                    var logs = new List<string>();
                    for (int page = 0; page < 7; page++)
                    {
                        int pageLen = (page < 6) ? 56 : 42;
                        byte isLast = (byte)((page == 6) ? 1 : 0);

                        byte[] tx = new byte[REPORT_LEN];
                        tx[0] = 0x00;
                        tx[1] = 0x0C;       // SET_USERPIC
                        tx[2] = (byte)slot; // payload[1] = slot (0)
                        tx[3] = 0xFF;       // payload[2] = 0xFF (REQUIRED on gen2!)
                        tx[4] = (byte)page; // payload[3] = page 0..6
                        tx[5] = (byte)pageLen; // payload[4] = 56, then 42
                        tx[6] = isLast;     // payload[5] = 1 on final page
                        tx[7] = 0x00;       // payload[6] = 0
                        tx[8] = ChecksumBit7(tx); // payload[7] = Bit7 checksum

                        Array.Copy(data, page * 56, tx, 9, pageLen); // payload[8..]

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
                        logs.Add(string.Format("page {0}: len={1} last={2} hdr={3}", page, pageLen, isLast, ToHex(tx, 1, 8)));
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
                        modeTx[3] = 2;                  // wire speed
                        modeTx[4] = (byte)brightness;
                        modeTx[5] = (byte)(slot & 0x0F);// gen2: slot index in low nibble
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
                        { "slot", slot },
                        { "cooldownSec", 10 },
                        { "logs", logs }
                    };
                }
                finally { HidNative.CloseHandle(h); }
            }
        }
    }

    static class Program
    {
        private static readonly KeyboardController Controller = new KeyboardController();
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 2 * 1024 * 1024 };
        private static string UiDir;
        private static string ProfilesPath;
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
                        Arguments = "--app=" + AppUrl + " --window-size=1280,860",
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

            // Embedded single-file portable resource (e.g. "ui.index.html")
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

            // Fallback to disk if running outside embedded build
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

        static void HandleClient(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 5000;
                    client.SendTimeout = 5000;
                    NetworkStream ns = client.GetStream();

                    // Read headers into byte buffer up to \r\n\r\n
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

                    // Security: reject cross-origin POSTs from arbitrary websites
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

                    if (path == "/api/userpic/read" && method == "GET")
                    {
                        WriteJson(ns, 200, Controller.ReadUserPic(0));
                        return;
                    }

                    if (path == "/api/userpic/upload" && method == "POST")
                    {
                        var d = Json.Deserialize<Dictionary<string, object>>(bodyText) ?? new Dictionary<string, object>();
                        int slot = GetInt(d, "slot", 0);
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
                        WriteJson(ns, 200, Controller.UploadUserPic(slot, rgb, brightness, switchMode));
                        return;
                    }

                    if (path == "/api/profiles" && method == "GET")
                    {
                        WriteResponse(ns, 200, "OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(ReadProfilesJson()));
                        return;
                    }

                    if (path == "/api/profiles" && method == "POST")
                    {
                        // Validate JSON array before writing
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

                    // Static UI files (embedded resources first, disk fallback)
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
                    try
                    {
                        WriteJson(client.GetStream(), 500, new { ok = false, error = ex.Message });
                    }
                    catch { }
                }
            }
        }

        static void RequestExit()
        {
            Running = false;
            try
            {
                if (TrayIcon != null) TrayIcon.Visible = false;
            }
            catch { }
            try { Application.Exit(); } catch { }
        }

        static void ApplyQuickTheme(string name, int mode, int wireSpeed, int bri, int opt, int r, int g, int b)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var res = Controller.SetZone(0x07, 0x87, mode, wireSpeed, bri, opt, r, g, b);
                bool ok = res.ContainsKey("ok") && Convert.ToBoolean(res["ok"]);
                if (TrayIcon != null)
                {
                    try
                    {
                        TrayIcon.ShowBalloonTip(1500, "ZEB-MAX NINJA 200", ok ? ("Applied " + name) : "Keyboard not connected (USB-C required).", ok ? ToolTipIcon.Info : ToolTipIcon.Warning);
                    }
                    catch { }
                }
            });
        }

        static NotifyIcon BuildTrayIcon()
        {
            var menu = new ContextMenuStrip();
            var openItem = new ToolStripMenuItem("Open RGB Studio", null, (_, __) => OpenStudioWindow()) { Font = new Font(Control.DefaultFont, FontStyle.Bold) };
            menu.Items.Add(openItem);
            menu.Items.Add(new ToolStripSeparator());

            var themesMenu = new ToolStripMenuItem("Quick Themes");
            themesMenu.DropDownItems.Add("Cyberpunk Cyan", null, (_, __) => ApplyQuickTheme("Cyberpunk Cyan", 1, 2, 4, 8, 0, 255, 255));
            themesMenu.DropDownItems.Add("Fireworks Show (M24)", null, (_, __) => ApplyQuickTheme("Fireworks Show", 24, 1, 4, 7, 255, 170, 0));
            themesMenu.DropDownItems.Add("Meteor Shower (M18)", null, (_, __) => ApplyQuickTheme("Meteor Shower", 18, 1, 4, 8, 96, 165, 250));
            themesMenu.DropDownItems.Add("Emerald Matrix (M17)", null, (_, __) => ApplyQuickTheme("Emerald Matrix", 17, 1, 4, 8, 0, 255, 102));
            themesMenu.DropDownItems.Add("Molten Amber (M2)", null, (_, __) => ApplyQuickTheme("Molten Amber", 2, 3, 4, 8, 255, 85, 0));
            themesMenu.DropDownItems.Add("Prism Wave (M16)", null, (_, __) => ApplyQuickTheme("Prism Wave", 16, 1, 4, 7, 0, 229, 255));
            themesMenu.DropDownItems.Add("Stealth Desk", null, (_, __) => ApplyQuickTheme("Stealth Desk", 1, 4, 1, 8, 255, 158, 68));
            menu.Items.Add(themesMenu);

            menu.Items.Add("Restore Original", null, (_, __) => ApplyQuickTheme("Original State", 11, 4, 1, 8, 255, 255, 255));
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

            // Enforce single instance unless running on an explicit test port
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
                        if (ReopenEvent.WaitOne(500) && Running)
                        {
                            OpenStudioWindow();
                        }
                    }
                }) { IsBackground = true }.Start();
            }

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
                        if (!listener.Pending())
                        {
                            Thread.Sleep(25);
                            continue;
                        }
                        TcpClient client = listener.AcceptTcpClient();
                        ThreadPool.QueueUserWorkItem(_ => HandleClient(client));
                    }
                    catch
                    {
                        if (!Running) break;
                    }
                }
                try { listener.Stop(); } catch { }
            }) { IsBackground = true };
            serverThread.Start();

            if (!noBrowser) OpenStudioWindow();

            if (!noTray)
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                TrayIcon = BuildTrayIcon();
                if (!noBrowser)
                {
                    try
                    {
                        TrayIcon.ShowBalloonTip(2000, "ZEB-MAX NINJA 200 RGB Studio", "Running in the System Tray. Right-click for Quick Themes or Quit.", ToolTipIcon.Info);
                    }
                    catch { }
                }
                Application.Run();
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
