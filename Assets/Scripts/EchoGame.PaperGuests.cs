using System.Collections.Generic;
using UnityEngine;

public partial class EchoGame
{
    // Only the heads move. Give them the same frozen-wave treatment as the
    // cat and the doors, so a turn is discovered on the NEXT scan.
    readonly Dictionary<Collider,Transform> paperGuests = new();

    void PaperGuest(float x, int side, int gate)
    {
        Vector3 p=new(x,0,1.54f*side);
        var root=Group("Folded witness",p,side<0?-37:-143);
        var collider=root.gameObject.AddComponent<BoxCollider>();
        collider.size=new Vector3(.39f,1.63f,.31f);
        collider.center=new Vector3(0,.815f,0);

        var coat=new WeddingMesh();
        coat.Bar(new Vector3(0,.057f,0),.47f,.114f,.37f);
        coat.Turn(Vector3.zero,8,0,0,0,(.12f,.221f,.165f),(.19f,.209f,.158f),
            (.86f,.153f,.125f),(1.19f,.234f,.126f),(1.24f,.086f,.086f),(1.36f,.06f,.06f));
        foreach(int s in new[]{-1,1}){
            coat.Bar(new Vector3(.177f*s,.934f,.067f),.152f,.49f,.219f,-s*9);
            coat.Thread(.065f,new Vector3(.195f*s,.855f,.119f),new Vector3(.173f*s,.852f,.262f),new Vector3(.041f*s,1,.314f));
            coat.Thread(.012f,new Vector3(s*.108f,1.21f,.092f),new Vector3(-s*.076f,.98f,.112f));
        }
        coat.Hoop(new Vector3(0,.77f,0),.17f,.143f,.015f,true);
        coat.Show(root,"Folded paper coat",lacquer);

        var hands=new WeddingMesh();
        hands.Bar(new Vector3(0,1,.321f),.119f,.08f,.061f);
        foreach(int i in new[]{-1,0,1})
            hands.Thread(.005f,new Vector3(0,.98f,.324f),new Vector3(.047f*i,1.37f,.35f));
        hands.Show(root,"Three incense sticks",paper);

        var face=new WeddingMesh();
        face.Turn(Vector3.zero,12,0,0,0,(-.169f,.03f,.044f),(-.125f,.1f,.092f),
            (-.033f,.131f,.117f),(.102f,.13f,.116f),(.147f,.079f,.081f),(.156f,0,0));
        face.Bar(new Vector3(0,-.096f,.104f),.042f,.009f,.013f);
        face.Bar(new Vector3(0,-.019f,.121f),.019f,.071f,.022f);
        foreach(int s in new[]{-1,1}){
            face.Bar(new Vector3(.058f*s,.018f,.111f),.059f,.012f,.012f,s*9);
            face.Hoop(new Vector3(.072f*s,-.042f,.099f),.019f,.019f,.005f);
        }
        face.Turn(Vector3.zero,12,0,0,0,(.075f,.154f,.153f),(.097f,.151f,.147f),
            (.115f,.141f,.139f),(.164f,.098f,.111f),(.199f,.066f,.071f),(.2f,0,0));
        face.Bead(new Vector3(0,.219f,0),.037f);
        var mask=face.Show(root,"Painted face",paper);
        mask.localPosition=new Vector3(0,1.425f,0);
        mask.localRotation=Quaternion.Euler(18+gate*8,side*12,-9*gate);
        paperGuests.Add(collider,mask);
    }

    void TurnGuests(Vector3 sound)
    {
        foreach (var face in paperGuests.Values)
            face.rotation=Quaternion.LookRotation(sound-face.position,Vector3.up);
    }

    bool TouchGuest(RaycastHit hit,bool press)
    {
        if(!paperGuests.ContainsKey(hit.collider)) return false;
        FocusCue(hit.collider,hit.point,1.25f);
        prompt="[E] read the paper guest's invitation";
        if(!press) return true;
        float x=hit.collider.transform.position.x;
        if(x < -3){clues|=1;PlayLine("Witness",true);}
        if(x > 3){clues|=2;PlayLine("Vow",true);}
        weddingMessage=x < -3 ? "No one came. Her family folded the guests out of paper."
            : x < 3 ? "They locked the stair gate. She knocked until her knuckles split."
            : "Two bells for the wedding. A third for the funeral.";
        messageUntil=Time.time+4.4f;
        PlaySfx(Silk,hit.point,.39f);
        PlayerSound(hit.point+.074f*hit.normal,.17f);
        return true;
    }
}
