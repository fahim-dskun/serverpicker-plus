using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace ServerPickerX.Services.Routing;

// Windows SDK evntrace.h, evntcons.h. Only 64-bit Windows is packaged.
internal static class KernelNetwork
{
    private const uint ProcessTraceModeRealTime = 0x00000100;
    private const uint ProcessTraceModeEventRecord = 0x10000000;
    private static readonly Guid Provider = new("7dd42a49-5329-4832-8dfd-43d979153a88");
    private delegate void EventCallback(IntPtr record);

    [StructLayout(LayoutKind.Explicit, Size = 448)]
    private struct TraceLog
    {
        [FieldOffset(8)] public IntPtr LoggerName;
        [FieldOffset(28)] public uint Mode;
        [FieldOffset(424)] public IntPtr EventRecordCallback;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern uint StartTraceW(out ulong session, string name, IntPtr settings);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ControlTraceW(ulong session, string name, IntPtr settings, int code);
    [DllImport("advapi32.dll")]
    private static extern uint EnableTraceEx2(ulong session, in Guid provider, uint control, byte level, ulong any, ulong all, uint timeout, IntPtr options);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern ulong OpenTraceW(ref TraceLog log);
    [DllImport("advapi32.dll")]
    private static extern uint ProcessTrace(ref ulong handle, int count, IntPtr start, IntPtr end);
    [DllImport("advapi32.dll")]
    private static extern uint CloseTrace(ulong handle);
    [DllImport("kernel32.dll")]
    private static extern SafeProcessHandle OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, int flags, StringBuilder path, ref int length);

    private static string? Image(int pid)
    {
        using var handle = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
        int capacity = 1024;
        var path = new StringBuilder(capacity);
        return !handle.IsInvalid && QueryFullProcessImageNameW(handle, 0, path, ref capacity) ? path.ToString() : null;
    }

    private static void Check(uint status)
    {
        if (status != 0) throw new Win32Exception((int)status);
    }

    public static void Listen(RelayMonitor monitor, CancellationToken token)
    {
        if (IntPtr.Size != 8) throw new PlatformNotSupportedException();
        const string name = "ServerPickerPlus.Route.v1";
        var props = Marshal.AllocHGlobal(1024);
        var logger = Marshal.StringToHGlobalUni(name);
        EventCallback callback = record =>
        {
            try
            {
                int id = Marshal.ReadInt16(record, 40);
                if (id is not (42 or 43) || Marshal.ReadInt16(record, 86) < 20 ||
                    Marshal.PtrToStructure<Guid>(record + 24) != Provider) return;
                var header = new byte[20];
                Marshal.Copy(Marshal.ReadIntPtr(record, 96), header, 0, header.Length);
                monitor.Observe(id, header, Image);
            }
            catch (Exception) { /* Never unwind into the ETW consumer. */ }
        };
        try
        {
            void Initialize()
            {
                Marshal.Copy(new byte[1024], 0, props, 1024);
                Marshal.WriteInt32(props, 0, 1024);
                Marshal.WriteInt32(props, 44, 0x20000); // WNODE_FLAG_TRACED_GUID
                Marshal.WriteInt32(props, 64, 0x100); // real time only
                Marshal.WriteInt32(props, 68, 1);
                Marshal.WriteInt32(props, 116, 120);
            }
            Initialize();
            var status = StartTraceW(out ulong session, name, props);
            if (status == 183) // stale private session name after an unclean exit
            {
                Check(ControlTraceW(0, name, props, 1));
                Initialize();
                status = StartTraceW(out session, name, props);
            }
            Check(status);
            try
            {
                Check(EnableTraceEx2(session, Provider, 1, 4, 0x10, 0, 0, 0));
                var log = new TraceLog { LoggerName = logger, Mode = ProcessTraceModeRealTime | ProcessTraceModeEventRecord, EventRecordCallback = Marshal.GetFunctionPointerForDelegate(callback) };
                ulong handle = OpenTraceW(ref log);
                if (handle == ulong.MaxValue) throw new Win32Exception(Marshal.GetLastWin32Error());
                try
                {
                    using var cancel = token.Register(() => CloseTrace(handle));
                    uint result = ProcessTrace(ref handle, 1, 0, 0);
                    if (!token.IsCancellationRequested) Check(result);
                }
                finally { if (!token.IsCancellationRequested) CloseTrace(handle); }
            }
            finally { ControlTraceW(session, name, props, 1); }
        }
        finally
        {
            GC.KeepAlive(callback);
            Marshal.FreeHGlobal(props);
            Marshal.FreeHGlobal(logger);
        }
    }
}
