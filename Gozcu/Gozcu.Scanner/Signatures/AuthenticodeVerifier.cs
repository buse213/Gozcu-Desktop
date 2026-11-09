using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Gozcu.Scanner.Models;
using Microsoft.Win32.SafeHandles;

namespace Gozcu.Scanner;

public sealed class AuthenticodeVerifier
{
    private const int NoSignature = unchecked((int)0x800B0100);
    private const uint FileChoice = 1;
    private const uint CatalogChoice = 2;
    private const uint VerifyState = 1;
    private const uint CloseState = 2;
    private const uint NoUi = 2;
    private const uint CacheOnly = 0x1000;
    private const uint CheckChainExceptRoot = 0x80;

    private static readonly Guid AuthenticodePolicy = new("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
    private static readonly SignatureResult Unknown = new(SignatureStatus.Unknown, null);

    public SignatureResult Verify(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return Unknown;

        try
        {
            using SafeFileHandle file = File.OpenHandle(path, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete);
            var fileInfo = new FileInfoData
            {
                Size = (uint)Marshal.SizeOf<FileInfoData>(),
                Path = path,
                Handle = file.DangerousGetHandle()
            };

            SignatureResult embedded = VerifyTrust(fileInfo, FileChoice);
            if (embedded.Status != SignatureStatus.NotSigned)
                return embedded;

            SignatureResult modernCatalog = VerifyCatalog(path, file, "SHA256");
            if (modernCatalog.Status == SignatureStatus.Valid)
                return modernCatalog;

            SignatureResult legacyCatalog = VerifyCatalog(path, file, "SHA1");
            if (legacyCatalog.Status == SignatureStatus.Valid)
                return legacyCatalog;

            if (modernCatalog.Status == SignatureStatus.Invalid)
                return modernCatalog;
            if (legacyCatalog.Status == SignatureStatus.Invalid)
                return legacyCatalog;

            return modernCatalog.Status == SignatureStatus.Unknown ? Unknown : legacyCatalog;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException)
        {
            return Unknown;
        }
    }

    private static SignatureResult VerifyCatalog(string path, SafeFileHandle file, string algorithm)
    {
        if (!CryptCATAdminAcquireContext2(out IntPtr admin, IntPtr.Zero, algorithm, IntPtr.Zero, 0))
            return Unknown;

        try
        {
            uint size = 0;
            if (!CryptCATAdminCalcHashFromFileHandle2(admin, file, ref size, null, 0) || size == 0)
                return Unknown;

            byte[] hash = new byte[size];
            if (!CryptCATAdminCalcHashFromFileHandle2(admin, file, ref size, hash, 0))
                return Unknown;

            IntPtr catalog = CryptCATAdminEnumCatalogFromHash(admin, hash, size, 0, IntPtr.Zero);
            if (catalog == IntPtr.Zero)
                return new SignatureResult(SignatureStatus.NotSigned, null);

            try
            {
                var info = new CatalogPathData { Size = (uint)Marshal.SizeOf<CatalogPathData>() };
                if (!CryptCATCatalogInfoFromContext(catalog, ref info, 0))
                    return Unknown;

                GCHandle pinnedHash = GCHandle.Alloc(hash, GCHandleType.Pinned);
                try
                {
                    var member = new CatalogMemberData
                    {
                        Size = (uint)Marshal.SizeOf<CatalogMemberData>(),
                        CatalogPath = info.Path,
                        MemberTag = Convert.ToHexString(hash.AsSpan(0, (int)size)),
                        MemberPath = path,
                        MemberFile = file.DangerousGetHandle(),
                        CalculatedHash = pinnedHash.AddrOfPinnedObject(),
                        CalculatedHashSize = size,
                        CatalogAdmin = admin
                    };
                    SignatureResult result = VerifyTrust(member, CatalogChoice);
                    return result.Status == SignatureStatus.NotSigned ? Unknown : result;
                }
                finally
                {
                    pinnedHash.Free();
                }
            }
            finally
            {
                CryptCATAdminReleaseCatalogContext(admin, catalog, 0);
            }
        }
        finally
        {
            CryptCATAdminReleaseContext(admin, 0);
        }
    }

    private static SignatureResult VerifyTrust<T>(T subject, uint choice) where T : struct
    {
        IntPtr subjectPointer = Marshal.AllocHGlobal(Marshal.SizeOf<T>());
        try
        {
            Marshal.StructureToPtr(subject, subjectPointer, false);
            try
            {
                var data = new TrustData
                {
                    Size = (uint)Marshal.SizeOf<TrustData>(),
                    UiChoice = NoUi,
                    UnionChoice = choice,
                    Subject = subjectPointer,
                    StateAction = VerifyState,
                    ProviderFlags = CacheOnly | CheckChainExceptRoot
                };
                Guid action = AuthenticodePolicy;
                try
                {
                    int result = WinVerifyTrust(new IntPtr(-1), ref action, ref data);
                    SignatureStatus status = result switch
                    {
                        0 => SignatureStatus.Valid,
                        NoSignature => SignatureStatus.NotSigned,
                        unchecked((int)0x80096010) or // TRUST_E_BAD_DIGEST
                        unchecked((int)0x80096004) or // TRUST_E_CERT_SIGNATURE
                        unchecked((int)0x800B0004) or // TRUST_E_SUBJECT_NOT_TRUSTED
                        unchecked((int)0x800B0101) or // CERT_E_EXPIRED
                        unchecked((int)0x800B0109) or // CERT_E_UNTRUSTEDROOT
                        unchecked((int)0x800B010A) or // CERT_E_CHAINING
                        unchecked((int)0x800B010C) or // CERT_E_REVOKED
                        unchecked((int)0x800B0111) => SignatureStatus.Invalid, // TRUST_E_EXPLICIT_DISTRUST
                        _ => SignatureStatus.Unknown
                    };
                    string? publisher = status is SignatureStatus.Valid or SignatureStatus.Invalid
                        ? ReadPublisher(data.StateData)
                        : null;
                    return new SignatureResult(status, publisher);
                }
                finally
                {
                    data.StateAction = CloseState;
                    WinVerifyTrust(new IntPtr(-1), ref action, ref data);
                }
            }
            finally
            {
                Marshal.DestroyStructure<T>(subjectPointer);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(subjectPointer);
        }
    }

    private static string? ReadPublisher(IntPtr state)
    {
        if (state == IntPtr.Zero)
            return null;

        IntPtr provider = WTHelperProvDataFromStateData(state);
        if (provider == IntPtr.Zero)
            return null;

        IntPtr signer = WTHelperGetProvSignerFromChain(provider, 0, false, 0);
        if (signer == IntPtr.Zero)
            return null;

        IntPtr providerCert = WTHelperGetProvCertFromChain(signer, 0);
        if (providerCert == IntPtr.Zero)
            return null;

        IntPtr certContext = Marshal.PtrToStructure<ProviderCertHeader>(providerCert).Context;
        if (certContext == IntPtr.Zero)
            return null;

        try
        {
            using var cert = new X509Certificate2(certContext);
            string publisher = cert.GetNameInfo(X509NameType.SimpleName, false);
            return string.IsNullOrWhiteSpace(publisher) ? null : publisher;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileInfoData
    {
        public uint Size;
        public string Path;
        public IntPtr Handle;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CatalogPathData
    {
        public uint Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string Path;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CatalogMemberData
    {
        public uint Size;
        public uint Version;
        public string CatalogPath;
        public string MemberTag;
        public string MemberPath;
        public IntPtr MemberFile;
        public IntPtr CalculatedHash;
        public uint CalculatedHashSize;
        public IntPtr CatalogContext;
        public IntPtr CatalogAdmin;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr Subject;
        public uint StateAction;
        public IntPtr StateData;
        public IntPtr UrlReference;
        public uint ProviderFlags;
        public uint UiContext;
        public IntPtr SignatureSettings;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProviderCertHeader
    {
        public uint Size;
        public IntPtr Context;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern IntPtr WTHelperProvDataFromStateData(IntPtr state);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern IntPtr WTHelperGetProvSignerFromChain(
        IntPtr provider, uint signerIndex, [MarshalAs(UnmanagedType.Bool)] bool counterSigner, uint counterSignerIndex);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern IntPtr WTHelperGetProvCertFromChain(IntPtr signer, uint certificateIndex);

    [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptCATAdminAcquireContext2(
        out IntPtr admin, IntPtr subsystem, string algorithm, IntPtr policy, uint flags);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern bool CryptCATAdminCalcHashFromFileHandle2(
        IntPtr admin, SafeFileHandle file, ref uint size, [Out] byte[]? hash, uint flags);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern IntPtr CryptCATAdminEnumCatalogFromHash(
        IntPtr admin, byte[] hash, uint size, uint flags, IntPtr previous);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern bool CryptCATCatalogInfoFromContext(IntPtr catalog, ref CatalogPathData info, uint flags);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern bool CryptCATAdminReleaseCatalogContext(IntPtr admin, IntPtr catalog, uint flags);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern bool CryptCATAdminReleaseContext(IntPtr admin, uint flags);
}
