using System;
using System.Collections.Generic;

namespace KerbPulse {
// Keep the normalised ACC signal intact. Only the trace uses a nonlinear scale.
internal sealed class SteeringMap {
    int curve=8;
    public int Curve {
        get{return curve;}
        set{if(value==0||value==8||value==16)curve=value;}
    }
    readonly Dictionary<string,int> overrides=new Dictionary<string,int>();
    public IEnumerable<KeyValuePair<string,int>> Overrides {get{return overrides;}}

    public void SetLock(Gt3Car car,int degrees){
        if(car==null||car.LockDegrees==0)return;
        if(degrees==0)overrides.Remove(car.Id);
        else if(degrees>=180&&degrees<=1440)overrides[car.Id]=degrees;
    }
    public bool IsManual(Gt3Car car){return car!=null&&overrides.ContainsKey(car.Id);}
    public int Total(Gt3Car car){
        if(car==null)return 0;
        int value;
        return overrides.TryGetValue(car.Id,out value)?value:car.LockDegrees;
    }
    public float Degrees(Sample sample){
        int total=Total(sample.Car);
        if(!sample.Active||total==0||float.IsInfinity(sample.Steer))return float.NaN;
        return Math.Max(-1f,Math.Min(1f,sample.Steer))*total*.5f;
    }

    static double Asinh(double x){return Math.Log(x+Math.Sqrt(1+x*x));}
    static readonly double Normal=Asinh(8),Strong=Asinh(16);
    public float Plot(float input){
        if(float.IsNaN(input)||float.IsInfinity(input))return float.NaN;
        float x=Math.Max(-1f,Math.Min(1f,input));
        if(Curve==0||x==0)return x;
        // Finite slope at centre avoids a jump across zero. Both stops stay at 100%.
        return (float)(Math.Sign(x)*Asinh(Math.Abs(x)*Curve)/(Curve==16?Strong:Normal));
    }
}
}
