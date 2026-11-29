using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TurboMegaMod;
using UnityEngine;
using Verse;
using Verse.AI;

[StaticConstructorOnStartup]
public static class RansomPolicyLaunch
{
    // Block only placement. Production creates, owns, saves and retries the real coins.
    public static bool block=true;
    static RansomPolicyLaunch(){
        var args=Environment.GetCommandLineArgs();if(!args.Any(a=>a=="-tmm-ransom-policy-probe"||a=="-tmm-ransom-policy-reload"))return;
        var h=new Harmony("tmm.test.ransom.policy.placement");
        foreach(var m in typeof(GenPlace).GetMethods().Where(m=>m.Name=="TryPlaceThing"&&m.ReturnType==typeof(bool)&&m.GetParameters()[0].ParameterType==typeof(Thing)))h.Patch(m,prefix:new HarmonyMethod(typeof(RansomPolicyLaunch),"Place"));
        if(args.Contains("-tmm-ransom-policy-reload"))LongEventHandler.ExecuteWhenFinished(()=>GameDataSaveLoader.LoadGame("TMM-FactionRansomPolicy"));
    }
    private static bool Place(Thing __0,ref bool __result){if(!block||__0.def!=ThingDefOf.Silver)return true;__result=false;return false;}
}
public sealed class FactionRansomPolicyProbe:MapComponent
{
    private Building_ComplexDesk desk;
    private Pawn accepted,refused,unoffered;
    private Faction first,second,third;
    private int floorBefore,checks,frames,acceptedPrice,refusedPrice;
    private bool done,ui,saved;
    private string error;
    private List<int> cashIds=new List<int>();
    private Dialog_WorkBuyout window;
    private FactionRansoms Book{get{return Current.Game.GetComponent<FactionRansoms>();}}
    private int Floor{get{return map.listerThings.ThingsOfDef(ThingDefOf.Silver).Where(t=>t.Spawned).Sum(t=>t.stackCount);}}
    public FactionRansomPolicyProbe(Map map):base(map){}
    private static string Q(string s){return "\""+s.Replace("\\","\\\\").Replace("\"","\\\"").Replace("\r","\\r").Replace("\n","\\n")+"\"";}
    private void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
    private static void Wait(Pawn pawn){var j=JobMaker.MakeJob(JobDefOf.Wait);j.expiryInterval=600000;pawn.jobs.StartJob(j,JobCondition.InterruptForced);}
    private Building Build(string name,IntVec3 cell){var d=DefDatabase<ThingDef>.GetNamed(name);var b=(Building)ThingMaker.MakeThing(d,d.MadeFromStuff?ThingDefOf.Steel:null);b.SetFaction(Faction.OfPlayer);return (Building)GenSpawn.Spawn(b,cell,map);}
    private Pawn Slave(Faction home,IntVec3 cell){var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,home,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forcedXenotype:XenotypeDefOf.Baseliner,fixedBiologicalAge:30,allowDead:false,allowDowned:false,allowAddictions:false));GenSpawn.Spawn(p,cell,map);p.guest.SetGuestStatus(Faction.OfPlayer,GuestStatus.Slave);foreach(var w in DefDatabase<WorkTypeDef>.AllDefsListForReading)p.workSettings.SetPriority(w,0);p.inventory.innerContainer.ClearAndDestroyContents();p.needs.food.CurLevelPercentage=1;p.needs.rest.CurLevelPercentage=1;Wait(p);Check(p.IsSlaveOfColony&&p.HomeFaction==home,"Native slave lost original faction");return p;}
    private void RandomState(Pawn pawn,int chance){
        Rand.PushState(54321);float before,after;try{before=Rand.Value;FactionRansoms.WillFactionAccept(pawn,chance);after=Rand.Value;}finally{Rand.PopState();}
        Rand.PushState(54321);try{Check(before==Rand.Value&&after==Rand.Value,"Outer RNG changed at "+chance+"%");}finally{Rand.PopState();}
    }
    private void Fresh(){
        map.fogGrid.ClearAllFog();foreach(var p in map.mapPawns.FreeColonistsSpawned)Wait(p);
        foreach(var c in new CellRect(35,35,30,26)){foreach(var t in c.GetThingList(map).ToArray())if(t is Building||t is Plant||t is Filth){if(t.def.destroyable)t.Destroy();else t.DeSpawn();}map.terrainGrid.SetTerrain(c,TerrainDefOf.Soil);map.roofGrid.SetRoof(c,null);}
        Area_Allowed area;map.areaManager.TryMakeNewAllowed(out area);foreach(var c in new CellRect(36,36,24,21))area[c]=true;
        desk=(Building_ComplexDesk)Build("TMM_ComplexDesk",new IntVec3(40,0,37));desk.area=area;desk.vipChance=0;desk.ApplyServiceAreas();
        first=Find.FactionManager.AllFactionsListForReading.First(f=>!f.IsPlayer&&f.def.humanlikeFaction&&!f.defeated&&!f.HostileTo(Faction.OfPlayer)&&f.def.defName!="TMM_HellFaction");
        second=FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(first.def));Find.FactionManager.Add(second);
        third=Find.FactionManager.AllFactionsListForReading.First(f=>!f.IsPlayer&&f!=first&&f!=second);
        unoffered=Slave(first,new IntVec3(48,0,43));
        var normal=FactionRansoms.Quote(unoffered,100);
        var cheap=FactionRansoms.Quote(unoffered,50);
        var dear=FactionRansoms.Quote(unoffered,200);
        Check(normal.IsAllowed&&cheap.IsAllowed&&dear.IsAllowed&&normal.AcceptanceChance==normal.BaseAcceptanceChance
            &&cheap.AcceptanceChance>normal.AcceptanceChance&&dear.AcceptanceChance<normal.AcceptanceChance
            &&dear.ExpectedSilver<=normal.ExpectedSilver,"Price and odds differ from the fixed policy");
        Check(FactionRansoms.Offer(unoffered,1001)==null&&Book.Entry(unoffered)==null,"Invalid quote created an offer");
        RandomState(unoffered,50);RandomState(unoffered,100);RandomState(unoffered,200);
        accepted=Slave(first,new IntVec3(41,0,43));refused=Slave(second,new IntVec3(44,0,46));
        Check(FactionRansoms.Quote(refused,100).BaseAcceptanceChance==normal.BaseAcceptanceChance,"Same faction Def has different odds");
        for(int i=0;!FactionRansoms.WillFactionAccept(accepted,50)&&i<64;i++){accepted.Destroy();accepted=Slave(first,new IntVec3(41,0,43));}
        for(int i=0;FactionRansoms.WillFactionAccept(refused,200)&&i<64;i++){refused.Destroy();refused=Slave(second,new IntVec3(44,0,46));}
        acceptedPrice=FactionRansoms.Quote(accepted,50).PriceSilver;refusedPrice=FactionRansoms.Quote(refused,200).PriceSilver;
        floorBefore=Floor;
        var a=FactionRansoms.Offer(accepted,50);
        Check(a!=null&&a.agreed&&a.targetAmount==acceptedPrice&&a.EscrowCoins==acceptedPrice,"Accepted quote or escrow differs from preview");
        cashIds=a.GetDirectlyHeldThings().Select(t=>t.thingIDNumber).OrderBy(i=>i).ToList();
        var b=FactionRansoms.Offer(refused,200);
        Check(b!=null&&!b.agreed&&b.targetAmount==refusedPrice&&b.TotalFundedCoins==0,"Refusal changed quote or created silver");
        Check(FactionRansoms.Offer(accepted,1000)==a&&FactionRansoms.Offer(refused,50)==b&&Floor==floorBefore,"Repeated offer changed terms or paid twice");
        saved=true;GameDataSaveLoader.SaveGame("TMM-FactionRansomPolicy");Check(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-FactionRansomPolicy")),"Actual policy save missing");Finish(false);
    }
    private void Reload(){
        Check(saved&&first!=null&&second!=null&&third!=null&&first!=second&&first.def==second.def,"Faction references lost on real load");
        Check(FactionRansoms.Quote(accepted,100).BaseAcceptanceChance==FactionRansoms.Quote(refused,100).BaseAcceptanceChance,"Fixed faction odds differed after load");
        var a=Book.Entry(accepted);var b=Book.Entry(refused);
        Check(a!=null&&a.agreed&&a.targetAmount==acceptedPrice&&a.originalFaction==first&&a.EscrowCoins==acceptedPrice&&a.placedAmount==0,"Accepted escrow/terms changed on load");
        Check(a.GetDirectlyHeldThings().Select(t=>t.thingIDNumber).OrderBy(i=>i).SequenceEqual(cashIds),"Loaded escrow does not contain the original physical coin stacks");
        Check(b!=null&&!b.agreed&&b.targetAmount==refusedPrice&&b.originalFaction==second&&b.TotalFundedCoins==0,"Refused offer changed on load");
        Check(Floor==floorBefore&&Book.totalRansomIncome==0,"Loading created receipts");
        RansomPolicyLaunch.block=false;Book.ProcessPendingEscrow(map);Book.ProcessPendingEscrow(map);
        Check(a.IsFullyPaid&&a.EscrowCoins==0&&Floor==floorBefore+acceptedPrice&&Book.totalRansomIncome==acceptedPrice,"Real post-load payment lost or duplicated coins");
        Check(map.GetComponent<HousekeepingLedger>().received==0&&desk.hotelIncome==0,"Faction money became room revenue");
        Check(FactionRansoms.Offer(accepted,1)==a&&Floor==floorBefore+acceptedPrice&&Book.totalRansomIncome==acceptedPrice,"Repeated paid offer created money");
        int goodwill=first.GoodwillWith(Faction.OfPlayer);Check(FactionRansoms.Deceive(accepted)&&a.deceived&&first.GoodwillWith(Faction.OfPlayer)==goodwill,"Policy changes bypassed deception history or goodwill rules");
        Finish(true);
    }
    public override void ExposeData(){base.ExposeData();Scribe_References.Look(ref desk,"ppDesk");Scribe_References.Look(ref accepted,"ppAccepted");Scribe_References.Look(ref refused,"ppRefused");Scribe_References.Look(ref unoffered,"ppUnoffered");Scribe_References.Look(ref first,"ppFirst");Scribe_References.Look(ref second,"ppSecond");Scribe_References.Look(ref third,"ppThird");Scribe_Values.Look(ref floorBefore,"ppFloor");Scribe_Values.Look(ref acceptedPrice,"ppAcceptedPrice",1200);Scribe_Values.Look(ref refusedPrice,"ppRefusedPrice",1600);Scribe_Values.Look(ref saved,"ppSaved");Scribe_Collections.Look(ref cashIds,"ppCashIds",LookMode.Value);}
    public override void MapComponentUpdate(){bool reload=Environment.GetCommandLineArgs().Contains("-tmm-ransom-policy-reload");if(done||Find.CurrentMap!=map||(!reload&&!Environment.GetCommandLineArgs().Contains("-tmm-ransom-policy-probe")))return;try{if(reload)Reload();else Fresh();}catch(Exception e){error=e.ToString();Finish(reload);}}
    private void Finish(bool reload){done=true;File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,reload?"FactionRansomPolicyReloadProbe.json":"FactionRansomPolicyProbe.json"),"{\"passed\":"+(error==null?"true":"false")+",\"checks\":"+checks+",\"errors\":"+(error==null?"[]":"["+Q(error)+"]")+"}");}
    public override void MapComponentOnGUI(){
        if(!done||desk==null||Event.current.type!=EventType.Repaint||!Environment.GetCommandLineArgs().Contains("-tmm-ransom-policy-probe"))return;
        if(!ui){ui=true;string failure=null;try{var font=Text.Font;var anchor=Text.Anchor;var color=GUI.color;bool wrap=Text.WordWrap;window=new Dialog_WorkBuyout(unoffered);window.DoWindowContents(new Rect(0,0,684,666));if(Text.Font!=font||Text.Anchor!=anchor||GUI.color!=color||Text.WordWrap!=wrap)throw new Exception("Policy window leaked GUI state");new Dialog_WorkBuyout(unoffered).DoWindowContents(new Rect(0,0,660,610));}catch(Exception e){failure=e.ToString();}
            File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,"FactionRansomPolicyUiProbe.json"),"{\"passed\":"+(failure==null?"true":"false")+",\"visualLayoutInspected\":false,\"error\":"+(failure==null?"null":Q(failure))+"}");return;}
        frames++;if(frames==2)Find.WindowStack.Add(window);if(frames==12)AccessTools.Method(AccessTools.TypeByName("UnityEngine.ScreenCapture"),"CaptureScreenshot",new[]{typeof(string)}).Invoke(null,new object[]{Path.Combine(GenFilePaths.SaveDataFolderPath,"FactionRansomPolicy.png")});if(frames==24){window.Close();Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;}
    }
}
