using System.Diagnostics;
using System.Runtime.InteropServices;
using ScrcpyDeck.Interop;

namespace ScrcpyDeck.Services;

/// <summary>
/// Binds child processes (such as scrcpy.exe) to a Win32 Job Object configured with
/// JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE so no zombie process ever survives an app exit or crash.
/// </summary>
public sealed class ProcessJobTracker : IDisposable
{
    private IntPtr _jobHandle;
    private int _disposed;

    public ProcessJobTracker()
    {
        _jobHandle = NativeMethods.CreateJobObjectW(IntPtr.Zero, null);
        if (_jobHandle == IntPtr.Zero)
        {
            return;
        }

        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION
            {
                LimitFlags = NativeConstants.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            }
        };

        int length = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
        IntPtr infoPtr = Marshal.AllocHGlobal(length);
        try
        {
            Marshal.StructureToPtr(info, infoPtr, false);
            NativeMethods.SetInformationJobObject(
                _jobHandle,
                NativeConstants.JobObjectExtendedLimitInformation,
                infoPtr,
                (uint)length);
        }
        finally
        {
            Marshal.FreeHGlobal(infoPtr);
        }
    }

    public void AddProcess(Process process)
    {
        if (Volatile.Read(ref _disposed) != 0 || _jobHandle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                NativeMethods.AssignProcessToJobObject(_jobHandle, process.Handle);
            }
        }
        catch
        {
            // Ignore if OS restricts nested job objects in specific container environments
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        IntPtr handle = Interlocked.Exchange(ref _jobHandle, IntPtr.Zero);
        if (handle != IntPtr.Zero)
        {
            NativeMethods.CloseHandle(handle);
        }
    }
}
