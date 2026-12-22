using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorld;
using TurboMegaMod;
using Verse;

public sealed class QuestJournalProbe : MapComponent
{
    private readonly bool enabled = Environment.GetCommandLineArgs().Contains("-tmm-quest-journal-fresh");
    private readonly List<string> checks = new List<string>();
    private bool finished;
    private int age;
    public QuestJournalProbe(Map map) : base(map) { }

    public override void MapComponentTick()
    {
        if (!enabled || finished || ++age != 15) return;
        try
        {
            SparkStory story = SparkStory.Instance;
            CheckStory(story, "success", "done", QuestState.EndedSuccess);
            CheckStory(story, "failure", "failed", QuestState.EndedFailed);
            var letter = FactionEventHelper.SendChoiceLetter("Probe offer", "Probe choice", LetterDefOf.NeutralEvent,
                LookTargets.Invalid, null, FactionEventChoiceKind.VaultTecSupplyCaravan,
                map, null, null, null, 50, 0, 0f);
            Quest entry = letter.quest;
            Check(entry != null && Find.QuestManager.QuestsListForReading.Contains(entry) &&
                entry.State == QuestState.NotYetAccepted, "Faction offer linked to Quests");
            DiaOption decline = letter.BuildOptions().Last();
            decline.action();
            Check(entry.State == QuestState.EndedFailed, "Declining a faction offer ends its quest");
            Check(DefDatabase<QuestScriptDef>.GetNamedSilentFail(RecruitOffers.DefName) != null,
                "Recruitment continues to use its original quest script");
            Report(null);
        }
        catch (Exception ex) { Report(ex.ToString()); }
    }

    private void CheckStory(SparkStory story, string name, string outcome, QuestState expected)
    {
        var def = new StoryQuestDef { defName = "TMM_JournalProbe_" + name, label = "Journal " + name,
            letterText = "Choose whether to proceed." };
        def.stages.Add(new ProbeObjective { label = "Probe objective", text = "Current objective details.", Result = outcome });
        DefDatabase<StoryQuestDef>.Add(def);
        var run = story.Offer(def);
        Quest entry = QuestJournal.FindQuest(run.nativeQuestId);
        Check(entry != null && entry.State == QuestState.NotYetAccepted &&
            Find.QuestManager.QuestsListForReading.Contains(entry), "Story offer visible " + name);
        var letter = Find.LetterStack.LettersListForReading.OfType<StoryChoiceLetter>().Single(l => l.storyQuest == def.defName);
        Check(letter.quest == entry, "Offer letter links its quest " + name);
        entry.Accept(null);
        Check(entry.State == QuestState.Ongoing && run.status == StoryQuestStatus.Active &&
            !Find.LetterStack.LettersListForReading.Contains(letter), "Accepting in Quests starts the story " + name);
        Check(entry.PartsListForReading.Any(p => (p.DescriptionPart ?? "").Contains("Probe objective")),
            "Active objective shown " + name);
        story.DirectorTick();
        Check(entry.State == expected, "Native completion reflects story outcome " + name);
    }

    private sealed class ProbeObjective : StoryStage
    {
        public string Result;
        public override string Mechanic { get { return "quest-journal-probe"; } }
        public override string Tick(StoryContext context) { return Result; }
    }

    private void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
        checks.Add(detail);
    }

    private void Report(string issue)
    {
        finished = true;
        string data = "{\"passed\":" + (issue == null ? "true" : "false") +
            ",\"checks\":[\"" + string.Join("\",\"", checks.ToArray()) + "\"],\"errors\":[" +
            (issue == null ? "" : "\"" + issue.Replace("\\", "/").Replace("\"", "'").Replace("\r", "").Replace("\n", " ") + "\"") + "]}";
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "QuestJournalProbe.json"), data);
    }
}
