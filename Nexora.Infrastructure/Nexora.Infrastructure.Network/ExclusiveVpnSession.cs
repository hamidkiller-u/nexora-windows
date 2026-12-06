using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;

namespace Nexora.Infrastructure.Network;

/// <summary>Disconnects Windows-managed RAS VPN sessions. Never closes a process or removes an adapter.</summary>
public static class ExclusiveVpnSession
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RasConnection
    {
        public uint Size;
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 17)] public string DeviceType;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 129)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Phonebook;
        public uint SubEntry;
        public Guid Entry;
        public uint Flags;
        public long Luid;
        public Guid Correlation;
    }
    [DllImport("rasapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RasEnumConnectionsW")]
    private static extern uint Enumerate(IntPtr entries, ref uint bytes, out uint count);
    [DllImport("rasapi32.dll", EntryPoint = "RasHangUpW")]
    private static extern uint HangUp(IntPtr connection);

    public static Task DisconnectOthersAsync(IAppLogger logger, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int size = Marshal.SizeOf<RasConnection>();
        uint bytes = (uint)size;
        IntPtr buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.WriteInt32(buffer, size);
            uint result = Enumerate(buffer, ref bytes, out uint count);
            if (result == 603)
            {
                Marshal.FreeHGlobal(buffer); buffer = IntPtr.Zero;
                if (bytes > 1024 * 1024) return Task.CompletedTask;
                buffer = Marshal.AllocHGlobal((int)bytes); Marshal.WriteInt32(buffer,size);
                result = Enumerate(buffer,ref bytes,out count);
            }
            if (result != 0) { logger.Log(LogLevel.Debug,"Windows VPN sessions could not be enumerated."); return Task.CompletedTask; }
            for (int index = 0; index < Math.Min(count, bytes / size); index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var session = Marshal.PtrToStructure<RasConnection>(IntPtr.Add(buffer,index * size));
                // Limit replacement to VPN entries; never hang up dial-up/modem connections.
                if (!string.Equals(session.DeviceType,"vpn",StringComparison.OrdinalIgnoreCase)) continue;
                if (HangUp(session.Handle) == 0) logger.Log(LogLevel.Information,"Disconnected a Windows-managed VPN session for replacement.");
            }
        }
        finally { if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer); }
        return Task.CompletedTask;
    }
}
