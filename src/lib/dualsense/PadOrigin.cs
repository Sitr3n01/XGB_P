// Origem de um controle na arvore de dispositivos do Windows (ADR 0123): o servico de cada pai, so leitura.
// O DualShock 4 do Sunshine e filho do servico ViGEmBus. O DualSense virtual do DSX vem de outro driver (nssvpd),
// entao um DualSense criado no ViGEmBus nao e nenhum dos controles desta maquina e e recusado.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace XGBP.Input
{
    public static class PadOrigin
    {
        public const string ViGEmService = "ViGEmBus";
        const int ServiceProperty = 5, Success = 0, MaxDepth = 16; // CM_DRP_SERVICE

        public static bool FromViGEmBus(IEnumerable<string> services)
        {
            if (services != null) foreach (string name in services) if (string.Equals(name, ViGEmService, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        // Do proprio dispositivo ate a raiz. No sem servico, ou ilegivel, fica de fora: ausencia nunca vira ViGEmBus.
        public static string[] Services(uint node)
        {
            var found = new List<string>(); var seen = new HashSet<uint>();
            while (seen.Count < MaxDepth && seen.Add(node))
            {
                var name = new StringBuilder(256); int type, size = name.Capacity * 2;
                if (CM_Get_DevNode_Registry_Property(node, ServiceProperty, out type, name, ref size, 0) == Success &&
                    name.Length > 0) found.Add(name.ToString());
                uint parent; if (CM_Get_Parent(out parent, node, 0) != Success) break;
                node = parent;
            }
            return found.ToArray();
        }
        // Nulo: pode abrir. O texto vai para o log uma vez por dispositivo.
        public static string Refusal(HidDevice device)
        { return device.FromViGEmBus ? "RECUSADO (DualSense criado no ViGEmBus, que nao e o fisico nem o do DSX)" : null; }

        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent, uint node, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_DevNode_Registry_PropertyW")]
        static extern int CM_Get_DevNode_Registry_Property(uint node, int property, out int type, StringBuilder buffer, ref int size, uint flags);
    }

    public static partial class Hid
    {
        // Caminhos USB/virtual usam "vid_054c&pid_0ce6"; os Bluetooth usam "vid&0002054c_pid&0ce6". Nulo: outro aparelho.
        public static string DualSenseKind(string path)
        {
            if (path.Contains("vid_054c&pid_0ce6") || path.Contains("vid_054c&pid_0df2")) return "USB";
            return path.Contains("vid&0002054c_pid&0ce6") || path.Contains("vid&0002054c_pid&0df2") ? "BT" : null;
        }
        public static string RemotePadKind(string path) { return path.Contains("vid_054c&pid_05c4") ? "DS4" : null; }
        public static List<HidDevice> FindDualSenses() { return Find(DualSenseKind); }
        // DualShock 4 fisico, ou de qualquer outro barramento, nunca entra.
        public static List<HidDevice> FindRemotePads() { return Find(RemotePadKind).FindAll(d => d.FromViGEmBus); }
    }
}
