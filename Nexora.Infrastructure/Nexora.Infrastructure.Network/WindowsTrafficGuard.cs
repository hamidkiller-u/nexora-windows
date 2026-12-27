using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Nexora.Infrastructure.Network;

// The permits rank above the block inside this sublayer. Windows Firewall and
// other providers can still enforce their own policy on permitted traffic.
internal sealed unsafe class WindowsTrafficGuard : IDisposable
{
    private const uint DynamicSession = 1;
    private const uint RpcAuthWinNt = 10;
    private const uint Block = 0x1001, Permit = 0x1002, ClearActionRight = 8;
    private const uint UInt8 = 1, UInt32 = 3, UInt64 = 4, ByteBlob = 12;
    private const uint Equal = 0, FlagsAllSet = 6, IsLoopback = 1;

    private static readonly Guid[] ConnectLayers =
    {
        new("c38d57d1-05a7-4c33-904f-7fbceee60e82"),
        new("4a72393b-319f-44bc-84c3-ba54dcb3b6b4")
    };
    private static readonly Guid AppId = new("d78e1e87-8644-4ea5-9437-d809ecefc971");
    private static readonly Guid InterfaceLuid = new("4cd62a49-59c3-4969-b7f3-bda5d32890a4");
    private static readonly Guid Flags = new("632ce23b-5167-435c-86d7-e903684aa80c");
    private static readonly Guid SublayerKey = new("d6a511a6-acb4-4d64-9e45-ebfcbc36276e");

    private readonly EngineHandle _engine;
    private readonly List<ulong> _interfaceFilters = new();

    internal WindowsTrafficGuard(IReadOnlyList<string> programs)
    {
        string[] paths = programs.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (paths.Length == 0) throw new IOException("No VPN core was found for the traffic guard.");
        fixed (char* name = "Nexora kill switch")
        {
            var session = new Session { Display = new DisplayData { Name = (IntPtr)name },
                Flags = DynamicSession, TransactionTimeout = 3000 };
            Check(FwpmEngineOpen0(null, RpcAuthWinNt, IntPtr.Zero, in session, out _engine));
        }
        try
        {
            InTransaction(() =>
            {
                fixed (char* name = "Nexora outbound protection")
                {
                    var layer = new Sublayer { Key = SublayerKey, Weight = ushort.MaxValue,
                        Display = new DisplayData { Name = (IntPtr)name } };
                    Check(FwpmSubLayerAdd0(_engine, in layer, IntPtr.Zero));
                }
                foreach (var key in ConnectLayers)
                {
                    Add(key, Block, 0, null);
                    var loopback = new Condition { Field = Flags, Match = FlagsAllSet, Value = new(UInt32, IsLoopback) };
                    Add(key, Permit, 15, &loopback);
                    foreach (string path in paths)
                    {
                        Check(FwpmGetAppIdFromFileName0(path, out IntPtr appId));
                        try
                        {
                            var program = new Condition { Field = AppId, Match = Equal, Value = new(ByteBlob, (nuint)appId) };
                            Add(key, Permit, 15, &program);
                        }
                        finally { FwpmFreeMemory0(ref appId); }
                    }
                }
            });
        }
        catch
        {
            _engine.Dispose();
            throw;
        }
    }

    internal void AllowInterface(Guid? interfaceId)
    {
        ulong luid = 0;
        if (interfaceId is { } id) Check(ConvertInterfaceGuidToLuid(in id, out luid));
        var added = new List<ulong>();
        InTransaction(() =>
        {
            foreach (var existing in _interfaceFilters) Check(FwpmFilterDeleteById0(_engine, existing));
            if (interfaceId == null) return;
            ulong identifier = luid;
            var adapter = new Condition { Field = InterfaceLuid, Match = Equal, Value = new(UInt64, (nuint)(&identifier)) };
            foreach (var layer in ConnectLayers) added.Add(Add(layer, Permit, 15, &adapter));
        });
        _interfaceFilters.Clear();
        _interfaceFilters.AddRange(added);
    }

    private ulong Add(Guid layer, uint action, byte weight, Condition* condition)
    {
        var filter = new Filter
        {
            Flags = action == Block ? ClearActionRight : 0,
            LayerKey = layer,
            SublayerKey = SublayerKey,
            Weight = new(UInt8, weight),
            ConditionCount = condition == null ? 0u : 1u,
            Conditions = condition,
            Action = new ActionInfo { Type = action }
        };
        fixed (char* name = "Nexora outbound traffic")
        {
            filter.Display = new DisplayData { Name = (IntPtr)name };
            Check(FwpmFilterAdd0(_engine, in filter, IntPtr.Zero, out ulong id));
            return id;
        }
    }

    private void InTransaction(Action action)
    {
        Check(FwpmTransactionBegin0(_engine, 0));
        try
        {
            action();
            Check(FwpmTransactionCommit0(_engine));
        }
        catch
        {
            FwpmTransactionAbort0(_engine);
            throw;
        }
    }

    private static void Check(uint status)
    {
        if (status != 0) throw new Win32Exception(unchecked((int)status));
    }

    public void Dispose() => _engine.Dispose();

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayData { public IntPtr Name, Description; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { public uint Size; public IntPtr Data; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Session
    {
        public Guid Key;
        public DisplayData Display;
        public uint Flags, TransactionTimeout, ProcessId;
        public IntPtr Sid, Username;
        public int KernelMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Sublayer
    {
        public Guid Key;
        public DisplayData Display;
        public uint Flags;
        public IntPtr Provider;
        public Blob ProviderData;
        public ushort Weight;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Value(uint type, nuint data)
    {
        public readonly uint Type = type;
        public readonly nuint Data = data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Condition { public Guid Field; public uint Match; public Value Value; }

    [StructLayout(LayoutKind.Sequential)]
    private struct ActionInfo { public uint Type; public Guid Key; }

    [StructLayout(LayoutKind.Explicit)]
    private struct FilterContext
    {
        [FieldOffset(0)] public ulong Raw;
        [FieldOffset(0)] public Guid Provider;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Filter
    {
        public Guid Key;
        public DisplayData Display;
        public uint Flags;
        public IntPtr Provider;
        public Blob ProviderData;
        public Guid LayerKey, SublayerKey;
        public Value Weight;
        public uint ConditionCount;
        public Condition* Conditions;
        public ActionInfo Action;
        public FilterContext Context;
        public IntPtr Reserved;
        public ulong Id;
        public Value EffectiveWeight;
    }

    private sealed class EngineHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public EngineHandle() : base(true) { }
        protected override bool ReleaseHandle() => FwpmEngineClose0(handle) == 0;
    }

    [DllImport("iphlpapi.dll")]
    private static extern uint ConvertInterfaceGuidToLuid(in Guid id, out ulong luid);

    [DllImport("fwpuclnt.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint FwpmEngineOpen0(string? server, uint authentication, IntPtr identity, in Session session, out EngineHandle engine);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmEngineClose0(IntPtr engine);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmSubLayerAdd0(EngineHandle engine, in Sublayer sublayer, IntPtr security);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmFilterAdd0(EngineHandle engine, in Filter filter, IntPtr security, out ulong id);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmFilterDeleteById0(EngineHandle engine, ulong id);

    [DllImport("fwpuclnt.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint FwpmGetAppIdFromFileName0(string path, out IntPtr appId);

    [DllImport("fwpuclnt.dll")]
    private static extern void FwpmFreeMemory0(ref IntPtr memory);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmTransactionBegin0(EngineHandle engine, uint flags);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmTransactionCommit0(EngineHandle engine);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmTransactionAbort0(EngineHandle engine);
}
