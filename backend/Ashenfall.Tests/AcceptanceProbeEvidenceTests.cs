using Ashenfall.Api.Safety;
using Xunit;

namespace Ashenfall.Tests;
public sealed class AcceptanceProbeEvidenceTests
{
    [Fact] public void ProbeExportRejectsNonPrivatePathsBeforeOpeningAnyConnection()
    {
        Assert.Null(AcceptanceProbeEvidence.ValidatePath(null));
        Assert.Throws<InvalidOperationException>(()=>AcceptanceProbeEvidence.ValidatePath("relative.jsonl"));
        Assert.Throws<InvalidOperationException>(()=>AcceptanceProbeEvidence.ValidatePath(Path.Combine(AppContext.BaseDirectory,"probe.jsonl")));
    }
    [Fact] public void ProbeRecordContainsFactsOnlyAndCannotOverwriteEarlierEvidence()
    {
        var directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Ashenfall","Acceptance","synthetic-probe-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);var file=Path.Combine(directory,"facts.jsonl");
        try {
            AcceptanceProbeEvidence.ValidatePath(file);AcceptanceProbeEvidence.Initialize(file);
            Assert.Throws<IOException>(()=>AcceptanceProbeEvidence.Initialize(file));
            AcceptanceProbeEvidence.Append(file,new("ashenfall_09b3_test","ashenfall_app","ashenfall_app","::1",5432,180007,"7708337984335018212","synthetic-run",true,true,false,"repeatable read",123),true);
            var text=File.ReadAllText(file);Assert.Contains("TransactionReadOnly",text);Assert.DoesNotContain("ConnectionString",text);Assert.DoesNotContain("Token",text);
        } finally {if(File.Exists(file))File.Delete(file);Directory.Delete(directory);}
    }
}
