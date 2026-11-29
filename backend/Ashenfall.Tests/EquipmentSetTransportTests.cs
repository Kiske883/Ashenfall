using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Ashenfall.Characters;
using Ashenfall.Domain;
using Xunit;

namespace Ashenfall.Tests;

public sealed class EquipmentSetTransportTests
{
    static EquipmentSetRequest Request()=>new(1,1,Guid.NewGuid(),1,Guid.NewGuid(),new('a',64),[]);
    [Theory][InlineData(301)][InlineData(302)][InlineData(303)][InlineData(307)][InlineData(308)]
    public async Task RealAuthenticatedCommandTransportNeverFollowsAnyRedirect(int code)
    {
        using var source=new TcpListener(IPAddress.Loopback,0);using var destination=new TcpListener(IPAddress.Loopback,0);source.Start();destination.Start();
        int port=((IPEndPoint)source.LocalEndpoint).Port,to=((IPEndPoint)destination.LocalEndpoint).Port;
        using var http=PersistedCharacterClient.CreateHttpClient();var client=new PersistedCharacterClient(http);
        foreach(string location in new[]{"/destination",$"http://127.0.0.1:{port}/destination",$"http://127.0.0.1:{to}/destination"})
        {
            using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var serve=Task.Run(async()=> {
                using var socket=await source.AcceptTcpClientAsync(cancel.Token);var stream=socket.GetStream();using var reader=new StreamReader(stream,Encoding.UTF8,false,8192,true);
                string? line;int length=0;bool token=false;
                while(!string.IsNullOrEmpty(line=await reader.ReadLineAsync(cancel.Token))) {
                    if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))length=int.Parse(line.Split(':')[1]);
                    if(line.StartsWith("X-Ashenfall-Dev-Token:",StringComparison.OrdinalIgnoreCase))token=line.EndsWith("synthetic-equipment-credential");
                }
                Assert.True(token);char[] body=new char[length];int read=0;while(read<length)read+=await reader.ReadAsync(body.AsMemory(read),cancel.Token);
                var response=Encoding.ASCII.GetBytes($"HTTP/1.1 {code} Redirect\r\nLocation: {location}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");await stream.WriteAsync(response,cancel.Token);
            });
            await Assert.ThrowsAnyAsync<InvalidOperationException>(()=>client.SetEquipmentAsync(new Uri($"http://127.0.0.1:{port}/"),"synthetic-equipment-credential",Guid.NewGuid(),Request()));
            await serve;Assert.False(source.Pending());Assert.False(destination.Pending());
        }
    }
    sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> response):HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>Task.FromResult(response(request)); }
    [Theory][InlineData("valid")][InlineData("missing-field")][InlineData("wrong-operation")][InlineData("duplicate-field")]
    public async Task AcknowledgementsRequireTheCompleteExactOperationContract(string mode)
    {
        var r=Request();var character=Guid.NewGuid();
        using var http=new HttpClient(new Handler(request=> {
            Assert.Equal("synthetic",request.Headers.GetValues("X-Ashenfall-Dev-Token").Single());Assert.Equal(HttpMethod.Put,request.Method);
            var o=new EquipmentSetOutcome(1,character,mode=="wrong-operation"?Guid.NewGuid():r.OperationId,EquipmentSetProtocol.Fingerprint(r),1,r.CatalogReleaseId,r.CatalogHash,false,[]);
            string text=JsonSerializer.Serialize(o,new JsonSerializerOptions(JsonSerializerDefaults.Web));
            if(mode=="missing-field")text=text.Replace("\"changed\":false,","");
            if(mode=="duplicate-field")text=text.Replace("\"changed\":false","\"changed\":false,\"changed\":false");
            return new(HttpStatusCode.OK) { Content=new StringContent(text) };
        }));
        var client=new PersistedCharacterClient(http);
        if(mode=="valid")Assert.False((await client.SetEquipmentAsync(new Uri("http://127.0.0.1/"),"synthetic",character,r)).Changed);
        else await Assert.ThrowsAnyAsync<InvalidOperationException>(()=>client.SetEquipmentAsync(new Uri("http://127.0.0.1/"),"synthetic",character,r));
    }
    [Fact] public void ReviewedMigrationAndEfOperationsAreIdenticalAndRollbackRequiresEmptyReceipts()
    {
        string Read(string file)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"MigrationReview",file)).Replace("\r\n","\n");
        var up=Read("EquipmentReceipts09D3B3.Test.sql");var down=Read("EquipmentReceipts09D3B3.Test.Rollback.sql");
        Assert.Contains(Ashenfall.Api.Migrations.EquipmentOperationReceipts.Forward.Replace("\r\n","\n"),up);
        Assert.Contains(Ashenfall.Api.Migrations.EquipmentOperationReceipts.Rollback.Replace("\r\n","\n"),down);
        Assert.Contains("7708337984335018212",up);Assert.Contains("inet_server_addr() IS NULL",up);Assert.Contains("ON DELETE RESTRICT",up);
        Assert.Contains("GRANT SELECT,INSERT",up);Assert.DoesNotContain("GRANT UPDATE",up);Assert.DoesNotContain("GRANT DELETE",up);
        Assert.True(down.IndexOf("IF EXISTS(SELECT 1 FROM public.equipment_operation_receipts)",StringComparison.Ordinal)<down.IndexOf("DROP TABLE",StringComparison.Ordinal));
        Assert.DoesNotContain("CASCADE",down);Assert.DoesNotContain("DISABLE TRIGGER",up);
    }
}
