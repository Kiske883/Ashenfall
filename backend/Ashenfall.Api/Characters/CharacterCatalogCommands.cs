using Microsoft.EntityFrameworkCore;

namespace Ashenfall.Api.Characters;

/// <summary>Pure command validation against the same effective view used by reads; no persistence mutation.</summary>
public static class CharacterCatalogCommands
{
    public static void Revision(long current,long expected)
    {
        if(expected<1 || current!=expected) throw new DbUpdateConcurrencyException("Character or item revision is stale.");
    }
    public static void Quantity(EffectiveCharacterCatalog view,OwnedItemRow item,long expectedRevision,int quantity,bool equipped)
    {
        Revision(item.RowRevision,expectedRevision);
        var definition=view.ResolveItem(item.ItemDefinitionId);
        Ashenfall.Domain.StackRules.Validate(definition.Stackable,definition.MaxStack,quantity);
        if(equipped) throw new ArgumentException("Unequip the item before changing its quantity.");
    }
    public static void Equip(EffectiveCharacterCatalog view,CharacterRow character,OwnedItemRow item,string slot,long expectedRevision,
        IReadOnlyList<OwnedItemRow> owned,IReadOnlyList<EquipmentRow> equipment)
    {
        Revision(character.RowRevision,expectedRevision);
        if(item.CharacterId!=character.Id || owned.Any(x=>x.CharacterId!=character.Id) || equipment.Any(x=>x.CharacterId!=character.Id))
            throw new ArgumentException("Item is not owned by this character.");
        var definition=view.ResolveItem(item.ItemDefinitionId);
        bool twoHanded=equipment.Where(x=>x.SlotCode=="main_hand" && x.OwnedItemId!=item.Id)
            .Any(x=>view.ResolveItem(owned.Single(i=>i.Id==x.OwnedItemId).ItemDefinitionId).HandRequirement==2);
        CharacterRules.ValidateEquipment(slot,definition.Category,definition.EquipSlot,definition.HandRequirement,definition.Stackable,
            item.Quantity,twoHanded,equipment.Any(x=>x.SlotCode=="off_hand" && x.OwnedItemId!=item.Id));
        if(equipment.Any(x=>x.OwnedItemId==item.Id && x.SlotCode!=slot)) throw new ArgumentException("Item is equipped in another slot.");
        var proposed=equipment.Where(x=>x.SlotCode!=slot).Select(x=>owned.Single(i=>i.Id==x.OwnedItemId).ItemDefinitionId)
            .Append(item.ItemDefinitionId).ToArray();
        view.Calculate(character,proposed);
    }
}
