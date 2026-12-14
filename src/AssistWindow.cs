using System;
using System.Collections.Generic;

namespace KerbPulse {
// A rolling time window on this lap, matched to the same two spline positions
// on the previous lap. Only cumulative counters and speed are kept in memory.
internal sealed class AssistWindow {
    const int Limit=60000;
    const double Seconds=5.0;
    struct Point {
        public double Time,Abs,Tc;
        public int MissingAbs,MissingTc;
        public float X,Speed;
        public bool? AbsOn,TcOn;
        public int Generation;
    }
    readonly Queue<Point> recent=new Queue<Point>(360);
    List<Point> lap=new List<Point>(),previous=new List<Point>();
    string session="";
    int lapNo=-1,generation;
    Point last;
    bool enabled=true;
    public bool Enabled {
        get{return enabled;}
        set{if(enabled!=value){enabled=value;Clear();}}
    }
    public double AbsSeconds=double.NaN,TcSeconds=double.NaN;
    public double PrevAbsSeconds=double.NaN,PrevTcSeconds=double.NaN;
    public float PrevSpeedKmh=float.NaN;
    public bool Matched;
    void ResetMatch(){
        Matched=false;PrevAbsSeconds=PrevTcSeconds=double.NaN;PrevSpeedKmh=float.NaN;
    }
    void ForgetPosition(){
        previous.Clear();lap.Clear();lapNo=-1;session="";generation++;
    }
    public void Clear(){
        recent.Clear();last=new Point();ForgetPosition();ResetMatch();
        AbsSeconds=TcSeconds=double.NaN;
    }
    // Duplicate graphics positions are normal at different physics/graphics rates.
    // Use the latest sample at that position and interpolate between neighbours.
    bool Lookup(float x,out Point at){
        at=new Point();
        int n=previous.Count;
        if(n<2||x<previous[0].X||x>previous[n-1].X)return false;
        int lo=0,hi=n-1;
        while(lo<hi){
            int mid=lo+(hi-lo)/2;
            if(previous[mid].X<x)lo=mid+1;else hi=mid;
        }
        Point b=previous[lo];
        if(lo==0||b.X==x){at=b;return true;}
        Point a=previous[lo-1];
        if(b.X<=a.X||b.X-a.X>.01f)return false;
        double t=(x-a.X)/(b.X-a.X);
        at=a;at.Abs+=t*(b.Abs-a.Abs);at.Tc+=t*(b.Tc-a.Tc);
        at.Speed+=(float)t*(b.Speed-a.Speed);
        if(a.MissingAbs!=b.MissingAbs)at.Abs=double.NaN;
        if(a.MissingTc!=b.MissingTc)at.Tc=double.NaN;
        return true;
    }
    bool Position(Sample s){
        if(s.Status!=Mode.Live||s.ValidLap!=true||s.Lap<0||string.IsNullOrEmpty(s.SessionKey)||
           !(s.Progress>=0&&s.Progress<=1)){
            if(lapNo>=0)ForgetPosition();
            return false;
        }
        if(session!=s.SessionKey){ForgetPosition();session=s.SessionKey;}
        if(lapNo>=0&&lap.Count>0){
            float here=lap[lap.Count-1].X;
            // Some sessions advance completedLaps one update either side of the
            // spline wrap. Skip that single inconsistent sample at the line.
            if(here>.95f&&s.Time-lap[lap.Count-1].Time<.25&&
                ((s.Lap==lapNo&&s.Progress<.05f)||(s.Lap==lapNo+1&&s.Progress>.95f)))return false;
        }
        if(lapNo!=s.Lap){
            if(lapNo>=0&&s.Lap==lapNo+1&&lap.Count>1&&lap[lap.Count-1].X>.95f&&s.Progress<.05f){
                var swap=previous;previous=lap;lap=swap;
            }else previous.Clear();
            lap.Clear();lapNo=s.Lap;generation++;
        }
        if(lap.Count!=0){
            float jump=s.Progress-lap[lap.Count-1].X;
            if(jump<-.00001f||jump>.01f||lap.Count>=Limit){
                lap.Clear();previous.Clear();generation++;
            }
        }
        return true;
    }
    public void Push(Sample s){
        if(!enabled)return;
        if(!s.Active){Clear();return;}
        double dt=s.Time-last.Time;
        if(recent.Count!=0&&(dt<0||dt>.25))Clear();
        ResetMatch();
        bool track=Position(s);
        var p=new Point{Time=s.Time,X=s.Progress,Speed=s.SpeedKmh,AbsOn=s.AbsActive,TcOn=s.TcActive,
                        Generation=track?generation:-1};
        if(recent.Count!=0){
            p.Abs=last.Abs+(last.AbsOn==true?dt:0);p.Tc=last.Tc+(last.TcOn==true?dt:0);
            p.MissingAbs=last.MissingAbs+(last.AbsOn.HasValue?0:1);
            p.MissingTc=last.MissingTc+(last.TcOn.HasValue?0:1);
        }
        last=p;
        if(track){
            if(lap.Count>0&&p.X<=lap[lap.Count-1].X){
                p.X=lap[lap.Count-1].X;lap[lap.Count-1]=p;
            }
            else lap.Add(p);
        }
        recent.Enqueue(p);
        double cutoff=p.Time-Seconds;
        Point before=recent.Peek();
        while(recent.Count>1&&(recent.Peek().Time<cutoff-1e-7||recent.Count>1000))before=recent.Dequeue();
        var from=recent.Peek();
        if(before.Time<cutoff&&from.Time>cutoff+1e-7){
            double fraction=(cutoff-before.Time)/(from.Time-before.Time);
            from.Abs-=before.AbsOn==true?from.Time-cutoff:0;
            from.Tc-=before.TcOn==true?from.Time-cutoff:0;
            from.MissingAbs=before.MissingAbs;from.MissingTc=before.MissingTc;
            from.X=before.X+(float)fraction*(from.X-before.X);
            if(before.Generation!=from.Generation)from.Generation=-1;
            from.Time=cutoff;
        }
        AbsSeconds=p.AbsOn.HasValue&&p.MissingAbs==from.MissingAbs?p.Abs-from.Abs:double.NaN;
        TcSeconds=p.TcOn.HasValue&&p.MissingTc==from.MissingTc?p.Tc-from.Tc:double.NaN;
        if(!track||from.Generation!=p.Generation||p.Time-from.Time<Seconds-1e-7||from.X>=p.X)return;
        Point start,end;
        if(!Lookup(from.X,out start)||!Lookup(p.X,out end))return;
        Matched=true;PrevSpeedKmh=end.Speed;
        if(start.MissingAbs==end.MissingAbs)PrevAbsSeconds=end.Abs-start.Abs;
        if(start.MissingTc==end.MissingTc)PrevTcSeconds=end.Tc-start.Tc;
    }
}
}
