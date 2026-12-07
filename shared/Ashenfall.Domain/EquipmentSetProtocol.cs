using System.Security.Cryptography;
using System.Text;

namespace Ashenfall.Domain;

public sealed record EquipmentSetRequest(int ContractVersion,int RulesetVersion,Guid OperationId,
    long ExpectedRevision,Guid CatalogReleaseId,string CatalogHash,IReadOnlyList<SessionEquipment> Equipment);
public sealed record EquipmentSetOutcome(int ContractVersion,Guid CharacterId,Guid OperationId,string RequestHash,
    long Revision,Guid CatalogReleaseId,string CatalogHash,bool Changed,IReadOnlyList<SessionEquipment> Equipment);

public static class EquipmentSetProtocol
{
    public static void Validate(EquipmentSetRequest r)
    {
        if(!((r.ContractVersion==1 && r.RulesetVersion==1) || (r.ContractVersion==2 && r.RulesetVersion==2)) || r.OperationId==Guid.Empty ||
            r.ExpectedRevision<=0 || r.CatalogReleaseId==Guid.Empty || r.CatalogHash is not { Length:64 } ||
            !r.CatalogHash.All(c=>c is >= 'a' and <= 'f' or >= '0' and <= '9') || r.Equipment is null || r.Equipment.Count>7 ||
            r.Equipment.Any(x=>x is null || x.OwnedItemId==Guid.Empty || !GameSession.Slots.Contains(x.Slot)) ||
            r.Equipment.Select(x=>x.Slot).Distinct().Count()!=r.Equipment.Count || r.Equipment.Select(x=>x.OwnedItemId).Distinct().Count()!=r.Equipment.Count)
            throw new ArgumentException("Invalid equipment-set request.");
    }
    public static string Fingerprint(EquipmentSetRequest r)
    {
        Validate(r);
        // Fixed grammar: slot codes contain no separators, GUIDs and decimal integers have one representation.
        var canonical=FormattableString.Invariant($"equipment-set:{r.ContractVersion}\n{r.RulesetVersion}\n{r.OperationId:D}\n{r.ExpectedRevision}\n{r.CatalogReleaseId:D}\n{r.CatalogHash}\n")+
            string.Join("\n",r.Equipment.OrderBy(x=>x.Slot,StringComparer.Ordinal).Select(x=>$"{x.Slot}:{x.OwnedItemId:D}"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }
    public static void ValidateOutcome(EquipmentSetRequest r,EquipmentSetOutcome o,Guid character)
    {
        Validate(r);
        if(o is null || o.ContractVersion!=r.ContractVersion || o.CharacterId!=character || o.OperationId!=r.OperationId ||
            o.RequestHash!=Fingerprint(r) || o.CatalogReleaseId!=r.CatalogReleaseId || o.CatalogHash!=r.CatalogHash ||
            o.Revision!=checked(r.ExpectedRevision+(o.Changed?1:0)) || o.Equipment is null ||
            !o.Equipment.OrderBy(x=>x.Slot,StringComparer.Ordinal).SequenceEqual(r.Equipment.OrderBy(x=>x.Slot,StringComparer.Ordinal)))
            throw new InvalidOperationException("Invalid equipment acknowledgement; resolve the original operation before continuing.");
    }
}
