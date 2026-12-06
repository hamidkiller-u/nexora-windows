using System;
using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Microsoft.Win32.SafeHandles;

namespace Nexora.Infrastructure.Vpn;

internal sealed class Win32JobObject : IDisposable
{
	private struct JobObjectBasicLimitInformation
	{
		public long PerProcessUserTimeLimit;

		public long PerJobUserTimeLimit;

		public uint LimitFlags;

		public nuint MinimumWorkingSetSize;

		public nuint MaximumWorkingSetSize;

		public uint ActiveProcessLimit;

		public nuint Affinity;

		public uint PriorityClass;

		public uint SchedulingClass;
	}

	private struct IoCounters
	{
		public ulong ReadOperationCount;

		public ulong WriteOperationCount;

		public ulong OtherOperationCount;

		public ulong ReadTransferCount;

		public ulong WriteTransferCount;

		public ulong OtherTransferCount;
	}

	private struct JobObjectExtendedLimitInformationStruct
	{
		public JobObjectBasicLimitInformation BasicLimitInformation;

		public IoCounters IoInfo;

		public nuint ProcessMemoryLimit;

		public nuint JobMemoryLimit;

		public nuint PeakProcessMemoryUsed;

		public nuint PeakJobMemoryUsed;
	}

	private const int JobObjectExtendedLimitInformation = 9;

	private const uint JobObjectLimitKillOnJobClose = 8192u;

	private readonly SafeFileHandle _handle;

	private bool _disposed;

	public Win32JobObject()
	{
		nint num = CreateJobObject(IntPtr.Zero, null);
		if (num == IntPtr.Zero)
		{
			throw new InvalidOperationException($"CreateJobObject failed with Win32 error {Marshal.GetLastWin32Error()}.");
		}
		_handle = new SafeFileHandle(num, ownsHandle: true);
		JobObjectExtendedLimitInformationStruct structure = new JobObjectExtendedLimitInformationStruct
		{
			BasicLimitInformation = new JobObjectBasicLimitInformation
			{
				LimitFlags = 8192u
			}
		};
		int num2 = Marshal.SizeOf<JobObjectExtendedLimitInformationStruct>();
		nint num3 = Marshal.AllocHGlobal(num2);
		try
		{
			Marshal.StructureToPtr(structure, num3, fDeleteOld: false);
			if (!SetInformationJobObject(_handle.DangerousGetHandle(), 9, num3, (uint)num2))
			{
				throw new InvalidOperationException($"SetInformationJobObject failed with Win32 error {Marshal.GetLastWin32Error()}.");
			}
		}
		finally
		{
			Marshal.FreeHGlobal(num3);
		}
	}

	public bool Assign(nint processHandle)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		return AssignProcessToJobObject(_handle.DangerousGetHandle(), processHandle);
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			_handle.Dispose();
		}
	}

	[GeneratedCode("Microsoft.Interop.LibraryImportGenerator", "10.0.14.37416")]
	[SkipLocalsInit]
	private unsafe static nint CreateJobObject(nint lpJobAttributes, string? lpName)
	{
		nint result;
		int lastSystemError;
		fixed (char* ptr = &Utf16StringMarshaller.GetPinnableReference(lpName))
		{
			void* _lpName_native = ptr;
			Marshal.SetLastSystemError(0);
			result = __PInvoke(lpJobAttributes, (ushort*)_lpName_native);
			lastSystemError = Marshal.GetLastSystemError();
		}
		Marshal.SetLastPInvokeError(lastSystemError);
		return result;
		[DllImport("kernel32.dll", EntryPoint = "CreateJobObjectW", ExactSpelling = true)]
		unsafe static extern nint __PInvoke(nint __lpJobAttributes_native, ushort* __lpName_native);
	}

	[GeneratedCode("Microsoft.Interop.LibraryImportGenerator", "10.0.14.37416")]
	[SkipLocalsInit]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static bool SetInformationJobObject(nint hJob, int jobObjectInformationClass, nint lpJobObjectInformation, uint cbJobObjectInformationLength)
	{
		Marshal.SetLastSystemError(0);
		int num = __PInvoke(hJob, jobObjectInformationClass, lpJobObjectInformation, cbJobObjectInformationLength);
		int lastSystemError = Marshal.GetLastSystemError();
		bool result = num != 0;
		Marshal.SetLastPInvokeError(lastSystemError);
		return result;
		[DllImport("kernel32.dll", EntryPoint = "SetInformationJobObject", ExactSpelling = true)]
		static extern int __PInvoke(nint __hJob_native, int __jobObjectInformationClass_native, nint __lpJobObjectInformation_native, uint __cbJobObjectInformationLength_native);
	}

	[GeneratedCode("Microsoft.Interop.LibraryImportGenerator", "10.0.14.37416")]
	[SkipLocalsInit]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static bool AssignProcessToJobObject(nint hJob, nint hProcess)
	{
		Marshal.SetLastSystemError(0);
		int num = __PInvoke(hJob, hProcess);
		int lastSystemError = Marshal.GetLastSystemError();
		bool result = num != 0;
		Marshal.SetLastPInvokeError(lastSystemError);
		return result;
		[DllImport("kernel32.dll", EntryPoint = "AssignProcessToJobObject", ExactSpelling = true)]
		static extern int __PInvoke(nint __hJob_native, nint __hProcess_native);
	}
}
