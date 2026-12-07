#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ashenfall.Combat;
using Ashenfall.Domain;
namespace Ashenfall.Validation;
/// <summary>Explicit offline copy-and-commit fixture. Not a PostgreSQL emulator or runtime persistence fallback.</summary>
public sealed class AdvancedSyntheticStore
{
 readonly SemaphoreSlim gate=new(1,1);AdvancedWorld state;public AdvancedGameplayPolicy Policy{get;set;}public AdvancedCatalogData Catalog{get;}
 public bool RewardsEnabled{get;set;}=true;public bool FailBeforeCommit{get;set;}public bool LoseResponseAfterCommit{get;set;}
 public Func<Task>? BeforeCommit{get;set;}
 sealed class Minimum:ICombatRandom{public int NextIntInclusive(int a,int b)=>a;public double NextUnit()=>.99;}
 public AdvancedSyntheticStore(bool equipped=true){var f=AdvancedFixture.Create();state=equipped?AdvancedFixture.WithItems(f.World,f.Policy,f.Catalog):f.World;Policy=f.Policy;Catalog=f.Catalog;}
 public AdvancedWorld Snapshot=>AdvancedCodec.Copy(state);
 public void Restore(string json){var next=AdvancedCodec.Read<AdvancedWorld>(json);GameSession.Validate(next.Session,next.Session.Character.Id);state=next;}
 public AdvancedReadModel Read()=>new(1,state.Session.Character.Id,state.Session,state.Runs.Where(r=>r.Current).ToArray(),state.Drops.Where(d=>state.Runs.Any(r=>r.Current&&r.Id==d.RunId)).ToArray(),Policy);
 public async Task<AdvancedOutcome> Execute(AdvancedCommand command)
 {
  await gate.WaitAsync();try{var next=AdvancedGameplay.Apply(state,command,Policy,Catalog,new Minimum(),RewardsEnabled);if(BeforeCommit is not null)await BeforeCommit();if(FailBeforeCommit)throw new IOException("synthetic_precommit_failure");state=next.World;if(LoseResponseAfterCommit){LoseResponseAfterCommit=false;throw new IOException("synthetic_lost_ack");}return next.Outcome;}finally{gate.Release();}
 }
 public EquipmentSetOutcome Equipment(EquipmentSetRequest r){var b=state.Session;if(r.ExpectedRevision!=b.Character.Revision)throw new InvalidOperationException("synthetic_stale_equipment");GameSession.ValidateEquipment(b,r.Equipment);b=AdvancedGameplay.Recalculate(b with{Equipment=r.Equipment,Character=b.Character with{Revision=b.Character.Revision+1}});state=state with{Session=b};return new(r.ContractVersion,b.Character.Id,r.OperationId,EquipmentSetProtocol.Fingerprint(r),b.Character.Revision,r.CatalogReleaseId,r.CatalogHash,true,r.Equipment);}
}
