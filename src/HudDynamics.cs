using System;
using System.Drawing;
using System.Globalization;

namespace KerbPulse {
internal sealed partial class PaintHUD {
    static string Reading(bool active,float value,string format){
        return active&&!float.IsNaN(value)?value.ToString(format,CultureInfo.InvariantCulture):"—";
    }
    void GDisplay(Sample f,int x,int y){
        float magnitude=f.PlanarG;
        Text("合成",x+12,y+21,14,label,Chinese);
        Number(Reading(f.Active,magnitude,"0.00"),x+133,y+20,26,white,84);
        Text("G",x+155,y+22,17,travel,Heavy,2);

        // Screen Y grows downwards. Use the raw ACC signs, independent of steering calibration.
        int cx=x+42,cy=y+68;
        using(var pen=new Pen(quiet,1.2f)){
            g.DrawEllipse(pen,cx-28,cy-28,56,56);
            pen.Color=edge;
            g.DrawEllipse(pen,cx-14,cy-14,28,28);
        }
        Line(cx-28,cy,cx+28,cy,edge);Line(cx,cy-28,cx,cy+28,edge);
        if(f.Active&&!float.IsNaN(magnitude)){
            float scale=28/Math.Max(2f,magnitude);
            float dx=cx+f.LateralG*scale,dy=cy-f.LongitudinalG*scale;
            Line(cx,cy,dx,dy,travel,2);
            Dot(dx,dy,5,asphalt);Dot(dx,dy,4,travel);
        }
        Text("横",x+82,y+54,14,label,Chinese);
        Text("纵",x+82,y+84,14,label,Chinese);
        const string signed="+0.00;-0.00;0.00";
        Number(Reading(f.Active,f.LateralG,signed),x+156,y+53,19,white,58);
        Number(Reading(f.Active,f.LongitudinalG,signed),x+156,y+83,19,white,58);
    }
    void FuelDisplay(Sample f,int x,int y){
        Text("余油",x+12,y+21,14,label,Chinese);
        Number(Value(f.Active,f.Fuel,true),x+133,y+20,26,white,84);
        Text("L",x+156,y+22,17,gold,Heavy,2);
        if(f.Active&&f.TankSize>0&&f.Fuel>=0){
            Rect(x+12,y+38,144,4,track);
            if(f.Fuel>0)Rect(x+12,y+38,144*Math.Min(1,f.Fuel/f.TankSize),4,gold);
        }
        Text("圈耗",x+12,y+61,14,label,Chinese);
        Number(Reading(f.Active,f.FuelPerLap,"0.00"),x+133,y+60,19,white,80);
        Text("L",x+156,y+61,14,label,Heavy,2);
        float laps=f.FuelLaps;
        bool fallback=f.Fuel>0&&float.IsNaN(f.AccFuelLaps)&&!float.IsNaN(laps);
        Text(fallback?"估算":"可跑",x+12,y+88,14,label,Chinese);
        Number(Value(f.Active,laps,true),x+133,y+87,20,white,80);
        Text("圈",x+156,y+88,14,label,Chinese,2);
    }
}
}
