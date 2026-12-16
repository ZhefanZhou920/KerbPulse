using System;
using System.Collections.Generic;

namespace KerbPulse {
internal static class Gt3CatalogTest {
    static void Check(bool ok,string message) {
        if(!ok)throw new Exception("GT3 catalog: "+message);
    }
    static void Locks(HashSet<string> labels,int degrees,params string[] ids) {
        foreach(string id in ids) {
            var car=Gt3Catalog.Find(id);
            Check(car.Id==id&&car.LockDegrees==degrees,id+" steering lock");
            Check(!string.IsNullOrWhiteSpace(car.Name)&&!string.IsNullOrWhiteSpace(car.Label),id+" display name");
            Check(labels.Add(car.Label),id+" duplicate HUD label");
        }
    }
    public static void Run() {
        var labels=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Locks(labels,480,"ferrari_488_gt3","ferrari_488_gt3_evo","mclaren_650s_gt3","mclaren_720s_gt3","mclaren_720s_gt3_evo");
        Locks(labels,516,"ford_mustang_gt3");
        Locks(labels,540,"bmw_m4_gt3");
        Locks(labels,566,"bmw_m6_gt3");
        Locks(labels,620,"honda_nsx_gt3","honda_nsx_gt3_evo","lamborghini_huracan_gt3","lamborghini_huracan_gt3_evo","lamborghini_huracan_gt3_evo2");
        Locks(labels,640,"amr_v8_vantage_gt3","amr_v12_vantage_gt3","bentley_continental_gt3_2016","bentley_continental_gt3_2018",
            "lexus_rc_f_gt3","mercedes_amg_gt3","mercedes_amg_gt3_evo","nissan_gt_r_gt3_2017","nissan_gt_r_gt3_2018");
        Locks(labels,720,"audi_r8_lms","audi_r8_lms_evo","audi_r8_lms_evo_ii","jaguar_g3","lamborghini_gallardo_rex");
        Locks(labels,800,"ferrari_296_gt3","porsche_991_gt3_r","porsche_991ii_gt3_r","porsche_992_gt3_r");
        Check(labels.Count==Gt3Catalog.Count,"unexpected model count");
        var ferrari=Gt3Catalog.Find(" Ferrari 296 GT3 \0padding");
        Check(ferrari.Id=="ferrari_296_gt3"&&ferrari.Label=="296 GT3"&&ferrari.Name=="Ferrari 296 GT3","296 identity");
        Check(Gt3Catalog.Find("296 GT3")==ferrari,"demo identity");
        Check(Gt3Catalog.Find("AUDI_R8_LMS_EVO2").Id=="audi_r8_lms_evo_ii","Evo II alias");
        Check(Gt3Catalog.Find("porsche_991_ii_gt3_r").Id=="porsche_991ii_gt3_r","991 II alias");
        foreach(string id in new[]{"bmw_m4_gt4","audi_r8_lms_gt2","porsche_992_gt3_cup","ferrari_488_challenge_evo","lamborghini_huracan_st_evo2"}) {
            var car=Gt3Catalog.Find(id);
            Check(car.LockDegrees==0&&car.Label!="ACC"&&!labels.Contains(car.Label),id+" other class");
        }
        foreach(string id in new[]{null,"","  ","ferrari_296","ferrari_296_gt3_test","unknown_gt3","porsche_992_gt3_r_2"}) {
            var car=Gt3Catalog.Find(id);
            Check(car.Id!=null&&car.LockDegrees==0&&car.Label=="ACC","unknown vehicle "+id);
        }
        Console.WriteLine("PASS {0} GT3 references, unique labels, aliases and unknown models",labels.Count);
    }
}
}
