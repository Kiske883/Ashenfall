using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Ashenfall.Api.Safety;

/// <summary>Explicit no-argument child launch. No token acquisition, API startup command or database access.</summary>
public sealed class WindowsAcceptanceChild : IAcceptanceChild
{
    readonly NativeHandle process, job;
    readonly string image;
    public int Id { get; }
    public long StartIdentity { get; }
    public string Executable => image;
    public bool IsDisposed { get; private set; }
    public bool HasExited { get { CheckHandle(); uint state=WaitForSingleObject(process,0); if(state==0)return true;if(state==258)return false;throw Error(); } }
    WindowsAcceptanceChild(NativeHandle process,NativeHandle job,string image)
    {
        this.process=process;this.job=job;this.image=image;
        Id=checked((int)GetProcessId(process));StartIdentity=CreationTime(process);ValidateIdentity();
    }
    static Exception Error() => new InvalidOperationException($"Windows acceptance safety operation failed (native error {Marshal.GetLastWin32Error()}).");
    void CheckHandle() => ObjectDisposedException.ThrowIf(IsDisposed,this);
    static string Canonical(string path)
    {
        if(path.StartsWith(@"\\?\",StringComparison.Ordinal))path=path[4..];
        if(!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal))throw new ArgumentException("Absolute local acceptance executable required.");
        return Path.GetFullPath(path);
    }
    static void RejectLinks(string path)
    {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new ArgumentException("Linked acceptance executable rejected.");
        for(var d=new DirectoryInfo(Path.GetDirectoryName(path)!);d is not null;d=d.Parent)
            if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new ArgumentException("Linked executable directory rejected.");
    }
    static long CreationTime(NativeHandle handle)
    {
        if(!GetProcessTimes(handle,out long created,out _,out _,out _))throw Error();return created;
    }
    public void ValidateIdentity()
    {
        CheckHandle();var path=new StringBuilder(32768);int length=path.Capacity;
        if(GetProcessId(process)!=Id || CreationTime(process)!=StartIdentity ||
            !QueryFullProcessImageName(process,0,path,ref length) || !string.Equals(Canonical(path.ToString()),image,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Owned native process identity/executable mismatch.");
    }
    public static WindowsAcceptanceChild Launch(string executable,AcceptanceEnvironment environment)
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("Windows acceptance only.");
        executable=Canonical(executable);
        if(!File.Exists(executable) || !executable.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) || executable.Contains('"'))
            throw new ArgumentException("Existing explicit acceptance executable required.");
        RejectLinks(executable);
        environment.ValidateLaunchProfile(Path.GetFileName(executable));
        if(Listeners().Count!=0)throw new InvalidOperationException("Acceptance port already has a listener; no child was launched.");
        var job=new NativeHandle(CreateJobObject(IntPtr.Zero,null));NativeHandle? process=null;
        IntPtr attributes=IntPtr.Zero,jobs=IntPtr.Zero;bool initialized=false;
        try
        {
            if(job.IsInvalid)throw Error();
            var limits=new JobLimits();limits.Basic.LimitFlags=0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE; no breakaway.
            if(!SetInformationJobObject(job,9,ref limits,Marshal.SizeOf<JobLimits>()))throw Error();
            nuint size=0;InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref size);
            if(size==0 || size>1048576)throw Error();attributes=Marshal.AllocHGlobal(checked((int)size));
            if(!InitializeProcThreadAttributeList(attributes,1,0,ref size))throw Error();initialized=true;
            jobs=Marshal.AllocHGlobal(IntPtr.Size);Marshal.WriteIntPtr(jobs,job.DangerousGetHandle());
            // Atomically assign the child to our job at creation; no orphan window before AssignProcessToJobObject.
            if(!UpdateProcThreadAttribute(attributes,0,(nuint)0x2000D,jobs,(nuint)IntPtr.Size,IntPtr.Zero,IntPtr.Zero))throw Error();
            var startup=new StartupEx { Attributes=attributes };startup.Startup.Size=Marshal.SizeOf<StartupEx>();
            var info=environment.WithNativeBlock(block=>{
                if(!CreateProcess(executable,new StringBuilder('"'+executable+'"'),IntPtr.Zero,IntPtr.Zero,false,
                    0x80000|0x4|0x400|0x08000000,block,Path.GetDirectoryName(executable)!,ref startup,out var child))throw Error();
                return child;
            });
            process=new NativeHandle(info.Process);using var thread=new NativeHandle(info.Thread);
            var owned=new WindowsAcceptanceChild(process,job,executable);
            if(ResumeThread(thread)==uint.MaxValue)throw Error();
            return owned;
        }
        catch { job.Dispose();process?.Dispose();throw; }
        finally { if(initialized)DeleteProcThreadAttributeList(attributes);if(attributes!=IntPtr.Zero)Marshal.FreeHGlobal(attributes);if(jobs!=IntPtr.Zero)Marshal.FreeHGlobal(jobs); }
    }
    public async Task<AcceptanceListener> WaitForListenerAsync(CancellationToken cancellation)
    {
        while(true)
        {
            cancellation.ThrowIfCancellationRequested();ValidateIdentity();
            if(HasExited)throw new InvalidOperationException("Owned acceptance child exited before listening.");
            var listeners=Listeners();
            if(listeners.Count!=0)
            {
                if(listeners.Count!=1)throw new InvalidOperationException("Ambiguous acceptance listener ownership.");
                AcceptanceLifetime.VerifyOwner(Id,StartIdentity,this,listeners[0]);return listeners[0];
            }
            await Task.Delay(20,cancellation);
        }
    }
    public async Task StopAsync(CancellationToken cancellation)
    {
        ValidateIdentity();if(!HasExited && !TerminateJobObject(job,0xC000013A))throw Error();
        while(!HasExited){cancellation.ThrowIfCancellationRequested();await Task.Delay(20,cancellation);}
    }
    public ValueTask DisposeAsync()
    {
        if(!IsDisposed){job.Dispose();process.Dispose();IsDisposed=true;} // Close only our job, never a PID lookup/kill.
        return ValueTask.CompletedTask;
    }
    public static IReadOnlyList<AcceptanceListener> Listeners()
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException();
        var result=new List<AcceptanceListener>();
        foreach(int family in new[]{2,23})
        {
            int size=0;uint status=GetExtendedTcpTable(IntPtr.Zero,ref size,false,family,3,0);
            if(status!=122 && status!=0)throw Error();
            if(size<4 || size>4194304)throw new InvalidOperationException("Unexpected native TCP table size.");
            var buffer=Marshal.AllocHGlobal(size);
            try
            {
                if(GetExtendedTcpTable(buffer,ref size,false,family,3,0)!=0)throw Error();
                int count=Marshal.ReadInt32(buffer),stride=family==2?24:56;
                if(count<0 || (long)count*stride+4>size)throw new InvalidOperationException("Invalid native TCP table.");
                for(int i=0;i<count;i++)
                {
                    var row=IntPtr.Add(buffer,4+i*stride);
                    int rawPort=Marshal.ReadInt32(row,family==2?8:20);int port=((rawPort&255)<<8)|((rawPort>>8)&255);
                    if(port!=5093)continue;
                    IPAddress address;
                    if(family==2)address=new IPAddress((uint)Marshal.ReadInt32(row,4));
                    else {var bytes=new byte[16];Marshal.Copy(row,bytes,0,16);address=new IPAddress(bytes,(uint)Marshal.ReadInt32(row,16));}
                    result.Add(new(address,port,Marshal.ReadInt32(row,family==2?20:52)));
                }
            }
            finally {Marshal.FreeHGlobal(buffer);}
        }
        return result;
    }

    sealed class NativeHandle : SafeHandleZeroOrMinusOneIsInvalid
    { public NativeHandle(IntPtr handle):base(true){SetHandle(handle);} protected override bool ReleaseHandle()=>CloseHandle(handle); }
    [StructLayout(LayoutKind.Sequential)] struct BasicLimits { public long ProcessTime,JobTime;public uint LimitFlags;public nuint MinWorking,MaxWorking;public uint ActiveLimit;public nuint Affinity;public uint Priority,Scheduling; }
    [StructLayout(LayoutKind.Sequential)] struct JobLimits {public BasicLimits Basic;public ulong ReadOps,WriteOps,OtherOps,ReadBytes,WriteBytes,OtherBytes;public nuint ProcessMemory,JobMemory,PeakProcess,PeakJob;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup {public int Size;public string? Reserved,Desktop,Title;public uint X,Y,XSize,YSize,XChars,YChars,Fill,Flags;public ushort Show,ReservedSize;public IntPtr ReservedData,Input,Output,Error;}
    [StructLayout(LayoutKind.Sequential)] struct StartupEx {public Startup Startup;public IntPtr Attributes;}
    [StructLayout(LayoutKind.Sequential)] struct ProcessInfo {public IntPtr Process,Thread;public uint ProcessId,ThreadId;}
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr attributes,string? name);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetInformationJobObject(NativeHandle job,int kind,ref JobLimits information,int size);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool TerminateJobObject(NativeHandle job,uint code);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool InitializeProcThreadAttributeList(IntPtr attributes,int count,int flags,ref nuint size);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool UpdateProcThreadAttribute(IntPtr attributes,uint flags,nuint attribute,IntPtr value,nuint size,IntPtr previous,IntPtr returned);
    [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr attributes);
    [DllImport("kernel32.dll",EntryPoint="CreateProcessW",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string application,StringBuilder command,IntPtr processAttributes,IntPtr threadAttributes,bool inherit,uint flags,IntPtr environment,string directory,ref StartupEx startup,out ProcessInfo process);
    [DllImport("kernel32.dll",SetLastError=true)] static extern uint ResumeThread(NativeHandle thread);
    [DllImport("kernel32.dll",SetLastError=true)] static extern uint GetProcessId(NativeHandle process);
    [DllImport("kernel32.dll",SetLastError=true)] static extern uint WaitForSingleObject(NativeHandle process,uint milliseconds);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetProcessTimes(NativeHandle process,out long created,out long exit,out long kernel,out long user);
    [DllImport("kernel32.dll",EntryPoint="QueryFullProcessImageNameW",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool QueryFullProcessImageName(NativeHandle process,uint flags,StringBuilder path,ref int length);
    [DllImport("iphlpapi.dll",SetLastError=true)] static extern uint GetExtendedTcpTable(IntPtr table,ref int size,bool order,int family,int kind,uint reserved);
}
