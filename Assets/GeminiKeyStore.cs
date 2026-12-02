#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System;
using System.Runtime.InteropServices;
using FILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;

internal static class GeminiKeyStore
{
    private const string Target = "munzCooperation/streamer/GeminiApiKey";
    private const uint GenericCredential = 1;
    private const uint PersistOnThisComputer = 2;
    private const int NotFound = 1168;
    private const int MaximumBlobSize = 2560;

    public static bool TryLoad(out string key)
    {
        key = null;
        if (!CredRead(Target, GenericCredential, 0, out IntPtr buffer))
            return Marshal.GetLastWin32Error() == NotFound;

        try
        {
            Credential entry = Marshal.PtrToStructure<Credential>(buffer);
            if (entry.Blob == IntPtr.Zero || entry.BlobSize <= 0 || entry.BlobSize > MaximumBlobSize
                || entry.BlobSize % sizeof(char) != 0)
                return false;

            key = Marshal.PtrToStringUni(entry.Blob, entry.BlobSize / sizeof(char));
            return true;
        }
        finally
        {
            CredFree(buffer);
        }
    }

    public static bool TrySave(string key)
    {
        if (key.Length > MaximumBlobSize / sizeof(char))
            return false;

        IntPtr blob = Marshal.StringToHGlobalUni(key);
        try
        {
            var entry = new Credential
            {
                Type = GenericCredential,
                TargetName = Target,
                BlobSize = key.Length * sizeof(char),
                Blob = blob,
                Persist = PersistOnThisComputer
            };
            return CredWrite(ref entry, 0);
        }
        finally
        {
            Marshal.ZeroFreeGlobalAllocUnicode(blob);
        }
    }

    public static bool TryRemove() => CredDelete(Target, GenericCredential, 0)
        || Marshal.GetLastWin32Error() == NotFound;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public IntPtr Comment;
        public FILETIME LastWritten;
        public int BlobSize;
        public IntPtr Blob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public IntPtr TargetAlias;
        public IntPtr UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool CredWrite(ref Credential credential, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool CredDelete(string target, uint type, uint flags);

    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern void CredFree(IntPtr credential);
}
#endif
