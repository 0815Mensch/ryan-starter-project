using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace ModelBench.Sessions;

[SupportedOSPlatform("windows")]
public sealed class WindowsProgramTree(TimeSpan timeForStopping) : IProgramTree
{
    private const int BasicAccounting = 1;

    private const uint StoppedExitCode = 1;

    private static readonly TimeSpan PauseBetweenLooks = TimeSpan.FromMilliseconds(20);

    private readonly SafeFileHandle _job = CreateJob();

    public void Start(Process process)
    {
        process.Start();
        if (NativeMethods.AssignProcessToJobObject(_job, process.SafeHandle))
        {
            return;
        }

        InvalidOperationException failure = CreateFailure("A started program could not be put in a job");
        if (process.HasExited)
        {
            return;
        }

        process.Kill(entireProcessTree: true);
        throw failure;
    }

    public async Task StopAllAsync()
    {
        if (!NativeMethods.TerminateJobObject(_job, StoppedExitCode))
        {
            throw CreateFailure("Programs left running could not be stopped");
        }

        // Ending takes a moment after the call returns.
        Stopwatch watch = Stopwatch.StartNew();
        while (CountRunning() > 0)
        {
            if (watch.Elapsed >= timeForStopping)
            {
                throw new InvalidOperationException("Programs left running did not end in time.");
            }

            await Task.Delay(PauseBetweenLooks);
        }
    }

    public void Dispose() => _job.Dispose();

    private static SafeFileHandle CreateJob()
    {
        SafeFileHandle job = NativeMethods.CreateJobObject(IntPtr.Zero, IntPtr.Zero);
        return job.IsInvalid ? throw CreateFailure("No job could be made for a program") : job;
    }

    private static InvalidOperationException CreateFailure(string what)
    {
        Win32Exception error = new Win32Exception(Marshal.GetLastPInvokeError());
        return new InvalidOperationException($"{what}: {error.Message}");
    }

    private uint CountRunning()
    {
        bool isRead = NativeMethods.QueryInformationJobObject(
            _job,
            BasicAccounting,
            out JobAccounting accounting,
            (uint)Marshal.SizeOf<JobAccounting>(),
            IntPtr.Zero);
        return isRead
            ? accounting.ActiveProcesses
            : throw CreateFailure("The programs left running could not be counted");
    }

    // The layout of JOBOBJECT_BASIC_ACCOUNTING_INFORMATION.
    [StructLayout(LayoutKind.Sequential)]
    private struct JobAccounting
    {
        public long TotalUserTime;
        public long TotalKernelTime;
        public long ThisPeriodTotalUserTime;
        public long ThisPeriodTotalKernelTime;
        public uint TotalPageFaultCount;
        public uint TotalProcesses;
        public uint ActiveProcesses;
        public uint TotalTerminatedProcesses;
    }

    private static class NativeMethods
    {
        private const string Library = "kernel32.dll";

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Library, EntryPoint = "CreateJobObjectW", SetLastError = true)]
        public static extern SafeFileHandle CreateJobObject(IntPtr securityAttributes, IntPtr name);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Library, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Library, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool TerminateJobObject(SafeFileHandle job, uint exitCode);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Library, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool QueryInformationJobObject(
            SafeFileHandle job,
            int informationClass,
            out JobAccounting information,
            uint length,
            IntPtr returnedLength);
    }
}
