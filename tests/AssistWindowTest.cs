using System;

namespace KerbPulse {
internal static class AssistWindowTest {
    static void Need(bool condition,string reason){
        if(!condition)throw new Exception("Comparison: "+reason);
    }
    static void Near(double value,double expected,string reason){
        Need(Math.Abs(value-expected)<.0005,reason+" expected "+expected+" got "+value);
    }
    static Sample At(double t,int lap,float x){
        return new Sample(t,Mode.Live){Lap=lap,Progress=x,SessionKey="car|track|1",ValidLap=true,
            SpeedKmh=100+100*x,AbsActive=false,TcActive=false};
    }
    static AssistWindow Pair(int skew){
        var a=new AssistWindow();
        // Prior lap = 100 seconds. ABS between 5.0 and 6.5 s, TC from 8 to 10 s.
        for(int i=0;i<1000;i++){
            Sample s=At(i*.1,skew>0&&i==999?5:4,i/1000f);
            s.AbsActive=i>=50&&i<65;s.TcActive=i>=80&&i<100;
            a.Push(s);
        }
        // Current lap = 80 seconds. Its last 5 seconds cover 6.25 seconds
        // of the prior lap, from 3.75% to 10% of the same track.
        for(int i=0;i<=80;i++){
            Sample s=At(100+.1*i,skew<0&&i==0?4:5,i/800f);
            s.SpeedKmh=128;s.AbsActive=i>=40&&i<45;s.TcActive=i>=60&&i<68;
            a.Push(s);
            if(i<50)Need(!a.Matched,"never compare across start line");
        }
        Need(a.Matched,"same road, different pace");Near(a.AbsSeconds,.5,"current ABS");
        Near(a.TcSeconds,.8,"current TC");Near(a.PrevAbsSeconds,1.5,"prior ABS");
        Near(a.PrevTcSeconds,2,"prior TC");Near(a.PrevSpeedKmh,110,"matched exit speed");
        return a;
    }
    public static void Run(){
        var a=Pair(0);
        a.Push(At(108.1,5,.10125f));
        Near(a.PrevSpeedKmh,110.125,"interpolated exit speed");
        a.Push(At(108.2,5,.01f));Need(!a.Matched,"reversed or teleported");
        a=Pair(-1);var s=At(108.1,5,.10125f);s.ValidLap=false;a.Push(s);
        Need(!a.Matched,"invalid lap");
        a=Pair(1);s=At(108.1,5,.10125f);s.SessionKey="another track";a.Push(s);
        Need(!a.Matched,"track switch");
        a=Pair(0);s=At(108.1,5,.10125f);s.Status=Mode.Pit;a.Push(s);
        Need(!a.Matched,"pit lane");
        a=Pair(0);a.Push(At(109,5,.102f));Need(!a.Matched,"long sample gap");
        a=Pair(0);a.Push(new Sample(108.1,Mode.Paused));
        Need(!a.Matched&&double.IsNaN(a.AbsSeconds),"pause clears comparison");
        for(int i=0;i<=100;i++){
            s=At(.071*i,1,.0003f*i);s.AbsActive=true;a.Push(s);
            if(i>=71)Near(a.AbsSeconds,5,"exact rolling window for non-divisor intervals");
        }
        s=At(7.171,1,.0303f);s.AbsActive=null;a.Push(s);
        Need(double.IsNaN(a.AbsSeconds)&&a.TcSeconds==0,"missing signal isolated");
        a.Enabled=false;a.Push(At(7.25,1,.031f));
        Need(!a.Matched&&double.IsNaN(a.TcSeconds),"opt out resets window");
        Console.WriteLine("PASS previous-lap distance match, variable pace, precise timers, pit, invalid lap, session switches and disconnect");
    }
}
}
