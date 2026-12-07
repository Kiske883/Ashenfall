using System.Runtime.InteropServices;

namespace Ashenfall.Api.Safety;

/// <summary>Owner-supplied values only. Never reads parent environment variables or secret stores.</summary>
public sealed class AcceptanceEnvironment : IDisposable
{
    readonly Dictionary<string,string> values = new(StringComparer.OrdinalIgnoreCase);
    public bool IsDisposed { get; private set; }
    static readonly HashSet<string> Settings = new(StringComparer.OrdinalIgnoreCase) {
        "SystemRoot", "WINDIR", "APPDATA", "TEMP", "TMP", "PGPASSFILE",
        "ASPNETCORE_ENVIRONMENT", "DOTNET_ENVIRONMENT", "ASPNETCORE_URLS",
        "ASHENFALL_DB_CONNECTION", "ASHENFALL_CHARACTERS_ENABLED", "ASHENFALL_READ_ONLY_ACCEPTANCE",
        "ASHENFALL_READ_ONLY_ACCEPTANCE_RUN_ID", "ASHENFALL_READ_ONLY_ACCEPTANCE_EVIDENCE", "ASHENFALL_SYNTHETIC_ACCEPTANCE_CHILD", "ASHENFALL_SYNTHETIC_ACCEPTANCE_MODE"
    };
    static readonly HashSet<string> Secrets = new(StringComparer.OrdinalIgnoreCase) {
        "ASHENFALL_DEV_IDENTITY_TOKEN", "ASHENFALL_DEV_IDENTITY_SUBJECT", "ASHENFALL_SYNTHETIC_ACCEPTANCE_CREDENTIAL"
    };
    public override string ToString() => "AcceptanceEnvironment (values withheld)";
    public void AddSetting(string key, string value)
    {
        if (!Settings.Contains(key)) throw new ArgumentException("Unapproved acceptance environment setting.");
        Add(key, value);
    }
    public void AddSecret(string key, ReadOnlySpan<char> value)
    {
        if (!Secrets.Contains(key)) throw new ArgumentException("Unapproved acceptance secret name.");
        Add(key, value.ToString());
    }
    void Add(string key, string value)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (string.IsNullOrEmpty(value) || value.Any(char.IsControl) || !values.TryAdd(key,value))
            throw new ArgumentException("Invalid or duplicate acceptance environment value.");
    }
    public T WithNativeBlock<T>(Func<IntPtr,T> action)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (!values.ContainsKey("SystemRoot")) throw new InvalidOperationException("Explicit Windows bootstrap directory required.");
        // No ProcessStartInfo.Environment clone: absence from this block means no inheritance.
        var block = string.Join('\0', values.OrderBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(x=>x.Key+"="+x.Value))+"\0\0";
        int bytes = checked(block.Length*2); var memory = Marshal.AllocHGlobal(bytes);var characters=block.ToCharArray();
        try { Marshal.Copy(characters,0,memory,characters.Length); return action(memory); }
        finally { Array.Clear(characters);Marshal.Copy(new byte[bytes],0,memory,bytes); Marshal.FreeHGlobal(memory); }
    }
    public void ValidateLaunchProfile(string executableName)
    {
        ObjectDisposedException.ThrowIf(IsDisposed,this);
        if(executableName.Equals("Ashenfall.AcceptanceFixture.exe",StringComparison.OrdinalIgnoreCase))
        {
            if(values.GetValueOrDefault("ASHENFALL_SYNTHETIC_ACCEPTANCE_CHILD")!="1" ||
                values.Keys.Any(k=>k.StartsWith("ASHENFALL_",StringComparison.OrdinalIgnoreCase) && !k.StartsWith("ASHENFALL_SYNTHETIC_",StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Synthetic child must receive only synthetic acceptance configuration.");
            return;
        }
        if(!executableName.Equals("Ashenfall.Api.exe",StringComparison.OrdinalIgnoreCase) ||
            values.GetValueOrDefault("ASPNETCORE_ENVIRONMENT")!="Development" || values.GetValueOrDefault("DOTNET_ENVIRONMENT")!="Development" ||
            values.GetValueOrDefault("ASHENFALL_READ_ONLY_ACCEPTANCE")!="1" ||
            values.GetValueOrDefault("ASHENFALL_DEV_IDENTITY_TOKEN") is not {Length:>=32} ||
            !values.ContainsKey("ASHENFALL_DEV_IDENTITY_SUBJECT") || values.Keys.Any(k=>k.StartsWith("ASHENFALL_SYNTHETIC_",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Explicit owner-controlled read-only API profile required.");
        var config=new ConfigurationBuilder().AddInMemoryCollection(values.Select(x=>new KeyValuePair<string,string?>(x.Key,x.Value))).Build();
        _=ReadOnlyAcceptance.Configure(config,true)??throw new InvalidOperationException("Read-only profile is missing.");
    }
    public void Dispose() { values.Clear(); IsDisposed=true; }
    public static async Task RunAsync(AcceptanceEnvironment environment, Func<AcceptanceEnvironment,Task> operation)
    {
        using(environment) await operation(environment); // Also clears references after child-shutdown failure.
    }
}
