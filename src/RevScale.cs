using System;
using System.Collections.Generic;

namespace KerbPulse {
internal sealed class RevScale {
    readonly Dictionary<string,int> limits=new Dictionary<string,int>();
    public IEnumerable<KeyValuePair<string,int>> Overrides {get{return limits;}}
    public static bool CanSet(Gt3Car car){
        return car!=null&&car.Id.Length>0&&car.Id.Length<=33&&car.Name!="Unknown"&&
            car.Id.IndexOfAny(new[]{'=', '\r', '\n'})<0;
    }
    public bool Manual(Gt3Car car){return car!=null&&limits.ContainsKey(car.Id);}
    public void Set(Gt3Car car,int rpm){
        if(!CanSet(car))return;
        if(rpm==0)limits.Remove(car.Id);
        else if(rpm>=2000&&rpm<=20000)limits[car.Id]=rpm;
    }
    public int Target(Sample f,bool automatic=false){
        int rpm;
        if(automatic||f.Car==null||!limits.TryGetValue(f.Car.Id,out rpm))
            rpm=f.Car!=null&&f.Car.Id=="ferrari_296_gt3"?7000:f.MaxRpm;
        return f.MaxRpm>0?Math.Min(f.MaxRpm,rpm):rpm;
    }
    // Reserve the last ten LEDs for the final 1000 RPM. Never round up to full.
    public int Lights(Sample f){
        int target=Target(f);
        if(!f.Active||f.Rpm<0||target<=0)return -1;
        int span=Math.Min(1000,target/2),start=target-span;
        if(f.Rpm>=target)return 20;
        return f.Rpm<start?10*f.Rpm/start:10+10*(f.Rpm-start)/span;
    }
}
}
