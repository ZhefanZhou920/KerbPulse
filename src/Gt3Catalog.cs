using System;
using System.Collections.Generic;

namespace KerbPulse {
internal sealed class Gt3Car {
    public readonly string Id,Name,Label;
    public readonly int LockDegrees; // Full steering-wheel travel, left stop to right stop. Zero = unavailable.
    internal Gt3Car(string id,string name,string label,int lockDegrees) {
        Id=id;Name=name;Label=label;LockDegrees=lockDegrees;
    }
}

internal static class Gt3Catalog {
    // The static page supplies carModel. Steering lock is a per-model reference.
    // Use twice the per-side angle in TinyPedal's MoTeC-verified ACC_MAX_STEERING_RANGE:
    // https://github.com/TinyPedal/pyACCSharedMemory/blob/cb0ac3c69c7b2a55221003f4d1d8ee106d25cc22/acc_enum.py#L654-L709
    // Prefer these telemetry references for the M4, M6 and NSX Evo even where wheel setup guides differ.
    // Cross-checks: https://github.com/Havner/acc-steering-lock/blob/master/Plugin.cs
    // https://coachdaveacademy.com/tutorials/correct-steering-locks-and-ratios-in-acc/
    // https://simracingsetup.com/assetto-corsa/acc-steering-lock-settings/
    static readonly Dictionary<string,Gt3Car> Models=new Dictionary<string,Gt3Car>(StringComparer.OrdinalIgnoreCase);
    public static int Count {get{return Models.Count;}}
    static void Add(string id,string name,string label,int degrees) {
        Models.Add(id,new Gt3Car(id,name,label,degrees));
    }
    static Gt3Catalog() {
        Add("amr_v12_vantage_gt3","Aston Martin V12 Vantage GT3","AMR V12",640);
        Add("amr_v8_vantage_gt3","Aston Martin V8 Vantage GT3","AMR V8",640);
        Add("audi_r8_lms","Audi R8 LMS GT3","R8 LMS",720);
        Add("audi_r8_lms_evo","Audi R8 LMS GT3 Evo","R8 Evo",720);
        Add("audi_r8_lms_evo_ii","Audi R8 LMS GT3 Evo II","R8 Evo II",720);
        Add("bentley_continental_gt3_2016","Bentley Continental GT3 2016","Bentley 16",640);
        Add("bentley_continental_gt3_2018","Bentley Continental GT3 2018","Bentley 18",640);
        Add("bmw_m4_gt3","BMW M4 GT3","M4 GT3",540);
        Add("bmw_m6_gt3","BMW M6 GT3","M6 GT3",566);
        Add("ferrari_296_gt3","Ferrari 296 GT3","296 GT3",800);
        Add("ferrari_488_gt3","Ferrari 488 GT3","488 GT3",480);
        Add("ferrari_488_gt3_evo","Ferrari 488 GT3 Evo","488 Evo",480);
        Add("ford_mustang_gt3","Ford Mustang GT3","Mustang",516);
        Add("honda_nsx_gt3","Honda NSX GT3","NSX GT3",620);
        Add("honda_nsx_gt3_evo","Honda NSX GT3 Evo","NSX Evo",620);
        Add("jaguar_g3","Emil Frey Jaguar G3","Jaguar G3",720);
        Add("lamborghini_gallardo_rex","Reiter Engineering Lamborghini Gallardo R-EX","R-EX",720);
        Add("lamborghini_huracan_gt3","Lamborghini Huracan GT3","Huracan",620);
        Add("lamborghini_huracan_gt3_evo","Lamborghini Huracan GT3 Evo","Hur. Evo",620);
        Add("lamborghini_huracan_gt3_evo2","Lamborghini Huracan GT3 Evo2","Hur. Evo2",620);
        Add("lexus_rc_f_gt3","Lexus RC F GT3","RC F GT3",640);
        Add("mclaren_650s_gt3","McLaren 650S GT3","650S GT3",480);
        Add("mclaren_720s_gt3","McLaren 720S GT3","720S GT3",480);
        Add("mclaren_720s_gt3_evo","McLaren 720S GT3 Evo","720S Evo",480);
        Add("mercedes_amg_gt3","Mercedes-AMG GT3","AMG GT3",640);
        Add("mercedes_amg_gt3_evo","Mercedes-AMG GT3 Evo","AMG Evo",640);
        Add("nissan_gt_r_gt3_2017","Nissan GT-R Nismo GT3 2017","GT-R 17",640);
        Add("nissan_gt_r_gt3_2018","Nissan GT-R Nismo GT3 2018","GT-R 18",640);
        Add("porsche_991_gt3_r","Porsche 911 (991) GT3 R","991 R",800);
        Add("porsche_991ii_gt3_r","Porsche 911 (991 II) GT3 R","991 II R",800);
        Add("porsche_992_gt3_r","Porsche 911 (992) GT3 R","992 R",800);
    }

    public static Gt3Car Find(string id) {
        id=id??"";
        int end=id.IndexOf('\0');
        if(end>=0)id=id.Substring(0,end);
        id=id.Trim().Replace(' ','_').Replace('-','_');
        Gt3Car model;
        if(Models.TryGetValue(id,out model))return model;
        id=id.ToLowerInvariant();
        // Only match exact aliases. E.g. a 911 GT3 Cup is a different class.
        switch(id) {
            case "296_gt3":return Models["ferrari_296_gt3"]; // Local demo.
            case "audi_r8_lms_evo_2":
            case "audi_r8_lms_evo2":return Models["audi_r8_lms_evo_ii"];
            case "lamborghini_huracan_gt3_evo_2":return Models["lamborghini_huracan_gt3_evo2"];
            case "porsche_991_ii_gt3_r":return Models["porsche_991ii_gt3_r"];
            case "bmw_m2_cs_racing":return new Gt3Car(id,"BMW M2 CS Racing","M2 CS",0);
            case "lamborghini_huracan_st":
            case "lamborghini_huracan_st_evo2":return new Gt3Car(id,"Lamborghini Super Trofeo","Lambo ST",0);
            case "ferrari_488_challenge_evo":return new Gt3Car(id,"Ferrari 488 Challenge Evo","488 Ch.",0);
            case "porsche_935":return new Gt3Car(id,"Porsche 935","935 GT2",0);
        }
        if(id.EndsWith("_cup",StringComparison.Ordinal))return new Gt3Car(id,"Cup","Cup",0);
        if(id.Contains("_gt4"))return new Gt3Car(id,"GT4","GT4",0);
        if(id.Contains("_gt2"))return new Gt3Car(id,"GT2","GT2",0);
        return new Gt3Car(id,"Unknown","ACC",0);
    }
}
}
