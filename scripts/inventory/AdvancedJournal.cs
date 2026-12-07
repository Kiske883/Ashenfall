#nullable enable
using System;
using System.IO;
using System.Text;
using Ashenfall.Domain;
namespace Ashenfall.Inventory;
public sealed record AdvancedPending(int SchemaVersion,string EndpointHash,Guid CharacterId,AdvancedCommand Command);
/// <summary>One bounded immutable request, not item/XP authority. No token/config secret is stored.</summary>
public sealed class AdvancedJournal(string path,Uri endpoint,Guid character)
{
    readonly string endpointHash=AdvancedCodec.Hash(endpoint.AbsoluteUri);
    public AdvancedCommand? Load(){try{if(!File.Exists(path))return null;if(new FileInfo(path).Length>65536)throw new InvalidOperationException("Pending command journal is oversized; preserve it for review.");var p=AdvancedCodec.Read<AdvancedPending>(File.ReadAllText(path,Encoding.UTF8));if(p.SchemaVersion!=1||p.CharacterId!=character||p.EndpointHash!=endpointHash)throw new InvalidOperationException("Pending command belongs to another configuration.");return p.Command;}catch(Exception e)when(e is System.Text.Json.JsonException or ArgumentException or FormatException or System.Collections.Generic.KeyNotFoundException){throw new InvalidOperationException("Pending command journal is corrupt; preserve it for review.");}}
    public void Save(AdvancedCommand command){var text=AdvancedCodec.Write(new AdvancedPending(1,endpointHash,character,command));if(Encoding.UTF8.GetByteCount(text)>65536)throw new InvalidOperationException("Pending command exceeds bounds.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(Encoding.UTF8.GetBytes(text));f.Flush(true);}File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}}
    public void Acknowledge(Guid operation){var current=Load();if(current?.OperationId!=operation)throw new InvalidOperationException("Pending command changed.");File.Delete(path);}
}
