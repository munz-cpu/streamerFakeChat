using System;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System.Runtime.InteropServices;
using FILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;
#else
using System.Collections.Generic;
#endif

internal static class AiKeyStore
{
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
    private const string TargetPrefix = "munzCooperation/streamer/AiApiKey/";
    private const string LegacyGeminiTarget = "munzCooperation/streamer/GeminiApiKey";
    private const uint GenericCredential = 1;
    private const uint PersistOnThisComputer = 2;
    private const int NotFound = 1168;
    private const int MaximumBlobSize = 2560;

    public static bool IsPersistentSupported => true;

    public static bool HasKey(AiProviderKind provider)
    {
        return TryLoad(provider, out string key) && !string.IsNullOrEmpty(key);
    }

    public static bool TryLoad(AiProviderKind provider, out string key)
    {
        if (!TryReadTarget(TargetFor(provider), out key, out bool found))
            return false;
        if (found)
            return true;

        // Keep existing Gemini keys stored by previous versions working seamlessly.
        if (provider == AiProviderKind.Gemini)
            return TryReadTarget(LegacyGeminiTarget, out key, out _);

        return true;
    }

    public static bool TrySave(AiProviderKind provider, string key)
    {
        if (string.IsNullOrEmpty(key) || key.Length > MaximumBlobSize / sizeof(char))
            return false;

        string target = TargetFor(provider);
        IntPtr blob = Marshal.StringToHGlobalUni(key);
        try
        {
            var entry = new Credential
            {
                Type = GenericCredential,
                TargetName = target,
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

    public static bool TryRemove(AiProviderKind provider)
    {
        bool removed = DeleteTarget(TargetFor(provider));
        if (provider == AiProviderKind.Gemini)
            removed &= DeleteTarget(LegacyGeminiTarget);
        return removed;
    }

    private static string TargetFor(AiProviderKind provider) => TargetPrefix + provider;

    private static bool TryReadTarget(string target, out string key, out bool found)
    {
        key = null;
        found = false;
        if (!CredRead(target, GenericCredential, 0, out IntPtr buffer))
            return Marshal.GetLastWin32Error() == NotFound;

        try
        {
            Credential entry = Marshal.PtrToStructure<Credential>(buffer);
            if (entry.Blob == IntPtr.Zero || entry.BlobSize <= 0 || entry.BlobSize > MaximumBlobSize
                || entry.BlobSize % sizeof(char) != 0)
                return false;

            key = Marshal.PtrToStringUni(entry.Blob, entry.BlobSize / sizeof(char));
            found = true;
            return true;
        }
        finally
        {
            CredFree(buffer);
        }
    }

    private static bool DeleteTarget(string target) =>
        CredDelete(target, GenericCredential, 0) || Marshal.GetLastWin32Error() == NotFound;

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
#else
    private static readonly Dictionary<AiProviderKind, string> SessionKeys = new Dictionary<AiProviderKind, string>();

    public static bool IsPersistentSupported => false;

    public static bool HasKey(AiProviderKind provider) =>
        SessionKeys.TryGetValue(provider, out string key) && !string.IsNullOrEmpty(key);

    public static bool TryLoad(AiProviderKind provider, out string key)
    {
        SessionKeys.TryGetValue(provider, out key);
        return true;
    }

    public static bool TrySave(AiProviderKind provider, string key)
    {
        if (string.IsNullOrEmpty(key))
            return false;
        SessionKeys[provider] = key;
        return true;
    }

    public static bool TryRemove(AiProviderKind provider)
    {
        SessionKeys.Remove(provider);
        return true;
    }
#endif
}
