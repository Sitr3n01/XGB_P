// Quem abriu cada porta UDP (ADR 0121), pela tabela do Windows: somente leitura, sem administrador e sem trafego.
// Serve para saber se o Sunshine tem uma sessao aberta: ele so abre as portas de video e controle enquanto ha sessao.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace XGBP.RemotePlay
{
    public static class UdpOwners
    {
        const int OwnerPidTable = 1, InsufficientBuffer = 122, MaxBytes = 8 * 1024 * 1024;
        // Processos com a porta aberta em IPv4 ou IPv6. Nulo: o Windows nao informou; nunca vira "ninguem".
        public static HashSet<int> Of(int port)
        {
            var owners = new HashSet<int>();
            return Collect(2, 12, 4, 8, port, owners) && Collect(23, 28, 20, 24, port, owners) ? owners : null; // AF_INET e AF_INET6
        }
        // Linha IPv4: endereco, porta, pid (12 bytes). IPv6: endereco de 16 bytes, escopo, porta, pid (28 bytes).
        static bool Collect(int family, int rowSize, int portOffset, int pidOffset, int port, HashSet<int> owners)
        {
            int size = 0, result = GetExtendedUdpTable(IntPtr.Zero, ref size, false, family, OwnerPidTable, 0);
            // A tabela pode crescer entre as duas chamadas.
            for (int attempt = 0; attempt < 4 && result == InsufficientBuffer; attempt++)
            {
                if (size <= 0 || size > MaxBytes) return false;
                int allocated = size; IntPtr buffer = Marshal.AllocHGlobal(allocated);
                try
                {
                    result = GetExtendedUdpTable(buffer, ref size, false, family, OwnerPidTable, 0);
                    if (result != 0) continue;
                    int count = Marshal.ReadInt32(buffer);
                    if (count < 0 || 4 + (long)count * rowSize > allocated) return false;
                    for (int i = 0; i < count; i++)
                    {
                        int row = 4 + i * rowSize;
                        // Porta em ordem de rede nos dois primeiros bytes do campo.
                        int found = Marshal.ReadByte(buffer, row + portOffset) << 8 | Marshal.ReadByte(buffer, row + portOffset + 1);
                        if (found == port) owners.Add(Marshal.ReadInt32(buffer, row + pidOffset));
                    }
                    return true;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            return result == 0; // sem nenhuma porta UDP aberta nesta familia
        }
        [DllImport("iphlpapi.dll")]
        static extern int GetExtendedUdpTable(IntPtr table, ref int size, bool order, int family, int tableClass, uint reserved);
    }
}
