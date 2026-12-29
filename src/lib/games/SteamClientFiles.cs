// O steam.exe instalado, so leitura (ADR 0124): assinatura digital valida da Valve e os tres nomes que o canal rapido usa.
// Unica escrita: a prova do canal, uma linha com o SHA-256, em settings\steam-canal.txt. Nada e gravado na Steam ou no Registro.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace XGBP.Games
{
    public sealed class SteamClientFiles : ISteamClientFiles
    {
        public const string Publisher = "Valve Corp.";
        const long MaxBytes = 64L * 1024 * 1024;
        // Nomes que o canal usa; sem eles, a barra segue pelo protocolo.
        static readonly string[] Marks = { "Global\\Valve_SteamIPC_Class\0", "TempAppCmdLine\0", "SteamPID\0" };
        readonly string proof;
        public static string DefaultProof
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XGB_P", "settings", "steam-canal.txt"); }
        }
        public SteamClientFiles(string proof) { this.proof = proof; }

        public bool Stamp(string path, out long length, out long ticks)
        {
            length = ticks = 0;
            try
            {
                var file = new FileInfo(path); if (!file.Exists) return false;
                length = file.Length; ticks = file.LastWriteTimeUtc.Ticks; return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (ArgumentException) { return false; }
        }
        public string Inspect(string path, out string sha256)
        {
            sha256 = null;
            try
            {
                if (!string.Equals(Path.GetFileName(path), "steam.exe", StringComparison.OrdinalIgnoreCase)) return "programa nao e a Steam";
                byte[] bytes;
                using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (input.Length <= 0 || input.Length > MaxBytes) return "tamanho inesperado do steam.exe";
                    bytes = new byte[input.Length]; int read = 0;
                    while (read < bytes.Length) { int n = input.Read(bytes, read, bytes.Length - read); if (n <= 0) return "steam.exe incompleto"; read += n; }
                }
                using (var sha = SHA256.Create()) sha256 = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
                if (!HasChannel(bytes)) return "esta Steam nao tem o canal conhecido";
                return Signed(path) ? null : "assinatura da Valve nao confirmada";
            }
            catch (IOException) { return "steam.exe ilegivel"; }
            catch (UnauthorizedAccessException) { return "steam.exe ilegivel"; }
        }
        public static bool HasChannel(byte[] bytes)
        {
            string text = Encoding.GetEncoding(28591).GetString(bytes); // um caractere por byte
            foreach (string mark in Marks) if (text.IndexOf(mark, StringComparison.Ordinal) < 0) return false;
            return true;
        }
        // Cadeia e integridade pelo Windows, sem janela e sem rede; depois, o nome de quem assinou.
        public static bool Signed(string path)
        {
            try
            {
                if (!Trusted(path)) return false;
                using (var signer = new X509Certificate2(X509Certificate.CreateFromSignedFile(path)))
                    return signer.GetNameInfo(X509NameType.SimpleName, false) == Publisher;
            }
            catch (CryptographicException) { return false; }
        }

        public string LoadProof()
        {
            try { return File.Exists(proof) && new FileInfo(proof).Length <= 256 ? File.ReadAllText(proof).Trim() : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
        public void SaveProof(string sha256)
        {
            if (sha256 == null) { if (File.Exists(proof)) File.Delete(proof); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(proof)); File.WriteAllText(proof, sha256);
        }

        static bool Trusted(string path)
        {
            const uint NoInterface = 2, FileChoice = 1, Verify = 1, Close = 2, NoRevocation = 0x10, CacheOnly = 0x1000;
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
            var file = new TrustFile { Size = (uint)Marshal.SizeOf(typeof(TrustFile)), Path = path };
            IntPtr info = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(TrustFile)));
            try
            {
                Marshal.StructureToPtr(file, info, false);
                var data = new TrustData { Size = (uint)Marshal.SizeOf(typeof(TrustData)), Interface = NoInterface, Union = FileChoice, File = info,
                    State = Verify, Flags = NoRevocation | CacheOnly };
                int result = WinVerifyTrust(new IntPtr(-1), ref action, ref data);
                data.State = Close; WinVerifyTrust(new IntPtr(-1), ref action, ref data);
                return result == 0;
            }
            finally { Marshal.DestroyStructure(info, typeof(TrustFile)); Marshal.FreeHGlobal(info); }
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct TrustFile { public uint Size; [MarshalAs(UnmanagedType.LPWStr)] public string Path; public IntPtr Handle, KnownSubject; }
        [StructLayout(LayoutKind.Sequential)]
        struct TrustData
        {
            public uint Size; public IntPtr PolicyData, SipData; public uint Interface, Revocation, Union; public IntPtr File;
            public uint State; public IntPtr StateHandle, Url; public uint Flags, Context; public IntPtr Signature;
        }
        [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
    }
}
