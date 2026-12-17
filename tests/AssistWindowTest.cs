using System;

namespace KerbPulse {
internal static class AssistWindowTest {
    static void Need(bool condition,string reason){
        if(!condition)throw new Exception("Comparison: "+reason);
    }
    static void Near(AssistWindow a,double expected,string reason){
        Need(a.Matched&&Math.Abs(a.PrevSpeedKmh-expected)<.0005,reason+" expected "+expected+" got "+a.PrevSpeedKmh);
    }
    static void Missing(AssistWindow a,string reason){
        Need(!a.Matched&&float.IsNaN(a.PrevSpeedKmh),reason);
    }
    static Sample At(double t,int lap,float x){
        return new Sample(t,Mode.Live){Lap=lap,Progress=x,SessionKey="car|track|1",ValidLap=true,
            SpeedKmh=100+100*x};
    }
    static AssistWindow Pair(int skew){
        var a=new AssistWindow();
        // Prior lap takes 100 seconds. The lap counter can lead or lag the wrap.
        for(int i=0;i<1000;i++){
            Sample s=At(i*.1,skew>0&&i==999?5:4,i/1000f);
            a.Push(s);
            Missing(a,"no reference on first lap");
        }
        // At this pace 8 seconds covers the same distance as 10 seconds before.
        for(int i=0;i<=80;i++){
            Sample s=At(100+.1*i,skew<0&&i==0?4:5,i/800f);
            s.SpeedKmh=128;
            a.Push(s);
            if(skew<0&&i==0)Missing(a,"wait for lap counter");
            else Near(a,100+100*s.Progress,"match immediately at a different pace");
        }
        return a;
    }
    static void SpeedGaps(){
        var a=new AssistWindow();
        for(int i=0;i<1000;i++){
            var s=At(i*.1,1,i/1000f);
            if(i==1)s.SpeedKmh=float.NaN;
            a.Push(s);
            if(i==0){s.SpeedKmh=90;s.Time=.05;a.Push(s);}
        }
        a.Push(At(100,2,0));Near(a,90,"latest speed at duplicate position");
        a.Push(At(100.1,2,.0005f));Missing(a,"missing right interpolation point");
        a.Push(At(100.2,2,.001f));Missing(a,"missing previous speed");
        a.Push(At(100.3,2,.0015f));Missing(a,"missing left interpolation point");
        a.Push(At(100.4,2,.002f));Near(a,100.2,"valid after gap");
        var current=At(100.5,2,.003f);
        current.SpeedKmh=float.NaN;a.Push(current);Missing(a,"missing current speed");
        current.SpeedKmh=float.PositiveInfinity;a.Push(current);Missing(a,"invalid current speed");
        current.SpeedKmh=0;a.Push(current);Near(a,100.3,"standstill is a valid speed");
    }
    static void ReferenceAndGap(){
        var h=new History();var a=h.Assists;
        for(int i=0;i<1000;i++){
            if(i>300&&i<306)continue;
            var s=At(i*.1,0,i/1000f);
            s.LapTimeMs=100*i;s.ValidLap=i<700;
            h.Push(s);
            if(i==500)Need(a.PendingLabel(s).Contains("50%"),"show collection progress");
        }
        var line=At(100,0,0);line.LapTimeMs=0;
        h.Push(line);Near(a,100,"clock reset confirms crossing without lap count");
        Need(!a.PreviousTimed,"flag untimed reference");
        for(int i=1;i<=307;i++){
            var s=At(100+.1*i,0,i/1000f);
            h.Push(s);
            if(i==302){
                Missing(a,"no interpolation through a previous gap");
                Need(a.PendingLabel(s)=="此处无记录","gap explained");
            }
        }
        Near(a,130.7,"recovers beyond gap");
        h.ClearTraces();h.Push(At(131.3,0,.313f));Near(a,131.3,"trace reset independent of previous lap");
        h.Push(At(131.4,0,float.NaN));Missing(a,"lost position");
        h.Push(At(131.5,0,.315f));Near(a,131.5,"recovers position");
        h.Push(At(131.6,0,.3148f));
        h.Push(At(131.7,0,.317f));Near(a,131.7,"minor rollback");
        h.Push(At(131.8,0,.8f));Missing(a,"spurious position");
        h.Push(At(131.9,0,.319f));Near(a,131.9,"single spike rejected");
        h.Push(new Sample(132,Mode.Invalid));Missing(a,"malformed pedals");
        h.Push(At(132.1,0,.321f));Near(a,132.1,"one bad packet keeps the reference");
        h.Push(new Sample(132.2,Mode.Stale));Missing(a,"stale feed");
        h.Push(At(132.3,0,.323f));Missing(a,"no reference after reconnect");
    }
    static void WrapGlitch(){
        var a=new AssistWindow();
        for(int i=0;i<1000;i++){
            if(i==995)a.Push(At(99.45,2,0));
            a.Push(At(i*.1,2,i/1000f));
            Missing(a,"single zero must not rotate the lap");
        }
        a.Push(At(100,2,0));a.Push(At(100.1,2,.001f));
        Near(a,100.1,"position wraps despite frozen counter and clock");
        a.Push(At(100.2,1,.002f));Missing(a,"session restart resets counter");
    }
    public static void Run(){
        SpeedGaps();
        ReferenceAndGap();
        WrapGlitch();
        var a=Pair(0);
        a.Push(At(108.1,5,.10125f));
        Near(a,110.125,"interpolated exit speed");
        a.Push(At(108.2,5,.01f));Missing(a,"reversed or teleported");
        a=Pair(-1);var s=At(108.1,5,.10125f);s.ValidLap=false;a.Push(s);
        Near(a,110.125,"lap timing invalidity does not discard speed");
        Need(a.PreviousTimed,"current flag does not change previous lap quality");
        s=At(108.2,5,.102f);s.ValidLap=null;a.Push(s);
        Near(a,110.2,"timing validity unavailable");
        a=Pair(1);s=At(108.1,5,.10125f);s.SessionKey="another track";a.Push(s);
        Missing(a,"track switch");
        a=Pair(0);s=At(108.1,5,.10125f);s.Status=Mode.Pit;a.Push(s);
        Missing(a,"pit lane");
        a.Push(At(108.2,5,.102f));Missing(a,"no stale reference on pit exit");
        a=Pair(0);a.Push(At(108.7,5,.102f));Near(a,110.2,"short sample gap");
        a.Push(At(110,5,.103f));Missing(a,"long sample gap");
        a=Pair(0);a.Push(At(107,5,.102f));Missing(a,"time went backwards");
        a=Pair(0);a.Push(At(108.1,5,.2f));Missing(a,"jump forward");
        a=Pair(0);a.Push(new Sample(108.1,Mode.Paused));Missing(a,"pause");
        a=Pair(0);a.Enabled=false;Missing(a,"opt out clears match");
        a.Push(At(108.1,5,.10125f));Missing(a,"disabled");
        a.Enabled=true;a.Push(At(108.2,5,.102f));Missing(a,"no stale match on re-enable");
        Console.WriteLine("PASS previous-lap speed interpolation, lap crossing, variable pace, missing data, resets and opt-out");
    }
}
}
