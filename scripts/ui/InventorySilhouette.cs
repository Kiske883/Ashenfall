using Godot;
namespace Ashenfall.UI;

/// <summary>Original paper-doll silhouette, not a replacement for the player's in-world visual.</summary>
public partial class InventorySilhouette : Control
{
    public override void _Draw()
    {
        var metal=new Color("303c3d");var edge=new Color("6c6855");var center=Size/2;
        Vector2[] body=[new(-26,-70),new(26,-70),new(48,-41),new(42,35),new(24,56),new(22,110),new(4,110),new(0,60),new(-4,110),new(-22,110),new(-24,56),new(-42,35),new(-48,-41)];
        for(int i=0;i<body.Length;i++) body[i]+=center;
        DrawColoredPolygon(body,metal);DrawPolyline([..body,body[0]],edge,1,true);
        DrawCircle(center+new Vector2(0,-91),24,metal);DrawArc(center+new Vector2(0,-91),24,0,Mathf.Tau,36,edge,1,true);
        DrawLine(center+new Vector2(-20,-88),center+new Vector2(20,-88),edge,3,true);
        DrawColoredPolygon([center+new Vector2(-18,-78),center+new Vector2(18,-78),center+new Vector2(10,-46),center+new Vector2(0,-37),center+new Vector2(-10,-46)],new Color("55594e"));
        DrawLine(center+new Vector2(-28,23),center+new Vector2(28,23),edge,4,true);
        DrawArc(center,118,0,Mathf.Tau,80,new Color("2e3938"),1,true);
    }
}
