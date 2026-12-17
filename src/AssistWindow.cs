using System;
using System.Collections.Generic;

namespace KerbPulse {
// Match speeds on the same track spline, independent of elapsed lap time.
// ACC's timing validity belongs to the lap, not to the position or speed signal.
internal sealed class AssistWindow {
    const int Limit=60000;
    const double MaxGap=1.1; // Feed considers a stopped physics stream stale at this point.
    struct Point {
        public float X,Speed;
        public bool BreakBefore;
    }
    List<Point> lap=new List<Point>(),previous=new List<Point>();
    string session="";
    int counter=-1,clock=-1;
    double lastTime;
    bool enabled=true,breakTrace,firstJump,lineAnnounced,timed=true;
    Sample pending;
    public bool Enabled {
        get{return enabled;}
        set{if(enabled!=value){enabled=value;Clear();}}
    }
    public float PrevSpeedKmh {get;private set;}
    public bool Matched {get{return !float.IsNaN(PrevSpeedKmh);}}
    public bool PreviousTimed {get;private set;}
    public AssistWindow(){Clear();}
    public void Clear(){
        previous.Clear();lap.Clear();session="";counter=clock=-1;
        pending=null;lineAnnounced=firstJump=breakTrace=PreviousTimed=false;timed=true;
        PrevSpeedKmh=float.NaN;
    }
    public string PendingLabel(Sample s){
        if(s.Status==Mode.Demo)return "演示不计圈";
        if(s.Status==Mode.Pit)return "等待出站";
        if(s.Status==Mode.Auto)return "等待手动驾驶";
        if(s.Status!=Mode.Live)return "等待驾驶";
        if(string.IsNullOrEmpty(s.SessionKey))return "等待赛道信息";
        if(!(s.Progress>=0&&s.Progress<=1))return "等待定位";
        if(pending!=null)return "确认过线";
        if(firstJump)return "核对位置";
        if(float.IsNaN(s.SpeedKmh))return "等待车速";
        if(previous.Count>=2)return "此处无记录";
        return "采集中 · "+(int)(s.Progress*100)+"%";
    }
    float Lookup(float x){
        int n=previous.Count;
        if(n<2||x<previous[0].X||x>previous[n-1].X)return float.NaN;
        int lo=0,hi=n-1;
        while(lo<hi){
            int mid=lo+(hi-lo)/2;
            if(previous[mid].X<x)lo=mid+1;else hi=mid;
        }
        Point b=previous[lo];
        if(lo==0||b.X==x)return b.Speed;
        Point a=previous[lo-1];
        if(b.BreakBefore||b.X<=a.X||b.X-a.X>.01f)return float.NaN;
        float t=(x-a.X)/(b.X-a.X);
        return a.Speed+t*(b.Speed-a.Speed);
    }
    void FinishLap(){
        var swap=previous;previous=lap;lap=swap;lap.Clear();
        PreviousTimed=timed;timed=true;lineAnnounced=breakTrace=firstJump=false;
    }
    void Record(Sample s){
        int n=lap.Count;
        var p=new Point{X=s.Progress,Speed=ValidSpeed(s)?s.SpeedKmh:float.NaN,
                        BreakBefore=breakTrace||s.Time-lastTime>.25};
        if(n>0&&p.X==lap[n-1].X){
            // Multiple physics samples can share a graphics position.
            p.BreakBefore|=lap[n-1].BreakBefore;lap[n-1]=p;
        }else lap.Add(p);
        timed&=s.ValidLap==true;
        if(s.Progress>.95f&&counter>=0&&s.Lap>counter)lineAnnounced=true;
        if(s.Lap>=0)counter=s.Lap;
        if(s.LapTimeMs>=0)clock=s.LapTimeMs;
        lastTime=s.Time;breakTrace=false;
    }
    static bool ValidSpeed(Sample s){return s.SpeedKmh>=0&&s.SpeedKmh<=500;}
    public void Push(Sample s){
        if(!enabled)return;
        PrevSpeedKmh=float.NaN;
        if(s.Status==Mode.Invalid){breakTrace=true;return;}
        if(s.Status!=Mode.Live||string.IsNullOrEmpty(s.SessionKey)||
           double.IsNaN(s.Time)||double.IsInfinity(s.Time)){
            Clear();return;
        }
        // Hard boundaries must never carry a reference into a different run.
        bool restart=counter>=0&&s.Lap>=0&&(s.Lap<counter||s.Lap-counter>1);
        if(session!=s.SessionKey||restart||lap.Count>=Limit||
           (lap.Count>0&&(s.Time<lastTime||s.Time-lastTime>MaxGap)))Clear();
        session=s.SessionKey;
        if(!(s.Progress>=0&&s.Progress<=1)){breakTrace=true;return;}
        if(lap.Count>0){
            float here=lap[lap.Count-1].X;
            float step=s.Progress-here;
            // The lap counter, clock reset and spline wrap can land on different
            // frames. Only the wrap rotates the buffers. A second low position
            // corroborates it even if the lap counter is unavailable or delayed.
            if(here>.95f&&s.Progress<.05f&&1+step<=.05f){
                bool advanced=lineAnnounced||(counter>=0&&s.Lap>counter);
                bool reset=clock>5000&&s.LapTimeMs>=0&&s.LapTimeMs<2000;
                if(!advanced&&!reset&&(pending==null||s.Progress<=pending.Progress)){
                    pending=s;return;
                }
                FinishLap();
                if(pending!=null&&pending.Progress<s.Progress)Record(pending);
            }else if(step<-.003f||step>.04f){
                // Discard one bad coordinate. A sustained jump means a teleport.
                if(!firstJump){firstJump=breakTrace=true;pending=null;return;}
                Clear();session=s.SessionKey;
            }else if(step<0){
                // A little backwards jitter must not unsort the lookup table.
                pending=null;firstJump=false;
                if(ValidSpeed(s))PrevSpeedKmh=Lookup(s.Progress);
                return;
            }
        }
        pending=null;firstJump=false;
        Record(s);
        if(ValidSpeed(s))PrevSpeedKmh=Lookup(s.Progress);
    }
}
}
