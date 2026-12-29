// Resolucao, taxa e modo de varias telas pelas APIs publicas do Windows (ADR 0127). Nada aqui roda sozinho: cada mudanca vem de
// uma escolha do usuario. HDR, escala, rotacao e perfis de cor nao sao tocados.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace XGBP.Display
{
    // Estado exato antes da mudanca, para voltar; os vetores sao os do proprio Windows, sem interpretar.
    public sealed class ScreenSnapshot
    {
        internal ScreenControl.PathInfo[] Paths; internal ScreenControl.ModeInfo[] Modes;
        public ScreenLayout Layout;
    }

    public static class ScreenControl
    {
        const uint AllPaths = 1, ActivePaths = 2, DatabaseCurrent = 4;
        const uint Apply = 0x80, Validate = 0x40, Supplied = 0x20, SaveToDatabase = 0x200, AllowChanges = 0x400;
        const uint CdsRegistry = 1, CdsTest = 2, ModeFields = 0x80000 | 0x100000 | 0x400000; // largura, altura, taxa

        public static ScreenState Read()
        {
            var state = new ScreenState { Layout = ReadLayout() };
            PathInfo[] all; ModeInfo[] unused; Query(AllPaths, out all, out unused);
            var connected = new HashSet<string>(); var names = new Dictionary<string, string>(); var native = new Dictionary<string, ScreenMode>();
            foreach (var path in all)
            {
                bool active = (path.Flags & 1) != 0;
                if (!active && path.Target.Available == 0) continue;
                string target = path.Target.AdapterHigh + ":" + path.Target.AdapterLow + "/" + path.Target.Id;
                bool first = connected.Add(target);
                if (!active) continue;
                string device = SourceName(path.Source); if (device == null) continue;
                string name = TargetName(path.Target), before;
                names[device] = names.TryGetValue(device, out before) && before != name ? before + " + " + name : name;
                if (first || !native.ContainsKey(device)) { var mode = Preferred(path.Target);
                    if (mode != null && !native.ContainsKey(device)) native[device] = mode; }
            }
            state.Connected = connected.Count;
            for (uint i = 0; i < 32; i++)
            {
                var info = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
                if (!EnumDisplayDevices(null, i, ref info, 0)) break;
                if ((info.StateFlags & 1) == 0) continue; // ATTACHED_TO_DESKTOP
                var now = NewMode(); if (!EnumDisplaySettings(info.DeviceName, -1, ref now)) continue; // ENUM_CURRENT_SETTINGS
                var screen = new ScreenInfo { Device = info.DeviceName, Primary = (info.StateFlags & 4) != 0,
                    Current = new ScreenMode((int)now.Width, (int)now.Height, (int)now.Frequency) };
                string name; ScreenMode best;
                screen.Name = names.TryGetValue(info.DeviceName, out name) ? name : "";
                if (native.TryGetValue(info.DeviceName, out best)) screen.Native = best;
                for (int m = 0; m < 4096; m++)
                {
                    var mode = NewMode(); if (!EnumDisplaySettings(info.DeviceName, m, ref mode)) break;
                    // So os modos que o monitor declara, na mesma profundidade de cor; entrelacado (2) fica de fora.
                    if (mode.BitsPerPel != now.BitsPerPel || (mode.DisplayFlags & 2) != 0 || mode.Frequency < 2) continue;
                    var entry = new ScreenMode((int)mode.Width, (int)mode.Height, (int)mode.Frequency);
                    if (!screen.Modes.Exists(x => x.Same(entry))) screen.Modes.Add(entry);
                }
                state.Screens.Add(screen);
            }
            if (state.Screens.Count == 0) throw new InvalidOperationException("O Windows não informou nenhuma tela ativa.");
            return state;
        }
        // Pergunta ao driver, sem mudar nada.
        public static bool Supports(string device, ScreenMode mode) { var m = Wanted(mode);
            return ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, CdsTest, IntPtr.Zero) == 0; }
        public static bool Supports(ScreenLayout layout) { return SetDisplayConfig(0, null, 0, null, Validate | Topology(layout)) == 0; }

        public static ScreenSnapshot Capture()
        {
            var shot = new ScreenSnapshot { Layout = ReadLayout() };
            Query(ActivePaths, out shot.Paths, out shot.Modes);
            if (shot.Paths.Length == 0) throw new InvalidOperationException("O Windows não informou a tela atual.");
            return shot;
        }
        // Valendo so ate confirmar: sem gravar, sair da sessao ou reiniciar ja devolve a tela anterior.
        public static void TryMode(string device, ScreenMode mode)
        {
            var m = Wanted(mode); int result = ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, CdsTest, IntPtr.Zero);
            if (result == 0) result = ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, 0, IntPtr.Zero);
            if (result != 0) throw new InvalidOperationException("A tela não aceita " + mode + ".");
        }
        public static void SaveMode(string device, ScreenMode mode)
        {
            var m = Wanted(mode); int result = ChangeDisplaySettingsEx(device, ref m, IntPtr.Zero, CdsRegistry, IntPtr.Zero);
            if (result != 0) throw new InvalidOperationException("O Windows não gravou a tela nova (código " + result + ").");
        }
        public static void SetLayout(ScreenLayout layout)
        {
            int result = SetDisplayConfig(0, null, 0, null, Apply | Topology(layout));
            if (result != 0) throw new InvalidOperationException("O Windows recusou esse modo de telas (código " + result + ").");
        }
        public static void Restore(ScreenSnapshot shot)
        {
            int result = SetDisplayConfig((uint)shot.Paths.Length, shot.Paths, (uint)shot.Modes.Length, shot.Modes,
                Apply | Supplied | AllowChanges | SaveToDatabase);
            if (result != 0) throw new InvalidOperationException("O Windows não devolveu a tela anterior (código " + result + ").");
        }
        // Sem o estado exato (a barra caiu no meio do teste): o que esta gravado no Windows, e o modo de telas anterior.
        public static void Recover(ScreenLayout layout)
        {
            if (layout != ScreenLayout.Unknown && ReadLayout() != layout) SetLayout(layout);
            int result = ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
            if (result != 0) throw new InvalidOperationException("O Windows não devolveu a resolução gravada (código " + result + ").");
        }

        static uint Topology(ScreenLayout layout)
        {
            switch (layout)
            {
                case ScreenLayout.PcOnly: return 1; case ScreenLayout.Clone: return 2;
                case ScreenLayout.Extend: return 4; case ScreenLayout.SecondOnly: return 8;
            }
            throw new ArgumentException("Modo de telas desconhecido.");
        }
        static ScreenLayout ReadLayout()
        {
            PathInfo[] paths; ModeInfo[] modes; uint id = Query(DatabaseCurrent, out paths, out modes);
            foreach (ScreenLayout layout in Enum.GetValues(typeof(ScreenLayout))) if (layout != ScreenLayout.Unknown && Topology(layout) == id) return layout;
            return ScreenLayout.Unknown;
        }
        static uint Query(uint flags, out PathInfo[] paths, out ModeInfo[] modes)
        {
            paths = new PathInfo[0]; modes = new ModeInfo[0]; int rc = 122;
            for (int attempt = 0; attempt < 3 && rc == 122; attempt++) // ERROR_INSUFFICIENT_BUFFER: a tela mudou entre as chamadas
            {
                uint pathCount, modeCount, topology = 0;
                rc = GetDisplayConfigBufferSizes(flags, out pathCount, out modeCount); if (rc != 0) break;
                if (pathCount > 4096 || modeCount > 8192) throw new InvalidOperationException("O Windows devolveu uma lista de telas inválida.");
                paths = new PathInfo[pathCount]; modes = new ModeInfo[modeCount];
                rc = flags == DatabaseCurrent ? QueryDisplayConfig(flags, ref pathCount, paths, ref modeCount, modes, out topology) :
                    QueryDisplayConfig(flags, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
                if (rc != 0) continue;
                Array.Resize(ref paths, (int)pathCount); Array.Resize(ref modes, (int)modeCount); return topology;
            }
            if (flags == DatabaseCurrent) return 0; // sem registro para este conjunto de telas
            throw new InvalidOperationException("Não foi possível ler as telas (código " + rc + ").");
        }
        static string SourceName(PathSource source)
        {
            var name = new SourceDeviceName { Header = NewHeader(1, typeof(SourceDeviceName), source.AdapterLow, source.AdapterHigh, source.Id) };
            return DisplayConfigGetDeviceInfo(ref name) == 0 ? name.Device : null;
        }
        static string TargetName(PathTarget target)
        {
            var name = new TargetDeviceName { Header = NewHeader(2, typeof(TargetDeviceName), target.AdapterLow, target.AdapterHigh, target.Id) };
            return DisplayConfigGetDeviceInfo(ref name) == 0 && !string.IsNullOrEmpty(name.Monitor) ? name.Monitor : "Tela";
        }
        static ScreenMode Preferred(PathTarget target)
        {
            var mode = new PreferredMode { Header = NewHeader(3, typeof(PreferredMode), target.AdapterLow, target.AdapterHigh, target.Id) };
            return DisplayConfigGetDeviceInfo(ref mode) == 0 && mode.Width > 0 ? new ScreenMode((int)mode.Width, (int)mode.Height, 0) : null;
        }
        static InfoHeader NewHeader(uint type, Type layout, uint low, int high, uint id)
        { return new InfoHeader { Type = type, Size = (uint)Marshal.SizeOf(layout), AdapterLow = low, AdapterHigh = high, Id = id }; }
        static DevMode NewMode() { return new DevMode { Size = (ushort)Marshal.SizeOf(typeof(DevMode)) }; }
        static DevMode Wanted(ScreenMode mode)
        {
            var m = NewMode(); m.Fields = ModeFields; m.Width = (uint)mode.Width; m.Height = (uint)mode.Height; m.Frequency = (uint)mode.Hz; return m;
        }

        [StructLayout(LayoutKind.Sequential)] internal struct PathSource { public uint AdapterLow; public int AdapterHigh;
            public uint Id, ModeIndex, Status; }
        [StructLayout(LayoutKind.Sequential)] internal struct PathTarget
        {
            public uint AdapterLow; public int AdapterHigh; public uint Id, ModeIndex, Technology, Rotation, Scaling, RateNumerator, RateDenominator,
                ScanLine;
            public int Available; public uint Status;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct PathInfo { public PathSource Source; public PathTarget Target; public uint Flags; }
        // DISPLAYCONFIG_MODE_INFO inteiro (64 bytes), guardado e devolvido sem interpretar.
        [StructLayout(LayoutKind.Sequential, Pack = 8)] internal struct ModeInfo { public ulong A, B, C, D, E, F, G, H; }
        [StructLayout(LayoutKind.Sequential)] struct InfoHeader { public uint Type, Size, AdapterLow; public int AdapterHigh; public uint Id; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SourceDeviceName
        { public InfoHeader Header; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct TargetDeviceName
        {
            public InfoHeader Header; public uint Flags, Technology; public ushort Vendor, Product; public uint Connector;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Monitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Path;
        }
        [StructLayout(LayoutKind.Sequential, Pack = 8)] struct PreferredMode
        { public InfoHeader Header; public uint Width, Height; public ulong PixelRate, HSync, VSync, ActiveSize, TotalSize; public uint Standard, ScanLine; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DisplayDevice
        {
            public int Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString; public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId, DeviceKey;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public ushort SpecVersion, DriverVersion, Size, DriverExtra; public uint Fields; public int PositionX, PositionY;
            public uint Orientation, FixedOutput; public short Color, Duplex, YResolution, TtOption, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
            public ushort LogPixels; public uint BitsPerPel, Width, Height, DisplayFlags, Frequency;
            public uint IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice info,
            uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DevMode info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int ChangeDisplaySettingsEx(string device, ref DevMode mode, IntPtr window, uint flags, IntPtr parameter);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int ChangeDisplaySettingsEx(string device, IntPtr mode, IntPtr window, uint flags, IntPtr parameter);
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")]
        static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PathInfo[] path, ref uint modes, [Out] ModeInfo[] mode, IntPtr topology);
        [DllImport("user32.dll")]
        static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PathInfo[] path, ref uint modes, [Out] ModeInfo[] mode, out uint topology);
        [DllImport("user32.dll")] static extern int SetDisplayConfig(uint paths, [In] PathInfo[] path, uint modes, [In] ModeInfo[] mode, uint flags);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SourceDeviceName request);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref TargetDeviceName request);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref PreferredMode request);
    }
}
