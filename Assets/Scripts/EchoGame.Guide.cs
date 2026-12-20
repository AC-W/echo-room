using UnityEngine;

public partial class EchoGame
{
    float lastGuide = -1;
    Collider WitnessAt(bool east)
    {
        Collider closest = null;
        float best = float.MaxValue;
        foreach (var c in paperGuests.Keys)
        {
            if ((east ? 1 : -1) * c.transform.position.x <= 3) continue;
            float d = (c.bounds.center - head.position).sqrMagnitude;
            if (d < best) { best=d; closest=c; }
        }
        return closest;
    }

    Vector3 Destination()
    {
        if (Mode == WeddingMode)
        {
            if (!BothClues) return WitnessAt((clues&1)!=0).bounds.center;
            if (!weddingExit.locked) return new Vector3(14.77f,1.25f,0);
            bool second = bells[0].answered || (!bells[1].answered &&
                (bells[1].Point-head.position).sqrMagnitude < (bells[0].Point-head.position).sqrMagnitude);
            return bells[second?1:0].Point;
        }
        if ((clues&1)==0) return devices[0].bounds.center;
        if (Mode == RainMode)
        {
            if (!drained) return devices[2].bounds.center;
            return rainExit.locked ? PanelPoint : new Vector3(15.8f,1.4f,-7.6f);
        }
        if (!BothClues) return devices[1].bounds.center;
        if (Mode=="meadow") return cabinLatch.locked ? devices[3].bounds.center : new Vector3(2,1.35f,5.35f);
        return houseExit.locked ? devices[2].bounds.center : new Vector3(50.83f,1.35f,-10.5f);
    }

    Vector3 NextBearing(out string label)
    {
        Vector3 destination = Destination();
        label = "Target";
        if (rooms.Count>0 && RoomAt(Feet)!=RoomAt(destination))
        {
            var path = PlanPath(Feet,destination,true);
            if (path!=null && path.Count>1)
            {
                var link = path[0].door;
                var through = link.a==RoomAt(Feet) ? link.normal : -link.normal;
                label = link.Open ? "Passage" : "Door";
                destination = link.center;
                if (link.Open && Vector3.Distance(Feet,destination)<1.15f) destination+=through*.85f;
            }
        }
        destination.y = head.position.y;
        return destination-head.position;
    }

    // A private direction cue follows the room graph. It does not ping
    // the geometry or report the player's position to the listener.
    void Guide(bool manual=true)
    {
        if (Time.time-lastGuide<.38f) return;
        if (!manual && (LineBusy || (Mode==WeddingMode && BothClues))) return;
        lastGuide=Time.time;
        nextPilot=Time.time+13;
        var delta=NextBearing(out string label);
        float angle=Vector3.SignedAngle(body.transform.forward,delta,Vector3.up);
        string turn=Mathf.Abs(angle)<9 ? "ahead" : Mathf.Abs(angle)>167 ? "behind" :
            $"{Mathf.RoundToInt(Mathf.Abs(angle))}° {(angle<0?"left":"right")}";
        routeText=$"{label}     /     {delta.magnitude:0.0} m     /     {turn}";
        routeUntil=Time.time+(manual?4:2.4f);
        PlaySfx(pilot,head.position+delta.normalized*1.6f,manual?.52f:.22f,0,
            Mathf.Abs(angle)>90?.76f:1f,muteMic:false);
    }

    void OnGUIStory(bool help)
    {
        float w=Screen.width,h=Screen.height;
        var style=new GUIStyle(textStyle) { fontSize=Mathf.Clamp((int)(h/39),13,23) };
        void Print(string message,float y,float height,float alpha)
        {
            var rect=new Rect(w*.14f,h*y,w*.72f,h*height);
            style.normal.textColor=new Color(0,0,0,alpha);
            GUI.Label(new Rect(rect.x+1,rect.y+1,rect.width,rect.height),message,style);
            style.normal.textColor=new Color(1,1,1,alpha);
            GUI.Label(rect,message,style);
        }
        if (help)
        {
            string log="";
            foreach (string key in notes) log+=directory[key].title+"\n"+directory[key].body+"\n\n";
            if (notes.Count==0) log=directory[codes[Chapter]+"In"].body;
            if (Mode=="meadow" && (clues&1)!=0) log+="Music box     /     High    Low    Middle    High";
            if (Mode==RainMode && clues>0) log+=PipeStatus()+"     /     Q near the wheels reads out the wet pipes.";
            Print("T H E    F O U R T H    L I N E        /        0"+(Chapter+1)+"     "+titles[Chapter],.045f,.07f,.65f);
            Print(log,.13f,.36f,.95f);
            return;
        }
        if (Time.time<captionUntil && currentLine!=null)
        {
            var d=directory[currentLine];
            Print(d.title+"\n"+d.body,.05f,.16f,Mathf.Clamp01((captionUntil-Time.time)*3)*.92f);
        }
        if (Time.time<routeUntil && !BrideCalling)
            Print(routeText,.24f,.055f,Mathf.Clamp01((routeUntil-Time.time)*3)*.86f);
        if ((Time.time<routeUntil || dialling) && Time.time-startTime>=7)
            Print(StoryGoal(),.7f,.12f,.8f);
    }
}
