using System;

namespace KerbPulse {
internal static class SteeringMapTest {
    static void Check(bool ok,string message){
        if(!ok)throw new Exception("Steering: "+message);
    }
    public static void Run(){
        var map=new SteeringMap();
        var f=Sample.Simulate(0);
        var car=f.Car;
        Check(map.Total(car)==800&&!map.IsManual(car),"296 default");
        Check(Math.Abs(map.Plot(.1f)-.264f)<.002&&Math.Abs(map.Plot(.5f)-.755f)<.002,"low input visibility");
        foreach(int mode in new[]{0,8,16}){
            map.Curve=mode;
            Check(map.Plot(0)==0&&map.Plot(1)==1&&map.Plot(-1)==-1,"centre and stops");
            Check(float.IsNaN(map.Plot(float.NaN))&&float.IsNaN(map.Plot(float.PositiveInfinity)),"missing input");
            for(int i=1;i<=1000;i++){
                float x=i/1000f;
                Check(map.Plot(x)>map.Plot((i-1)/1000f)&&map.Plot(x)==-map.Plot(-x),"monotonic and symmetric");
                Check(mode==0?map.Plot(x)==x:map.Plot(x)>=x,"scale");
            }
            f.Steer=-1;Check(map.Degrees(f)==-400,"left stop beyond 360 degrees");
            f.Steer=.25f;Check(map.Degrees(f)==100&&f.Steer==.25f,"plot independent of degrees");
        }
        map.SetLock(car,720);
        Check(map.IsManual(car)&&map.Degrees(f)==90,"manual lock");
        f.Car=Gt3Catalog.Find("porsche_992_gt3_r");
        Check(!map.IsManual(f.Car)&&map.Degrees(f)==100,"override isolated by car");
        f.Car=car;map.SetLock(car,0);
        Check(!map.IsManual(car)&&map.Degrees(f)==100,"restore");
        f.Status=Mode.Paused;Check(float.IsNaN(map.Degrees(f)),"pause");
        f.Status=Mode.Live;f.Steer=float.NaN;Check(float.IsNaN(map.Degrees(f)),"missing reading");
        Console.WriteLine("PASS per-car wheel rotation, overrides, independent three-mode steering trace");
    }
}
}
