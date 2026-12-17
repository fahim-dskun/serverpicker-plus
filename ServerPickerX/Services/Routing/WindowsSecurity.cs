using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;

namespace ServerPickerX.Services.Routing;

[SupportedOSPlatform("windows")]
internal static class WindowsSecurity
{
    internal static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ServerPickerPlus-Routing");
    private static readonly SecurityIdentifier Admins = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier SystemAccount = new(WellKnownSidType.LocalSystemSid, null);

    private static bool Trusted(IdentityReference? sid) => Admins.Equals(sid) || SystemAccount.Equals(sid);
    internal static void CheckPrivate(FileSystemInfo info)
    {
        // DirectoryInfo caches the missing state from the pre-create Exists check.
        info.Refresh();
        if (!info.Exists || info.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new UnauthorizedAccessException();
        FileSystemSecurity acl = info is DirectoryInfo dir ? dir.GetAccessControl() : ((FileInfo)info).GetAccessControl();
        var rules = acl.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
        if (!Trusted(acl.GetOwner(typeof(SecurityIdentifier))) || rules.Any(r => !Trusted(r.IdentityReference)) ||
            rules.Count != 2 || new[] { Admins, SystemAccount }.Any(id => !rules.Any(r =>
                r.IdentityReference.Equals(id) && r.AccessControlType == AccessControlType.Allow &&
                r.FileSystemRights.HasFlag(FileSystemRights.FullControl))))
            throw new UnauthorizedAccessException("Unsafe routing permissions.");
    }

    internal static void Write(string path, byte[] bytes)
    {
        var dir = new DirectoryInfo(Root);
        if (!dir.Exists)
        {
            var acl = new DirectorySecurity();
            acl.SetOwner(Admins);
            acl.SetAccessRuleProtection(true, false);
            foreach (var sid in new[] { Admins, SystemAccount })
                acl.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            dir.Create(acl);
        }
        CheckPrivate(dir);
        var file = new FileInfo(path);
        if (file.DirectoryName != Root) throw new UnauthorizedAccessException();
        var security = new FileSecurity();
        security.SetOwner(Admins);
        security.SetAccessRuleProtection(true, false);
        foreach (var sid in new[] { Admins, SystemAccount })
            security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, AccessControlType.Allow));
        using var stream = file.Create(FileMode.CreateNew, FileSystemRights.Write, FileShare.Read, 4096, FileOptions.None, security);
        CheckPrivate(file);
        stream.Write(bytes);
        stream.Flush(true);
    }

    internal static string Saved => Path.Combine(Root, $"warp-{WindowsIdentity.GetCurrent().User!.Value}.dat");
    private static readonly byte[] Salt = Encoding.UTF8.GetBytes("ServerPickerPlus.Warp.v1");

    internal static byte[] Protect(WireProfile profile)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(profile.ProfileText());
        try { return ProtectedData.Protect(bytes, Salt, DataProtectionScope.CurrentUser); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    internal static WireProfile Unprotect(byte[] encrypted)
    {
        byte[] bytes = ProtectedData.Unprotect(encrypted, Salt, DataProtectionScope.CurrentUser);
        try { return WireProfile.Parse(WarpProfileGenerator.Name, Encoding.UTF8.GetString(bytes)); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    internal static WireProfile? Load()
    {
        if (!File.Exists(Saved)) return null;
        CheckPrivate(new DirectoryInfo(Root));
        var file = new FileInfo(Saved);
        CheckPrivate(file);
        if (file.Length > 65536) throw new InvalidDataException();
        return Unprotect(File.ReadAllBytes(Saved));
    }

    internal static void Delete(string path)
    {
        if (!File.Exists(path)) return;
        CheckPrivate(new DirectoryInfo(Root));
        CheckPrivate(new FileInfo(path));
        File.Delete(path);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTrust { public uint Size; public IntPtr Path, File, Subject; }
    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public IntPtr Policy, Client;
        public uint Ui, Revocation, Choice;
        public IntPtr File;
        public uint Action;
        public IntPtr State, Url;
        public uint Flags, Context;
        public IntPtr Signature;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr window, in Guid action, ref TrustData data);

    [DllImport("wintrust.dll")] private static extern IntPtr WTHelperProvDataFromStateData(IntPtr state);
    [DllImport("wintrust.dll")] private static extern IntPtr WTHelperGetProvSignerFromChain(IntPtr data, uint index, int counterSigner, uint counterIndex);
    [DllImport("wintrust.dll")] private static extern IntPtr WTHelperGetProvCertFromChain(IntPtr signer, uint index);

    // Reject writable PATH entries even if they contain a genuine copy of the EXE.
    // A writable sibling directory would also let an untrusted user supply DLLs.
    private static bool SafeInstallLocation(FileInfo file)
    {
        var installer = new SecurityIdentifier("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");
        bool Allowed(IdentityReference? sid) => Trusted(sid) || installer.Equals(sid);
        const FileSystemRights modify = FileSystemRights.Write | FileSystemRights.Delete |
            FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        for (FileSystemInfo? info = file; info != null; info = (info as DirectoryInfo)?.Parent ?? (info as FileInfo)?.Directory)
        {
            if (info is DirectoryInfo { Parent: null }) break;
            if (info.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
            FileSystemSecurity acl = info is DirectoryInfo dir ? dir.GetAccessControl() : file.GetAccessControl();
            if (!Allowed(acl.GetOwner(typeof(SecurityIdentifier)))) return false;
            foreach (FileSystemAccessRule rule in acl.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                if (rule.AccessControlType == AccessControlType.Allow &&
                    !rule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly) &&
                    (rule.FileSystemRights & modify) != 0 && !Allowed(rule.IdentityReference)) return false;
        }
        return true;
    }

    internal static string? Winget()
    {
        string apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
        return Directory.EnumerateDirectories(apps, "Microsoft.DesktopAppInstaller_*__8wekyb3d8bbwe")
            .OrderDescending().Select(dir => Path.Combine(dir, "winget.exe"))
            .FirstOrDefault(path => SignedBy(path, "Microsoft Corporation"));
    }

    internal static bool SignedBy(string path, string publisher)
    {
        if (!File.Exists(path) || path.StartsWith(@"\\", StringComparison.Ordinal)) return false;
        if (!SafeInstallLocation(new FileInfo(path))) return false;
        var file = new FileTrust { Size = (uint)Marshal.SizeOf<FileTrust>(), Path = Marshal.StringToCoTaskMemUni(path) };
        var data = new TrustData { Size = (uint)Marshal.SizeOf<TrustData>(), File = Marshal.AllocHGlobal((int)file.Size),
            Ui = 2, Choice = 1, Action = 1, Flags = 0x1000 }; // Authenticode, no interactive prompts or network fetches
        var action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        try
        {
            Marshal.StructureToPtr(file, data.File, false);
            if (WinVerifyTrust(-1, action, ref data) != 0 || data.State == 0) return false;
            // Read the actual chain that WinVerifyTrust accepted, including timestamp validation.
            var provider = WTHelperProvDataFromStateData(data.State);
            var signer = provider == 0 ? 0 : WTHelperGetProvSignerFromChain(provider, 0, 0, 0);
            var leaf = signer == 0 ? 0 : WTHelperGetProvCertFromChain(signer, 0);
            if (leaf == 0) return false;
            var context = Marshal.ReadIntPtr(leaf, IntPtr.Size);
            if (context == 0) return false;
            byte[] encoded = new byte[Marshal.ReadInt32(context, IntPtr.Size * 2)];
            Marshal.Copy(Marshal.ReadIntPtr(context, IntPtr.Size), encoded, 0, encoded.Length);
            using var cert = X509CertificateLoader.LoadCertificate(encoded);
            return cert.GetNameInfo(X509NameType.SimpleName, false) == publisher;
        }
        catch (CryptographicException) { return false; }
        finally
        {
            if (data.State != 0) { data.Action = 2; WinVerifyTrust(-1, action, ref data); }
            Marshal.FreeHGlobal(data.File);
            Marshal.FreeCoTaskMem(file.Path);
        }
    }
}
