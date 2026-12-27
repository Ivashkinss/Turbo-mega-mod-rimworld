using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    [StaticConstructorOnStartup]
    public static class ComplexReceptionUI
    {
        static ComplexReceptionUI()
        {
            var method=AccessTools.Method(AccessTools.TypeByName("Hospitality.Mod_Hospitality"),"ToggleTabIfNeeded");
            if(method!=null)new Harmony("turbomegamod.reception.navigation").Patch(method,postfix:new HarmonyMethod(typeof(ComplexReceptionUI),"HideTabs"));
            LongEventHandler.ExecuteWhenFinished(HideTabs);
        }
        public static void HideTabs()
        {
            foreach(string name in new[]{"Guests","Patients"}){
                var def=DefDatabase<MainButtonDef>.GetNamedSilentFail(name);
                if(def!=null&&def.tabWindowClass!=null&&(def.tabWindowClass.FullName.StartsWith("Hospitality.")||def.tabWindowClass.FullName.StartsWith("Hospital.")))def.buttonVisible=false;
            }
        }
        private static object Guests(Map map){return map.components.FirstOrDefault(c=>c.GetType().FullName=="Hospitality.Hospitality_MapComponent");}
        private static System.Reflection.FieldInfo guestsWelcomeField;
        private static System.Reflection.MethodInfo hospitalIsOpenMethod;
        private static System.Reflection.MethodInfo freeMedicalBedsMethod;
        private static System.Reflection.MethodInfo getNextVisitMethod;
        private static System.Reflection.PropertyInfo fireTickProp;
        private static readonly Dictionary<string, System.Reflection.FieldInfo> cachedFields = new Dictionary<string, System.Reflection.FieldInfo>();
        private static readonly object[] factionArg = new object[1];
        private static WeakReference cachedNextVisitMapRef;
        private static int cachedNextVisitTick = int.MaxValue;
        private static int cachedNextVisitAt = -1000;

        private static System.Reflection.FieldInfo GetCachedField(object target, string fieldName)
        {
            if (target == null) return null;
            Type type = target.GetType();
            string key = type.FullName + "." + fieldName;
            System.Reflection.FieldInfo info;
            if (!cachedFields.TryGetValue(key, out info))
            {
                info = AccessTools.Field(type, fieldName);
                cachedFields[key] = info;
            }
            return info;
        }

        public static bool IsGuestsWelcome(Map map)
        {
            if (map == null) return false;
            object comp = Guests(map);
            if (comp == null) return false;
            if (guestsWelcomeField == null) guestsWelcomeField = AccessTools.Field(comp.GetType(), "guestsAreWelcome");
            return guestsWelcomeField != null && (bool)guestsWelcomeField.GetValue(comp);
        }

        public static bool IsClinicOpenNow(Map map)
        {
            if (map == null) return false;
            object hospital = Clinic.Hospital(map);
            if (hospital == null) return false;
            if (hospitalIsOpenMethod == null) hospitalIsOpenMethod = AccessTools.Method(hospital.GetType(), "IsOpen");
            return hospitalIsOpenMethod != null && (bool)hospitalIsOpenMethod.Invoke(hospital, null);
        }
        private static void Toggle(object target,string field,string label,string help,Rect rect,ref float y)
        {
            if(target==null)return;var member=GetCachedField(target,field);if(member==null)return;
            bool value=(bool)member.GetValue(target);var row=new Rect(0,y,rect.width,32);
            Widgets.CheckboxLabeled(row,label.Translate(),ref value);member.SetValue(target,value);
            if(help!=null)TooltipHandler.TipRegion(row,help.Translate());y+=38;
        }
        public static void GuestOptions(Building_ComplexDesk desk,Rect rect,ref float y)
        {
            var comp=Guests(desk.Map);
            Toggle(comp,"guestsAreWelcome","GuestsWelcome","GuestsWelcomeTooltip",rect,ref y);
            Toggle(comp,"refuseGuestsUntilWeHaveBeds","RefuseGuestsUntilBeds","RefuseGuestsUntilBedsTooltip",rect,ref y);
            Toggle(comp,"askForSafety","GuestsAskForSafety","GuestsAskForSafetyTooltip",rect,ref y);
            Toggle(comp,"guestsCanTakeFoodForFree","GuestsCanTakeFoodForFree","GuestsCanTakeFoodForFreeTooltip",rect,ref y);
            Toggle(comp,"defaultEntertain","ImproveRelationship",null,rect,ref y);
            Toggle(comp,"defaultMakeFriends","MakeFriends",null,rect,ref y);
            int now = Find.TickManager.TicksGame;
            bool sameMap = cachedNextVisitMapRef != null && object.ReferenceEquals(cachedNextVisitMapRef.Target, desk.Map);
            if (!sameMap || now < cachedNextVisitAt || now - cachedNextVisitAt >= 60)
            {
                cachedNextVisitMapRef = new WeakReference(desk.Map);
                cachedNextVisitAt = now;
                int next = int.MaxValue;
                if (comp != null && getNextVisitMethod == null) getNextVisitMethod = AccessTools.Method(comp.GetType(), "GetNextVisit");
                if (comp != null && getNextVisitMethod != null)
                {
                    var factions = Find.FactionManager.AllFactionsListForReading;
                    for (int i = 0; i < factions.Count; i++)
                    {
                        factionArg[0] = factions[i];
                        var visit = getNextVisitMethod.Invoke(comp, factionArg);
                        if (visit == null) continue;
                        if (fireTickProp == null) fireTickProp = AccessTools.Property(visit.GetType(), "FireTick");
                        if (fireTickProp == null) continue;
                        int due = (int)fireTickProp.GetValue(visit, null);
                        if (due < next) next = due;
                    }
                    factionArg[0] = null;
                }
                cachedNextVisitTick = next;
            }
            string timing=cachedNextVisitTick==int.MaxValue?"TMM.Services.NoGuestVisit".Translate().ToString():"TMM.Services.NextGuest".Translate((Math.Max(0,cachedNextVisitTick-now)/2500f).ToString("F1")).ToString();
            float height=Text.CalcHeight(timing,rect.width);Widgets.Label(new Rect(0,y,rect.width,height),timing);y+=height+15;
        }
        public static void SetHour(object hospital,int hour,bool open)
        {
            var field=GetCachedField(hospital,"openingHours");var hours=field.GetValue(hospital) as List<bool>;
            if(hours==null){hours=Enumerable.Repeat(false,24).ToList();field.SetValue(hospital,hours);}
            while(hours.Count<24)hours.Add(false);hours[hour]=open;
        }
        public static void ClinicOptions(Building_ComplexDesk desk,Rect rect,ref float y)
        {
            var hospital=Clinic.Hospital(desk.Map);if(hospital==null)return;
            Toggle(hospital,"openForBusiness","AcceptPatients","AcceptPatientsTooltip",rect,ref y);
            var acceptSurgeryField=GetCachedField(hospital,"AcceptSurgery");
            bool surgery=desk.surgeryAllowed&&(acceptSurgeryField!=null&&(bool)acceptSurgeryField.GetValue(hospital)),before=surgery;
            Widgets.CheckboxLabeled(new Rect(0,y,rect.width,32),"TMM.Complex.Surgery".Translate(),ref surgery);y+=38;
            if(before!=surgery){desk.surgeryAllowed=surgery;if(acceptSurgeryField!=null)acceptSurgeryField.SetValue(hospital,surgery);}
            if(hospitalIsOpenMethod==null)hospitalIsOpenMethod=AccessTools.Method(hospital.GetType(),"IsOpen");
            if(freeMedicalBedsMethod==null)freeMedicalBedsMethod=AccessTools.Method(hospital.GetType(),"FreeMedicalBeds");
            bool open=hospitalIsOpenMethod!=null&&(bool)hospitalIsOpenMethod.Invoke(hospital,null);
            int beds=freeMedicalBedsMethod!=null?(int)freeMedicalBedsMethod.Invoke(hospital,null):0;
            string status="TMM.Services.ClinicStatus".Translate((open?"TMM.Services.OpenNow":"TMM.Services.ClosedNow").Translate(),Math.Max(0,beds));
            Widgets.Label(new Rect(0,y,rect.width,32),status);y+=42;
            Widgets.Label(new Rect(0,y,rect.width,40),"TMM.Services.HoursHelp".Translate());y+=48;
            var hoursField=GetCachedField(hospital,"openingHours");
            var hours=hoursField==null?null:hoursField.GetValue(hospital) as List<bool>;
            for(int hour=0;hour<24;hour++){
                bool enabled=hours!=null&&hours.Count>hour&&hours[hour];var color=GUI.color;
                GUI.color=enabled?new Color(0.55f,1f,0.65f):Color.gray;
                var cell=new Rect((hour%12)*rect.width/12f,y+(hour/12)*40,rect.width/12f-3,32);
                if(Widgets.ButtonText(cell,hour.ToString("00")+":00"))SetHour(hospital,hour,!enabled);
                GUI.color=color;TooltipHandler.TipRegion(cell,"TMM.Services.HourTip".Translate(hour.ToString("00"),((hour+1)%24).ToString("00")));
            }
            y+=88;
            if(Widgets.ButtonText(new Rect(0,y,rect.width,32),"TMM.Services.AllDay".Translate()))for(int h=0;h<24;h++)SetHour(hospital,h,true);y+=44;
        }
        public static IEnumerable<Pawn> Roster(Building_ComplexDesk desk,bool patients)
        {
            if(desk==null||!desk.Spawned)return Enumerable.Empty<Pawn>();
            if(patients){var registry=Clinic.Patients(desk.Map);return registry==null?Enumerable.Empty<Pawn>():registry.Keys.Cast<Pawn>().Where(p=>p!=null&&Clinic.ActivePatient(p));}
            var comp=Guests(desk.Map);if(comp==null)return Enumerable.Empty<Pawn>();
            AccessTools.Method(comp.GetType(),"RefreshGuestListTotal").Invoke(comp,null);
            return (IEnumerable<Pawn>)AccessTools.Property(comp.GetType(),"PresentGuests").GetValue(comp,null);
        }
    }
    public sealed class Dialog_ComplexRoster : Window
    {
        private readonly Building_ComplexDesk desk;private readonly bool patients;private PawnTable table;
        public Dialog_ComplexRoster(Building_ComplexDesk desk,bool patients){this.desk=desk;this.patients=patients;forcePause=true;doCloseX=true;doCloseButton=true;absorbInputAroundWindow=true;}
        public override Vector2 InitialSize {get{return new Vector2(1100,700);}}
        public override void DoWindowContents(Rect rect)
        {
            if(desk==null||!desk.Spawned){Close();return;}
            if(table==null){
                var source=DefDatabase<PawnTableDef>.GetNamed(patients?"Patients":"Guests");
                var def=(PawnTableDef)AccessTools.Method(typeof(object),"MemberwiseClone").Invoke(source,null);
                def.columns=source.columns.Where(c=>patients||(c.defName!="AccommodationArea"&&c.defName!="ShoppingArea")).ToList();
                table=(PawnTable)Activator.CreateInstance(def.workerClass,new object[]{def,new Func<IEnumerable<Pawn>>(()=>ComplexReceptionUI.Roster(desk,patients)),(int)rect.width,(int)rect.height-50});
            }
            table.PawnTableOnGUI(Vector2.zero);
        }
    }
}
