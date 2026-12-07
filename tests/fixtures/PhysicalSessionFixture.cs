using System;
using Ashenfall.Domain;

namespace Ashenfall.Validation;

// Synthetic acceptance data only; never a runtime fallback or catalog seeder.
public static class PhysicalSessionFixture
{
    public static readonly Guid Sword=Guid.Parse("ee000000-0000-0000-0000-000000000011");
    public static readonly Guid Axe=Guid.Parse("ee000000-0000-0000-0000-000000000012");
    public static readonly Guid Shield=Guid.Parse("ee000000-0000-0000-0000-000000000013");
    public static SessionBootstrap Create()
    {
        var cls=Guid.Parse("ee000000-0000-0000-0000-000000000002");
        return new(2,2,new(Guid.Parse("ee000000-0000-0000-0000-000000000003"),"Synthetic Dwarf",cls,cls,1,new(100,0,0,0)),
            new(Guid.Parse("ee000000-0000-0000-0000-000000000001"),"synthetic-physical",new string('a',64),SessionPhysicalCombat.HashFormat),
            new(cls,"dwarf_warrior","dwarf_berserker",100,25,0,0,0,0,25,25,5,100),
            new SessionLevel[]{new(1,0,0,0,0,0,0,0,0),new(2,100,5,2,0,0,0,0,0)},
            new SessionDefinition[]{new(Sword,"guardian_sword","Sword","weapon","common",false,1,"main_hand",1,"guardian_sword"),
                new(Axe,"training_battle_axe","Axe","weapon","common",false,1,"main_hand",2,"dwarf_battle_axe"),
                new(Shield,"test_shield","Shield","armor","common",false,1,"off_hand",null,null)},
            new ItemModifier[]{new(Sword,"min_damage","flat",8),new(Sword,"max_damage","flat",13),
                new(Axe,"min_damage","flat",23),new(Axe,"max_damage","flat",43),new(Shield,"armor","flat",20)},
            Array.Empty<DefinitionMapping>(),Array.Empty<DefinitionMapping>(),
            new SessionItem[]{new(Sword,Sword,Sword,1,1),new(Axe,Axe,Axe,1,1),new(Shield,Shield,Shield,1,1)},
            Array.Empty<SessionEquipment>(),new(2,105,27,0,0,0,0),new(27,27,5,100),
            new(new(2,100),new(1700,940),new WeaponTiming[]{new(Sword,new(1400,774)),new(Axe,new(2000,1106))},
                new EnemyCombatDefinition[]{new(Guid.Parse("ee000000-0000-0000-0000-000000000004"),"fallen_guardian",10,0)}));
    }
}
