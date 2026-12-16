using System;
using System.Collections.Generic;

namespace KerbPulse {
// Match by spline position so a different lap pace does not shift the reference.
internal sealed class AssistWindow {
    const int Limit=60000;
    struct Point {
        public float X,Speed;
    }
    List<Point> lap=new List<Point>(),previous=new List<Point>();
    string session="";
    int lapNo=-1;
    double lastTime;
    bool enabled=true;
    public bool Enabled {
        get{return enabled;}
        set{if(enabled!=value){enabled=value;Clear();}}
    }
    public float PrevSpeedKmh=float.NaN;
    public bool Matched {get{return !float.IsNaN(PrevSpeedKmh);}}
    public void Clear(){
        previous.Clear();lap.Clear();lapNo=-1;session="";
        PrevSpeedKmh=float.NaN;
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
        if(b.X<=a.X||b.X-a.X>.01f)return float.NaN;
        float t=(x-a.X)/(b.X-a.X);
        return a.Speed+t*(b.Speed-a.Speed);
    }
    public void Push(Sample s){
        if(!enabled)return;
        PrevSpeedKmh=float.NaN;
        if(s.Status!=Mode.Live||s.ValidLap!=true||s.Lap<0||string.IsNullOrEmpty(s.SessionKey)||
           !(s.Progress>=0&&s.Progress<=1)||double.IsNaN(s.Time)||double.IsInfinity(s.Time)){
            Clear();return;
        }
        if(session!=s.SessionKey||s.Time<lastTime||s.Time-lastTime>.25)Clear();
        session=s.SessionKey;
        if(lap.Count>0){
            float here=lap[lap.Count-1].X;
            // Some sessions advance completedLaps one update either side of the
            // spline wrap. Skip that single inconsistent sample at the line.
            if(here>.95f&&s.Time-lastTime<.25&&
                ((s.Lap==lapNo&&s.Progress<.05f)||(s.Lap==lapNo+1&&s.Progress>.95f)))return;
        }
        lastTime=s.Time;
        if(lapNo!=s.Lap){
            if(lapNo>=0&&s.Lap==lapNo+1&&lap.Count>1&&lap[lap.Count-1].X>.95f&&s.Progress<.05f){
                var swap=previous;previous=lap;lap=swap;
            }else previous.Clear();
            lap.Clear();lapNo=s.Lap;
        }
        if(lap.Count!=0){
            float jump=s.Progress-lap[lap.Count-1].X;
            if(jump<-.00001f||jump>.01f||lap.Count>=Limit){
                lap.Clear();previous.Clear();
            }
        }
        // Keep missing speeds as gaps so interpolation cannot bridge them.
        float speed=s.SpeedKmh>=0&&s.SpeedKmh<=500?s.SpeedKmh:float.NaN;
        var p=new Point{X=s.Progress,Speed=speed};
        // Physics updates can repeat a graphics position. Use its latest speed.
        if(lap.Count>0&&p.X<=lap[lap.Count-1].X){
            p.X=lap[lap.Count-1].X;lap[lap.Count-1]=p;
        }else lap.Add(p);
        if(!float.IsNaN(speed))PrevSpeedKmh=Lookup(p.X);
    }
}
}
