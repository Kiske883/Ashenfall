using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using Ashenfall.Api.Safety;
using Xunit;

namespace Ashenfall.Tests;

public sealed class WindowsAcceptanceFactAttribute : FactAttribute
{ public WindowsAcceptanceFactAttribute(){if(!OperatingSystem.IsWindows())Skip="Native Windows acceptance fixture only.";} }
[CollectionDefinition("NativeAcceptance",DisableParallelization=true)] public sealed class NativeAcceptanceCollection { }
[Collection("NativeAcceptance")]
public sealed class WindowsAcceptanceTests
{
    static string Fixture=>Path.Combine(AppContext.BaseDirectory,"AcceptanceFixture","Ashenfall.AcceptanceFixture.exe");
    static AcceptanceEnvironment EnvironmentBlock(string? mode=null)
    {
        var e=new AcceptanceEnvironment();e.AddSetting("SystemRoot",Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        e.AddSetting("ASHENFALL_SYNTHETIC_ACCEPTANCE_CHILD","1");
        e.AddSecret("ASHENFALL_SYNTHETIC_ACCEPTANCE_CREDENTIAL","synthetic-private-fixture-only");
        if(mode is not null)e.AddSetting("ASHENFALL_SYNTHETIC_ACCEPTANCE_MODE",mode);return e;
    }
    static void RequireFreePort()=>Assert.Empty(WindowsAcceptanceChild.Listeners());
    [WindowsAcceptanceFact] public async Task NativeHandleExecutableStartIdentityListenerAndMinimalEnvironmentAreVerified()
    {
        RequireFreePort();var environment=EnvironmentBlock();WindowsAcceptanceChild? child=null;
        await AcceptanceEnvironment.RunAsync(environment,e=>AcceptanceLifetime.RunAsync(
            ()=>child=WindowsAcceptanceChild.Launch(Fixture,e),
            (c,ct)=>((WindowsAcceptanceChild)c).WaitForListenerAsync(ct),async ct=>{
                Assert.NotNull(child);child.ValidateIdentity();Assert.True(child.StartIdentity>0);
                Assert.Equal(Path.GetFullPath(Fixture),child.Executable,StringComparer.OrdinalIgnoreCase);
                using var independent=Process.GetProcessById(child.Id);
                Assert.Equal(independent.StartTime.ToUniversalTime().ToFileTimeUtc(),child.StartIdentity);
                var listener=Assert.Single(WindowsAcceptanceChild.Listeners());Assert.Equal(child.Id,listener.OwnerId);Assert.Equal(IPAddress.Loopback,listener.Address);
                using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false}){Timeout=TimeSpan.FromSeconds(2)};
                using var response=await http.GetAsync("http://127.0.0.1:5093/",ct);response.EnsureSuccessStatusCode();
                using var json=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
                Assert.True(json.RootElement.GetProperty("synthetic").GetBoolean());
                Assert.True(json.RootElement.GetProperty("credentialSupplied").GetBoolean());
                Assert.False(json.RootElement.GetProperty("inheritedPath").GetBoolean());
            },TimeSpan.FromSeconds(10),TimeSpan.FromSeconds(5),CancellationToken.None));
        Assert.True(environment.IsDisposed);Assert.True(child!.IsDisposed);Assert.Empty(WindowsAcceptanceChild.Listeners());
    }
    [WindowsAcceptanceFact] public async Task NativeInjectedVerificationFailureKillsOnlyOwnedJobAndClearsConfiguration()
    {
        RequireFreePort();var e=EnvironmentBlock();WindowsAcceptanceChild? child=null;
        var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>AcceptanceEnvironment.RunAsync(e,env=>AcceptanceLifetime.RunAsync(
            ()=>child=WindowsAcceptanceChild.Launch(Fixture,env),(c,ct)=>((WindowsAcceptanceChild)c).WaitForListenerAsync(ct),
            _=>throw new InvalidOperationException("synthetic verification failure"),TimeSpan.FromSeconds(10),TimeSpan.FromSeconds(5),CancellationToken.None)));
        Assert.Equal("synthetic verification failure",error.Message);Assert.True(e.IsDisposed);Assert.True(child!.IsDisposed);Assert.Empty(WindowsAcceptanceChild.Listeners());
    }
    [WindowsAcceptanceFact] public async Task NativeStartupTimeoutCancelsAndDisposesSuspendedJobMembershipSafely()
    {
        RequireFreePort();var e=EnvironmentBlock("no-listen");WindowsAcceptanceChild? child=null;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>AcceptanceEnvironment.RunAsync(e,env=>AcceptanceLifetime.RunAsync(
            ()=>child=WindowsAcceptanceChild.Launch(Fixture,env),(c,ct)=>((WindowsAcceptanceChild)c).WaitForListenerAsync(ct),
            _=>Task.CompletedTask,TimeSpan.FromMilliseconds(500),TimeSpan.FromSeconds(5),CancellationToken.None)));
        Assert.True(e.IsDisposed);Assert.True(child!.IsDisposed);Assert.Empty(WindowsAcceptanceChild.Listeners());
    }
    [WindowsAcceptanceFact] public async Task NativeChildExitBeforeListeningStillClosesOnlyOwnedResources()
    {
        RequireFreePort();var e=EnvironmentBlock("exit");WindowsAcceptanceChild? child=null;bool verified=false;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>AcceptanceEnvironment.RunAsync(e,env=>AcceptanceLifetime.RunAsync(
            ()=>child=WindowsAcceptanceChild.Launch(Fixture,env),(c,ct)=>((WindowsAcceptanceChild)c).WaitForListenerAsync(ct),
            _=>{verified=true;return Task.CompletedTask;},TimeSpan.FromSeconds(10),TimeSpan.FromSeconds(5),CancellationToken.None)));
        Assert.False(verified);Assert.True(e.IsDisposed);Assert.True(child!.IsDisposed);Assert.Empty(WindowsAcceptanceChild.Listeners());
    }
    [WindowsAcceptanceFact] public async Task NativeIpv6LoopbackIsRejectedInsteadOfAcceptingAnotherEndpoint()
    {
        RequireFreePort();var e=EnvironmentBlock("ipv6");WindowsAcceptanceChild? child=null;
        var rejected=await Assert.ThrowsAsync<InvalidOperationException>(()=>AcceptanceEnvironment.RunAsync(e,env=>AcceptanceLifetime.RunAsync(
            ()=>child=WindowsAcceptanceChild.Launch(Fixture,env),(c,ct)=>((WindowsAcceptanceChild)c).WaitForListenerAsync(ct),
            _=>Task.CompletedTask,TimeSpan.FromSeconds(10),TimeSpan.FromSeconds(5),CancellationToken.None)));
        Assert.Equal("Acceptance process/listener ownership could not be verified.",rejected.Message);
        Assert.True(e.IsDisposed);Assert.True(child!.IsDisposed);Assert.Empty(WindowsAcceptanceChild.Listeners());
    }
    [WindowsAcceptanceFact] public async Task ListenerClaimedByAnotherOwnerAfterLaunchIsRejectedAndNotTerminated()
    {
        RequireFreePort();var e=EnvironmentBlock("no-listen");WindowsAcceptanceChild? child=null;var unrelated=new TcpListener(IPAddress.Loopback,5093);
        try {
            await Assert.ThrowsAsync<InvalidOperationException>(()=>AcceptanceEnvironment.RunAsync(e,env=>AcceptanceLifetime.RunAsync(
                ()=>{child=WindowsAcceptanceChild.Launch(Fixture,env);unrelated.Start();return child;},
                (c,ct)=>((WindowsAcceptanceChild)c).WaitForListenerAsync(ct),_=>Task.CompletedTask,
                TimeSpan.FromSeconds(10),TimeSpan.FromSeconds(5),CancellationToken.None)));
            Assert.True(child!.IsDisposed);Assert.True(unrelated.Server.IsBound);
            Assert.Equal(Environment.ProcessId,Assert.Single(WindowsAcceptanceChild.Listeners()).OwnerId);
        } finally {unrelated.Stop();if(child is not null)await child.DisposeAsync();}
    }
    [WindowsAcceptanceFact] public async Task ExistingNativeListenerIsNotReusedOrTerminated()
    {
        RequireFreePort();var listener=new TcpListener(IPAddress.Loopback,5093);listener.Start();
        try {
            var e=EnvironmentBlock();await Assert.ThrowsAsync<InvalidOperationException>(()=>AcceptanceEnvironment.RunAsync(e,env=>{
                WindowsAcceptanceChild.Launch(Fixture,env);return Task.CompletedTask;
            }));
            Assert.True(e.IsDisposed);Assert.True(listener.Server.IsBound);Assert.Equal(Environment.ProcessId,Assert.Single(WindowsAcceptanceChild.Listeners()).OwnerId);
        } finally {listener.Stop();}
    }
    [WindowsAcceptanceFact] public async Task ClosingJobOnInterruptedOwnerDisposalTerminatesItsChild()
    {
        RequireFreePort();using var e=EnvironmentBlock();var child=WindowsAcceptanceChild.Launch(Fixture,e);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await child.WaitForListenerAsync(timeout.Token);using var process=Process.GetProcessById(child.Id);
        try {await child.DisposeAsync();Assert.True(process.WaitForExit(5000));}
        finally {await child.DisposeAsync();}
        Assert.Empty(WindowsAcceptanceChild.Listeners());
    }
    [Fact] public async Task SyntheticSecretReferencesAreClearedEvenIfShutdownThrows()
    {
        var e=new AcceptanceEnvironment();e.AddSetting("SystemRoot","synthetic-root");e.AddSecret("ASHENFALL_DEV_IDENTITY_TOKEN","synthetic-only");
        var child=new FailingShutdown();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>AcceptanceEnvironment.RunAsync(e,_=>AcceptanceLifetime.RunAsync(()=>child,
            (_,_)=>Task.FromResult(new AcceptanceListener(IPAddress.Loopback,5093,child.Id)),_=>Task.CompletedTask,
            TimeSpan.FromSeconds(1),TimeSpan.FromSeconds(1),CancellationToken.None)));
        Assert.True(child.Disposed);
        Assert.True(e.IsDisposed);Assert.Throws<ObjectDisposedException>(()=>e.AddSecret("ASHENFALL_DEV_IDENTITY_TOKEN","synthetic-only"));
        Assert.DoesNotContain("synthetic-only",e.ToString());
    }
    sealed class FailingShutdown:IAcceptanceChild
    {
        public int Id=>123;public long StartIdentity=>123456;public bool HasExited=>false;public bool Disposed;
        public Task StopAsync(CancellationToken ct)=>throw new InvalidOperationException("synthetic shutdown failure");
        public ValueTask DisposeAsync(){Disposed=true;return ValueTask.CompletedTask;}
    }
    [WindowsAcceptanceFact] public async Task NativeCancellationDuringVerificationStillCleansChildAndEnvironment()
    {
        RequireFreePort();var e=EnvironmentBlock();WindowsAcceptanceChild? child=null;using var cancel=new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>AcceptanceEnvironment.RunAsync(e,env=>AcceptanceLifetime.RunAsync(
            ()=>child=WindowsAcceptanceChild.Launch(Fixture,env),(c,ct)=>((WindowsAcceptanceChild)c).WaitForListenerAsync(ct),async ct=>{
                cancel.Cancel();await Task.Delay(Timeout.Infinite,ct);
            },TimeSpan.FromSeconds(10),TimeSpan.FromSeconds(5),cancel.Token)));
        Assert.True(e.IsDisposed);Assert.True(child!.IsDisposed);Assert.Empty(WindowsAcceptanceChild.Listeners());
    }
    [Fact] public void SecretNamesCannotBeAccidentallyClassifiedAsOrdinarySettings()
    {
        using var e=new AcceptanceEnvironment();Assert.Throws<ArgumentException>(()=>e.AddSetting("ASHENFALL_DEV_IDENTITY_TOKEN","synthetic"));
        Assert.Throws<ArgumentException>(()=>e.AddSetting("PATH","synthetic"));
        Assert.Throws<ArgumentException>(()=>e.AddSecret("PGPASSWORD","synthetic"));
    }
    [Fact] public void ApiProfileValidationUsesOnlySyntheticInputAndCannotLaunchNormalOrAdministrativeApi()
    {
        using var e=new AcceptanceEnvironment();e.AddSetting("SystemRoot","synthetic-root");
        Assert.Throws<InvalidOperationException>(()=>e.ValidateLaunchProfile("Ashenfall.Api.exe"));
        e.AddSetting("ASPNETCORE_ENVIRONMENT","Development");e.AddSetting("DOTNET_ENVIRONMENT","Development");
        e.AddSetting("ASPNETCORE_URLS","http://127.0.0.1:5093");e.AddSetting("ASHENFALL_READ_ONLY_ACCEPTANCE","1");
        e.AddSetting("ASHENFALL_READ_ONLY_ACCEPTANCE_RUN_ID",new string('a',32));e.AddSetting("ASHENFALL_CHARACTERS_ENABLED","1");
        e.AddSetting("ASHENFALL_DB_CONNECTION","Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app");
        e.AddSecret("ASHENFALL_DEV_IDENTITY_SUBJECT","synthetic-subject");e.AddSecret("ASHENFALL_DEV_IDENTITY_TOKEN",new string('s',40));
        e.ValidateLaunchProfile("Ashenfall.Api.exe"); // Configuration only; never starts the API or opens a connection.
        Assert.Throws<InvalidOperationException>(()=>e.ValidateLaunchProfile("unrelated.exe"));
        Assert.Throws<InvalidOperationException>(()=>e.ValidateLaunchProfile("Ashenfall.AcceptanceFixture.exe"));
    }
    [WindowsAcceptanceFact] public void NativeEnvironmentBlockContainsOnlyOwnerInputAndIsUnusableAfterDispose()
    {
        var e=EnvironmentBlock();
        bool found=e.WithNativeBlock(pointer=>{
            var entries=new List<string>();int offset=0;
            while(Marshal.ReadInt16(pointer,offset)!=0){var entry=Marshal.PtrToStringUni(IntPtr.Add(pointer,offset))!;entries.Add(entry);offset+=(entry.Length+1)*2;}
            Assert.Equal(3,entries.Count);Assert.DoesNotContain(entries,x=>x.StartsWith("PATH=",StringComparison.OrdinalIgnoreCase));
            return entries.Contains("ASHENFALL_SYNTHETIC_ACCEPTANCE_CREDENTIAL=synthetic-private-fixture-only");
        });
        Assert.True(found);e.Dispose();Assert.Throws<ObjectDisposedException>(()=>e.WithNativeBlock(_=>true));
    }
}
