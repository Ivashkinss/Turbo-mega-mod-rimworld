using System.Linq;
using RimWorld;
using Verse;

namespace TurboMegaMod
{
    // Native quest records present the existing gameplay state. The story director
    // and incident choice letters remain the owners of outcomes and side effects.
    public static class QuestJournal
    {
        public static Quest FindQuest(int id)
        {
            if (id < 0 || Find.QuestManager == null) return null;
            return Find.QuestManager.QuestsListForReading.FirstOrDefault(q => q.id == id);
        }

        public static Quest Create(string name, string description, QuestPart part)
        {
            if (Find.QuestManager == null || Find.UniqueIDsManager == null) return null;
            var quest = new Quest
            {
                id = Find.UniqueIDsManager.GetNextQuestID(),
                root = DefDatabase<QuestScriptDef>.GetNamed("TMM_JournalEntry"),
                name = name,
                description = description ?? string.Empty
            };
            quest.AddPart(part);
            Find.QuestManager.Add(quest);
            return quest;
        }

        public static Quest SyncStory(StoryContext context)
        {
            if (context == null || context.def == null || context.run == null) return null;
            StoryQuestRun run = context.run;
            Quest quest = FindQuest(run.nativeQuestId);
            if (quest == null && (run.status == StoryQuestStatus.Active || run.status == StoryQuestStatus.Offered))
            {
                quest = Create(StoryUtil.Format(context.def.label, context), StoryUtil.Format(context.def.letterText, context),
                    new QuestPart_TmmStoryRun { storyDef = run.quest, offerGen = run.gen });
                if (quest != null) run.nativeQuestId = quest.id;
            }
            if (quest == null || quest.Historical) return quest;
            if (run.status == StoryQuestStatus.Active && quest.State == QuestState.NotYetAccepted)
                quest.Accept(null);
            if (run.status == StoryQuestStatus.Completed)
                quest.End(QuestEndOutcome.Success, false);
            else if (run.status == StoryQuestStatus.Failed || run.status == StoryQuestStatus.Disabled)
                quest.End(QuestEndOutcome.Fail, false);
            else if (run.status == StoryQuestStatus.Declined)
                quest.End(QuestEndOutcome.Unknown, false);
            return quest;
        }

        public static void End(Quest quest, QuestEndOutcome outcome)
        {
            if (quest != null && !quest.Historical) quest.End(outcome, false);
        }
    }

    public sealed class QuestPart_TmmStoryRun : QuestPart
    {
        public string storyDef;
        public int offerGen;

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            if (signal.tag != quest.InitiateSignal) return;
            SparkStory story = SparkStory.Instance;
            if (story != null)
                story.Accept(story.RunFor(storyDef), offerGen);
        }

        public override string DescriptionPart
        {
            get
            {
                SparkStory story = SparkStory.Instance;
                StoryQuestRun run = story == null ? null : story.RunFor(storyDef);
                if (run == null || run.status != StoryQuestStatus.Active || run.Def == null ||
                    run.stage < 0 || run.stage >= run.Def.stages.Count || run.nativeQuestId != quest.id) return null;
                StoryStage stage = run.Def.stages[run.stage];
                string description = "TMM.Journal.Objective".Translate(
                    stage.Objective(story.Context(run)));
                if (!stage.text.NullOrEmpty()) description += "\n" + StoryUtil.Format(stage.text, story.Context(run));
                if (run.pendingChoice) description += "\n" + "TMM.Journal.ChooseInLetter".Translate();
                return description;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref storyDef, "storyDef");
            Scribe_Values.Look(ref offerGen, "offerGen");
        }
    }

    public sealed class QuestPart_TmmFactionDecision : QuestPart_RequirementsToAccept
    {
        public Pawn patient;

        public override string DescriptionPart
        {
            get
            {
                if (quest.State == QuestState.Ongoing && patient != null)
                    return "TMM.Journal.HealPatient".Translate(patient.LabelShort).ToString();
                return null;
            }
        }

        public override AcceptanceReport CanAccept()
        {
            return "TMM.Journal.ChooseInLetter".Translate().ToString();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref patient, "patient");
        }
    }
}
