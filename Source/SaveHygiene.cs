using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TurboMegaMod
{
    /// <summary>
    /// Before every save (manual and autosave go through GameDataSaveLoader.SaveGame) drop family relations that point
    /// at pawns already discarded by the world pawn GC or destroyed. Such relations are saved as references to objects
    /// that are not saved, and the game then logs "Could not resolve reference" on load. This can happen to colonists
    /// and heroes whose relatives the GC removed, so it is fixed here for every pawn, not only ours.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class SaveHygiene
    {
        static SaveHygiene()
        {
            var save = AccessTools.Method(typeof(GameDataSaveLoader), "SaveGame", new Type[] { typeof(string) });
            if (save == null) { Log.Warning("[TMM] SaveHygiene: GameDataSaveLoader.SaveGame(string) not found; dangling relations are not cleaned before saving."); return; }
            new Harmony("colonyproject.integrated.savehygiene").Patch(save, prefix: new HarmonyMethod(typeof(SaveHygiene), "Prefix_SaveGame"));
        }

        public static void Prefix_SaveGame()
        {
            try { CleanDanglingRelations(); }
            catch (Exception ex) { Log.Warning("[TMM] SaveHygiene skipped: " + ex.Message); }
        }

        /// Returns how many relations were removed. A relation is dangling when the other pawn will not be written
        /// to the save: it is not on a map, not a world pawn and not held anywhere in the world (caravans, outposts,
        /// transporters, corpses and other holders are all included).
        public static int CleanDanglingRelations()
        {
            if (Current.Game == null || Find.World == null) return 0;
            HashSet<Pawn> saved = new HashSet<Pawn>();
            foreach (Pawn p in PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead) if (p != null) saved.Add(p);
            if (Find.WorldPawns != null) foreach (Pawn p in Find.WorldPawns.AllPawnsAliveOrDead) if (p != null) saved.Add(p);
            List<Thing> held = new List<Thing>();
            ThingOwnerUtility.GetAllThingsRecursively(Find.World, held, true, null);
            foreach (Map m in Find.Maps) ThingOwnerUtility.GetAllThingsRecursively(m, held, true, null);
            for (int i = 0; i < held.Count; i++)
            {
                Pawn hp = held[i] as Pawn;
                if (hp != null) { saved.Add(hp); continue; }
                Corpse c = held[i] as Corpse;
                if (c != null && c.InnerPawn != null) saved.Add(c.InnerPawn);
            }
            if (Find.QuestManager != null)
            {
                foreach (Quest q in Find.QuestManager.QuestsListForReading)
                {
                    if (q == null || q.PartsListForReading == null) continue;
                    foreach (QuestPart qp in q.PartsListForReading)
                    {
                        QuestPart_DropPods dp = qp as QuestPart_DropPods;
                        if (dp != null && dp.Things != null)
                        {
                            foreach (Thing t in dp.Things)
                            {
                                Pawn qpawn = t as Pawn;
                                if (qpawn != null) saved.Add(qpawn);
                            }
                        }
                    }
                }
            }
            int removed = 0;
            List<DirectPawnRelation> dead = new List<DirectPawnRelation>();
            foreach (Pawn p in saved)
            {
                if (p.relations == null || p.Discarded) continue;
                List<DirectPawnRelation> rels = p.relations.DirectRelations;
                dead.Clear();
                for (int j = 0; j < rels.Count; j++)
                {
                    DirectPawnRelation r = rels[j];
                    if (r == null) continue;
                    Pawn other = r.otherPawn;
                    if (other == null || other.Discarded) { dead.Add(r); continue; }
                    if (saved.Contains(other)) continue;
                    if (IsCertainlyUnsaved(other)) { dead.Add(r); continue; }

                    // Not found in the traversal is not proof that the pawn is unsaved: quest parts and other mods
                    // can save a pawn deeply without any holder. Only null and Discarded are removed (Codex, 22.11).
                    if (Prefs.DevMode)
                    {
                        Log.Message("[TMM] SaveHygiene: relation of " + p.LabelShort + " to " + other.LabelShort + " not seen in known holders (kept).");
                    }
                }
                for (int j = 0; j < dead.Count; j++)
                {
                    try { p.relations.RemoveDirectRelation(dead[j]); removed++; }
                    catch (Exception ex) { Log.Warning("[TMM] SaveHygiene: could not remove a relation of " + p.LabelShort + ": " + ex.Message); }
                }
            }
            removed += CleanRelationshipRecords(saved);
            if (removed > 0) Log.Message("[TMM] SaveHygiene: removed " + removed + " relation(s) to pawns that are not saved.");
            return removed;
        }

        /// A pawn nothing will write to the save: no holder at all (so no caravan, container, corpse or map), not a
        /// world pawn, not reserved by any quest (quest parts may deep-save holderless pawns) and not kidnapped.
        /// Only such pawns are dropped beyond null/Discarded; anything uncertain is kept (Codex rule, 22.11).
        private static bool IsCertainlyUnsaved(Pawn p)
        {
            if (p == null) return true;
            if (p.Spawned || p.ParentHolder != null) return false;
            if (Find.WorldPawns != null && Find.WorldPawns.Contains(p)) return false;
            if (QuestUtility.IsReservedByQuestOrQuestBeingGenerated(p)) return false;
            if (Find.FactionManager != null)
            {
                foreach (Faction f in Find.FactionManager.AllFactionsListForReading)
                {
                    if (f != null && f.kidnapped != null && f.kidnapped.KidnappedPawnsListForReading.Contains(p)) return false;
                }
            }
            return true;
        }
        /// RimWorld 1.6+ keeps a world-level journal of relationships (Find.RelationshipRecords) that references pawns
        /// too. Drop references to pawns that will not be saved and let vanilla purge records left without references.
        /// Reflection keeps this compiling against older references.
        private static int CleanRelationshipRecords(HashSet<Pawn> saved)
        {
            int removed = 0;
            try
            {
                System.Reflection.PropertyInfo prop = AccessTools.Property(typeof(Find), "RelationshipRecords");
                object records = prop != null ? prop.GetValue(null, null) : null;
                if (records == null) return 0;
                System.Collections.IEnumerable dict = AccessTools.Property(records.GetType(), "Records").GetValue(records, null) as System.Collections.IEnumerable;
                if (dict == null) return 0;
                List<object> recs = new List<object>();
                foreach (object kv in dict) recs.Add(kv.GetType().GetProperty("Value").GetValue(kv, null));
                foreach (object rec in recs)
                {
                    if (rec == null) continue;
                    System.Collections.IEnumerable refs = AccessTools.Property(rec.GetType(), "References").GetValue(rec, null) as System.Collections.IEnumerable;
                    if (refs == null) continue;
                    List<Pawn> gone = new List<Pawn>();
                    foreach (object o in refs)
                    {
                        Pawn rp = o as Pawn;
                        if (rp == null) continue;
                        if (rp.Discarded) { gone.Add(rp); continue; }
                        if (saved.Contains(rp)) continue;
                        if (IsCertainlyUnsaved(rp)) { gone.Add(rp); continue; }
                        if (Prefs.DevMode) Log.Message("[TMM] SaveHygiene: journal reference to " + rp.LabelShort + " not seen in known holders (kept).");
                    }
                    System.Reflection.MethodInfo remove = AccessTools.Method(rec.GetType(), "RemoveReference");
                    foreach (Pawn g in gone) { remove.Invoke(rec, new object[] { g }); removed++; }
                }
            }
            catch (Exception ex) { Log.Warning("[TMM] SaveHygiene: relationship records skipped: " + ex.Message); }
            return removed;
        }
    }
}
