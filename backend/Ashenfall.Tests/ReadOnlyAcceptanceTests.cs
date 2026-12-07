using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using Ashenfall.Api.Safety;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;
using Microsoft.AspNetCore.Http;

namespace Ashenfall.Tests;

public sealed class ReadOnlyAcceptanceTests
{
    [Fact] public async Task AcceptanceMiddlewareRejectsWritesBeforeDelegateAndSanitizesUnhandledFailures()
    {
        var context=new DefaultHttpContext();context.Request.Method="PUT";bool called=false;
        await ReadOnlyAcceptance.InvokeAsync(context,_=>{called=true;return Task.CompletedTask;});
        Assert.Equal(405,context.Response.StatusCode);Assert.False(called);
        context=new DefaultHttpContext();context.Request.Method="GET";context.Response.Body=new MemoryStream();
        await ReadOnlyAcceptance.InvokeAsync(context,_=>throw new Exception("synthetic confidential header/provider detail"));
        Assert.Equal(503,context.Response.StatusCode);context.Response.Body.Position=0;
        var body=await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Equal("Read-only acceptance service unavailable.",body);Assert.DoesNotContain("confidential",body);
    }
    static Dictionary<string,string?> Values() => new()
    {
        ["ASHENFALL_READ_ONLY_ACCEPTANCE"]="1", ["ASHENFALL_READ_ONLY_ACCEPTANCE_RUN_ID"]=new string('a',32),
        ["ASHENFALL_CHARACTERS_ENABLED"]="1", ["urls"]="http://127.0.0.1:5093",
        ["ASHENFALL_DB_CONNECTION"]="Host=localhost;Port=5432;Database=ashenfall_09b3_test;Username=ashenfall_app"
    };
    static ReadOnlyAcceptance Mode() => ReadOnlyAcceptance.Configure(new ConfigurationBuilder().AddInMemoryCollection(Values()).Build(),true)!;
    static ReadOnlyAcceptance.Observation Good() => new("ashenfall_09b3_test","ashenfall_app","ashenfall_app","::1",5432,180007,
        "7708337984335018212",Mode().ApplicationName,true,true,false,"repeatable read",1234);

    [Fact] public void ModeIsExplicitAndNormalConfigurationIsUnchanged()
    {
        Assert.Null(ReadOnlyAcceptance.Configure(new ConfigurationBuilder().Build(),false));
        var mode=Mode();var parsed=new NpgsqlConnectionStringBuilder(mode.ConnectionString);
        Assert.False(parsed.Pooling);Assert.Equal("-c default_transaction_read_only=on",parsed.Options);
        Assert.Equal("ashenfall_app",parsed.Username);Assert.Equal(5,parsed.Timeout);Assert.Equal(10,parsed.CommandTimeout);
        Assert.Throws<InvalidOperationException>(()=>ReadOnlyAcceptance.Configure(new ConfigurationBuilder().AddInMemoryCollection(Values()).Build(),false));
        Assert.True(ReadOnlyAcceptance.AllowsRequest("GET"));Assert.True(ReadOnlyAcceptance.AllowsRequest("HEAD"));
        foreach(var method in new[]{"PUT","POST","PATCH","DELETE"})Assert.False(ReadOnlyAcceptance.AllowsRequest(method));
    }
    [Theory]
    [InlineData("urls","http://localhost:5093")]
    [InlineData("urls","http://0.0.0.0:5093")]
    [InlineData("urls","http://127.0.0.1:5093;http://127.0.0.1:5094")]
    [InlineData("ASHENFALL_READ_ONLY_ACCEPTANCE","true")]
    [InlineData("ASHENFALL_CHARACTERS_ENABLED","0")]
    [InlineData("ASHENFALL_READ_ONLY_ACCEPTANCE_RUN_ID", "invalid")]
    [InlineData("ASHENFALL_DB_CONNECTION","Host=example.invalid;Database=ashenfall_09b3_test;Username=ashenfall_app")]
    [InlineData("ASHENFALL_DB_CONNECTION","Host=localhost;Database=unexpected;Username=ashenfall_app")]
    [InlineData("ASHENFALL_DB_CONNECTION","Host=localhost;Database=ashenfall_09b3_test;Username=postgres")]
    [InlineData("ASHENFALL_DB_CONNECTION","Host=localhost;Database=ashenfall_09b3_test;Username=ashenfall_app;Options=-c default_transaction_read_only=off")]
    [InlineData("ASHENFALL_DB_CONNECTION","Host=localhost;Database=ashenfall_09b3_test;Username=ashenfall_app;Password=synthetic-only")]
    [InlineData("ASHENFALL_DB_CONNECTION","Host=localhost;Database=ashenfall_09b3_test;Username=ashenfall_app;SSL Password=synthetic-only")]
    [InlineData("Kestrel:Endpoints:Extra:Url","http://0.0.0.0:9000")]
    public void UnexpectedConfigurationFailsBeforeAnyConnection(string key,string value)
    {
        var values=Values();values[key]=value;
        var error=Assert.Throws<InvalidOperationException>(()=>ReadOnlyAcceptance.Configure(new ConfigurationBuilder().AddInMemoryCollection(values).Build(),true));
        Assert.Equal(ReadOnlyAcceptance.Failure,error.Message);Assert.Null(error.InnerException);
    }
    [Fact] public void EveryIdentitySettingAndTransactionIsVerified()
    {
        var mode=Mode();var valid=Good();mode.Validate(valid,true);
        foreach(var bad in new[]{valid with{Database="unexpected"},valid with{User="postgres"},valid with{SessionUser="postgres"},
            valid with{Address="192.0.2.1"},valid with{Port=6432},valid with{ServerVersion=170000},valid with{Cluster="unexpected"},
            valid with{Application="different"},valid with{DefaultReadOnly=false},valid with{TransactionReadOnly=false},
            valid with{UnsafeRole=true},valid with{BackendPid=0},valid with{Isolation="read committed"}})
            Assert.Equal(ReadOnlyAcceptance.Failure,Assert.Throws<InvalidOperationException>(()=>mode.Validate(bad,true)).Message);
    }
    [Fact] public async Task ActualProbeIsRepeatedAndMismatchClosesConnectionWithoutProviderDetails()
    {
        var mode=Mode();await using var c=new ProbeConnection(Good());
        await new AcceptanceConnectionGuard(mode,NullLogger<AcceptanceConnectionGuard>.Instance).ConnectionOpenedAsync(c,null!);
        await new AcceptanceTransactionGuard(mode,NullLogger<AcceptanceTransactionGuard>.Instance).TransactionStartedAsync(c,null!,new ProbeTransaction(c));
        Assert.Equal(2,c.Probes);Assert.Contains("pg_control_system()",c.LastSql);Assert.Contains("transaction_read_only",c.LastSql);
        c.Observation=Good() with{TransactionReadOnly=false};
        var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>mode.VerifyAsync(c,null,NullLogger.Instance,CancellationToken.None));
        Assert.Equal(ReadOnlyAcceptance.Failure,error.Message);Assert.Equal(ConnectionState.Closed,c.State);
        Assert.Null(error.InnerException);Assert.Equal(3,c.Probes);
        c.Fail=true;
        error=await Assert.ThrowsAsync<InvalidOperationException>(()=>mode.VerifyAsync(c,null,NullLogger.Instance,CancellationToken.None));
        Assert.Equal(ReadOnlyAcceptance.Failure,error.Message);Assert.Null(error.InnerException);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public async Task OwnedLifecycleCleansUpAfterSuccessAndInjectedFailure(bool fail)
    {
        var child=new Child();
        Task Run()=>AcceptanceLifetime.RunAsync(()=>child,(_,_)=>Task.FromResult(new AcceptanceListener(IPAddress.Loopback,5093,child.Id)),
            _=>fail?Task.FromException(new InvalidOperationException("synthetic verification failure")):Task.CompletedTask,
            TimeSpan.FromSeconds(1),TimeSpan.FromSeconds(1),CancellationToken.None);
        if(fail)await Assert.ThrowsAsync<InvalidOperationException>(Run);else await Run();
        Assert.True(child.Stopped);Assert.True(child.Disposed);
    }
    [Fact] public async Task OwnershipAndStartupDeadlineRejectUnverifiedListenerAndStillCleanOwnedChild()
    {
        var child=new Child();
        foreach(var bad in new[]{new AcceptanceListener(IPAddress.Any,5093,child.Id),new(IPAddress.Loopback,5094,child.Id),new(IPAddress.Loopback,5093,999)})
            Assert.Throws<InvalidOperationException>(()=>AcceptanceLifetime.VerifyOwner(child.Id,child.StartIdentity,child,bad));
        Assert.Throws<InvalidOperationException>(()=>AcceptanceLifetime.VerifyOwner(child.Id,child.StartIdentity+1,child,new(IPAddress.Loopback,5093,child.Id)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>AcceptanceLifetime.RunAsync(()=>child,async(_,ct)=>{await Task.Delay(Timeout.Infinite,ct);return null!;},
            _=>Task.CompletedTask,TimeSpan.FromMilliseconds(50),TimeSpan.FromSeconds(1),CancellationToken.None));
        Assert.True(child.Stopped);Assert.True(child.Disposed);
    }

    [Fact] public async Task ChangedProcessIdentityIsNeverStopped()
    {
        var child=new Child();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>AcceptanceLifetime.RunAsync(()=>child,(_,_)=>{
            child.Identity=999;return Task.FromResult(new AcceptanceListener(IPAddress.Loopback,5093,child.Id));
        },_=>Task.CompletedTask,TimeSpan.FromSeconds(1),TimeSpan.FromSeconds(1),CancellationToken.None));
        Assert.False(child.Stopped);Assert.True(child.Disposed);
    }
    [Fact] public async Task ShutdownAlsoHasAnIndependentDeadline()
    {
        var child=new Child{HangStop=true};
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>AcceptanceLifetime.RunAsync(()=>child,(_,_)=>Task.FromResult(new AcceptanceListener(IPAddress.Loopback,5093,child.Id)),
            _=>Task.CompletedTask,TimeSpan.FromSeconds(1),TimeSpan.FromMilliseconds(50),CancellationToken.None));
        Assert.True(child.Disposed);
    }
    sealed class Child:IAcceptanceChild
    {
        public int Id=>123;public long Identity=123456;public bool HangStop;public long StartIdentity=>Identity;public bool HasExited=>Stopped;public bool Stopped,Disposed;
        public Task StopAsync(CancellationToken ct){Stopped=true;return HangStop?Task.Delay(Timeout.Infinite,ct):Task.CompletedTask;}
        public ValueTask DisposeAsync(){Disposed=true;return ValueTask.CompletedTask;}
    }
    sealed class ProbeConnection(ReadOnlyAcceptance.Observation observation):DbConnection
    {
        public ReadOnlyAcceptance.Observation Observation=observation;public int Probes;public string LastSql="";public bool Fail;
        ConnectionState state=ConnectionState.Open;
        [AllowNull] public override string ConnectionString{get;set;}="";
        public override string Database=>"synthetic";public override string DataSource=>"synthetic";public override string ServerVersion=>"18";
        public override ConnectionState State=>state;public override void Close()=>state=ConnectionState.Closed;public override void Open()=>state=ConnectionState.Open;
        public override void ChangeDatabase(string databaseName)=>throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)=>new ProbeTransaction(this);
        protected override DbCommand CreateDbCommand()=>new ProbeCommand(this);
    }
    sealed class ProbeTransaction(DbConnection c):DbTransaction
    {public override IsolationLevel IsolationLevel=>IsolationLevel.RepeatableRead;protected override DbConnection DbConnection=>c;public override void Commit()=>throw new NotSupportedException();public override void Rollback(){} }
    sealed class ProbeCommand(ProbeConnection c):DbCommand
    {
        [AllowNull] public override string CommandText{get;set;}="";public override int CommandTimeout{get;set;}
        public override CommandType CommandType{get;set;}public override bool DesignTimeVisible{get;set;}public override UpdateRowSource UpdatedRowSource{get;set;}
        protected override DbConnection? DbConnection{get;set;}=c;protected override DbTransaction? DbTransaction{get;set;}
        protected override DbParameterCollection DbParameterCollection=>throw new NotSupportedException();
        public override void Cancel(){} public override int ExecuteNonQuery()=>throw new NotSupportedException();public override object ExecuteScalar()=>throw new NotSupportedException();
        public override void Prepare(){} protected override DbParameter CreateDbParameter()=>throw new NotSupportedException();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            c.Probes++;c.LastSql=CommandText;if(c.Fail)throw new Exception("synthetic provider credentials must not escape");
            var o=c.Observation;object[] values=[o.Database,o.User,o.SessionUser,o.Address,o.Port,o.ServerVersion,o.Cluster,o.Application,o.DefaultReadOnly,o.TransactionReadOnly,o.UnsafeRole,o.Isolation,o.BackendPid];
            var table=new DataTable();for(int i=0;i<values.Length;i++)table.Columns.Add("c"+i,values[i].GetType());table.Rows.Add(values);return table.CreateDataReader();
        }
    }
}
