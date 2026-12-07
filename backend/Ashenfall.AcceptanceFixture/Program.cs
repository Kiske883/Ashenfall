using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

// Disposable native-lifecycle fixture. No API, authentication service, PostgreSQL or gameplay dependencies.
if(Environment.GetEnvironmentVariable("ASHENFALL_SYNTHETIC_ACCEPTANCE_CHILD")!="1")return 2;
if(Environment.GetEnvironmentVariable("ASHENFALL_SYNTHETIC_ACCEPTANCE_MODE")=="exit")return 7;
if(Environment.GetEnvironmentVariable("ASHENFALL_SYNTHETIC_ACCEPTANCE_MODE")=="no-listen") {await Task.Delay(Timeout.Infinite);return 0;}
var address=Environment.GetEnvironmentVariable("ASHENFALL_SYNTHETIC_ACCEPTANCE_MODE")=="ipv6"?IPAddress.IPv6Loopback:IPAddress.Loopback;
var listener=new TcpListener(address,5093);listener.Start();
while(true)
{
    using var client=await listener.AcceptTcpClientAsync();await using var stream=client.GetStream();
    using var reader=new StreamReader(stream,Encoding.ASCII,false,1024,true);
    while(!string.IsNullOrEmpty(await reader.ReadLineAsync())){}
    var body=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new {
        synthetic=true,
        credentialSupplied=Environment.GetEnvironmentVariable("ASHENFALL_SYNTHETIC_ACCEPTANCE_CREDENTIAL")=="synthetic-private-fixture-only",
        inheritedPath=Environment.GetEnvironmentVariable("PATH") is not null
    }));
    var header=Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
    await stream.WriteAsync(header);await stream.WriteAsync(body);
}
