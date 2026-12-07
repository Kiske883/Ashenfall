using System.Text.Json;

namespace Ashenfall.Api.Safety;

/// <summary>Explicit private diagnostics containing only validated connection facts, never configuration or credentials.</summary>
public static class AcceptanceProbeEvidence
{
    public static string? ValidatePath(string? path)
    {
        if(path is null)return null;
        var root=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ashenfall","Acceptance"))+Path.DirectorySeparatorChar;
        if(!Path.IsPathFullyQualified(path) || !Path.GetFullPath(path).StartsWith(root,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Private acceptance probe path required.");
        for(var dir=new DirectoryInfo(Path.GetDirectoryName(path)!);dir is not null;dir=dir.Parent)
            if(!dir.Exists || (dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Unverified probe directory.");
        if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Linked probe file rejected.");
        return Path.GetFullPath(path);
    }
    public static void Initialize(string? path)
    {if(path is not null){using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write);}}
    public static void Append(string? path,ReadOnlyAcceptance.Observation observation,bool transaction)
    {
        if(path is null)return;
        if(!File.Exists(path))throw new InvalidOperationException("Probe file was not initialized.");
        using var file=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read);
        JsonSerializer.Serialize(file,new {ProcessId=Environment.ProcessId,InTransaction=transaction,Observed=observation});
        file.WriteByte(10);file.Flush(true);
    }
}
