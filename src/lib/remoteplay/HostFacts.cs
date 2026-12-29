// Enderecos e telas deste PC para o painel Remote Play (ADR 0120): somente leitura e so para mostrar na tela.
// Enderecos nunca vao para o log, para o historico ou para os relatorios.
using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace XGBP.RemotePlay
{
    public sealed class HostAddress
    {
        public string Kind = "", Address = "";
        public long LinkMbps; // 0: nao informado pelo adaptador
        public bool? PublicNetwork; // perfil do Windows; nulo: nao informado
        public string LinkText()
        {
            if (LinkMbps <= 0) return "velocidade não disponível";
            return LinkMbps >= 1000 ? (LinkMbps / 1000.0).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + " Gbps" : LinkMbps +
                " Mbps";
        }
    }
    public sealed class HostDisplay
    {
        public int Width, Height, Hz; // modo atual em pixels, sem a escala do Windows
        public bool Primary;
        public string Text() { return Width + "×" + Height + (Hz > 1 ? " a " + Hz + " Hz" : ""); }
    }
    public sealed class HostFacts
    {
        public List<HostAddress> Addresses;  // nulo: leitura falhou
        public List<HostDisplay> Displays;
        // Endereco para digitar no Moonlight: nunca o de uma rede publica se houver outro.
        public HostAddress Best { get { return Addresses == null || Addresses.Count == 0 ? null : Addresses[0]; } }
        // O Windows lista os adaptadores em qualquer ordem. Rede publica por ultimo (regras para rede privada nao valem nela),
        // cabo antes de Wi-Fi e, no empate, o enlace mais rapido.
        public static List<HostAddress> Arrange(List<HostAddress> found)
        {
            var list = new List<HostAddress>(found);
            list.Sort(delegate(HostAddress a, HostAddress b) {
                int order = (a.PublicNetwork == true).CompareTo(b.PublicNetwork == true);
                if (order == 0) order = (a.Kind != "Ethernet").CompareTo(b.Kind != "Ethernet");
                if (order == 0) order = b.LinkMbps.CompareTo(a.LinkMbps);
                return order != 0 ? order : string.CompareOrdinal(a.Address, b.Address);
            });
            return list;
        }
        public string CategoryProblem; // por que a categoria nao foi lida; so o tipo do erro
        // Categoria de cada adaptador pela lista de redes do Windows (INetworkListManager). Falha deixa tudo como nao informado.
        Dictionary<string, bool> Categories()
        {
            var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase); object manager = null;
            try
            {
                manager = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"), true));
                foreach (object item in (System.Collections.IEnumerable)Call(manager, "GetNetworkConnections"))
                {
                    var connection = (INetworkConnection)item;
                    // GetCategory: 0 publica, 1 privada, 2 dominio.
                    result[connection.GetAdapterId().ToString("B")] = Convert.ToInt32(Call(connection.GetNetwork(), "GetCategory")) == 0;
                }
            }
            catch (COMException ex) { Forget(result, ex); }
            catch (System.Reflection.TargetInvocationException ex) { Forget(result, ex.InnerException ?? ex); }
            catch (InvalidCastException ex) { Forget(result, ex); }
            finally { if (manager != null) Marshal.ReleaseComObject(manager); }
            return result;
        }
        void Forget(Dictionary<string, bool> result, Exception ex) { result.Clear(); CategoryProblem = ex.GetType().Name; }
        static object Call(object target, string method)
        { return target.GetType().InvokeMember(method, System.Reflection.BindingFlags.InvokeMethod, null, target, null); }
        // netlistmgr.h. GetAdapterId devolve um GUID, que a chamada tardia nao aceita. Os metodos sem uso so ocupam a posicao na vtable.
        [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface INetworkConnection
        {
            [return: MarshalAs(UnmanagedType.IDispatch)] object GetNetwork();
            void IsConnectedToInternet(); void IsConnected(); void GetConnectivity(); void GetConnectionId();
            Guid GetAdapterId();
        }
        public HostDisplay Primary { get { return Displays == null ? null : Displays.Find(d => d.Primary); } }

        public static HostFacts Read()
        {
            var facts = new HostFacts();
            try { facts.Addresses = Arrange(facts.ReadAddresses()); } catch (NetworkInformationException) { }
            facts.Displays = ReadDisplays();
            return facts;
        }
        // So adaptadores ligados, com gateway e IPv4 privado: o caminho por onde outro aparelho da casa chega.
        List<HostAddress> ReadAddresses()
        {
            var result = new List<HostAddress>(); var categories = Categories();
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                if (adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback || adapter.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                var properties = adapter.GetIPProperties(); bool routed = false;
                foreach (var gateway in properties.GatewayAddresses)
                    routed |= gateway.Address.AddressFamily == AddressFamily.InterNetwork && !gateway.Address.Equals(System.Net.IPAddress.Any);
                if (!routed) continue;
                bool open; bool? isPublic = categories.TryGetValue(adapter.Id, out open) ? open : (bool?)null;
                foreach (var unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || !XGBP.Tv.TvProbe.IsPrivateIPv4(unicast.Address.ToString())) continue;
                    result.Add(new HostAddress { Address = unicast.Address.ToString(), PublicNetwork = isPublic, LinkMbps = adapter.Speed > 0 ?
                        adapter.Speed / 1000000 : 0,
                        Kind = adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Ethernet" });
                }
            }
            return result;
        }
        static List<HostDisplay> ReadDisplays()
        {
            var result = new List<HostDisplay>();
            for (uint i = 0; i < 32; i++)
            {
                var device = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
                if (!EnumDisplayDevices(null, i, ref device, 0)) break;
                if ((device.StateFlags & 1) == 0) continue; // DISPLAY_DEVICE_ATTACHED_TO_DESKTOP
                var mode = new DevMode { Size = (ushort)Marshal.SizeOf(typeof(DevMode)) };
                if (!EnumDisplaySettings(device.DeviceName, -1, ref mode)) continue; // ENUM_CURRENT_SETTINGS
                result.Add(new HostDisplay { Width = (int)mode.Width, Height = (int)mode.Height, Hz = (int)mode.Frequency, Primary = (device.StateFlags &
                    4) != 0 });
            }
            return result;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public ushort SpecVersion, DriverVersion, Size, DriverExtra;
            public uint Fields;
            public int PositionX, PositionY;
            public uint Orientation, FixedOutput;
            public short Color, Duplex, YResolution, TtOption, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
            public ushort LogPixels;
            public uint BitsPerPel, Width, Height, DisplayFlags, Frequency;
            public uint IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice info,
            uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DevMode info);
    }
}
