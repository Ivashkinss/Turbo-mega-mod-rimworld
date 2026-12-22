using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public sealed class Building_ClimatePanel : Building
    {
        private const float SectionArea = 36f;

        public Room ConditionedRoom
        {
            get
            {
                if (!Spawned) return null;
                Room room = this.GetRoom();
                return room != null && !room.UsesOutdoorTemperature ? room : null;
            }
        }

        public override void TickRare()
        {
            base.TickRare();
            if (!Spawned) return;

            var power = GetComp<CompPowerTrader>();
            var control = GetComp<CompTempControl>();
            Room room = ConditionedRoom;
            if (power == null || control == null) return;
            if (room == null || !FlickUtility.WantsToBeOn(this))
            {
                power.PowerOutput = 0f;
                return;
            }

            float indoor = room.Temperature;
            float target = control.TargetTemperature;
            power.PowerOutput = -FarmingPowerBudget.Climate(room.CellCount, indoor, target,
                ControlledFarming.BasePower("Heater"), ControlledFarming.BasePower("Cooler"),
                Map.mapTemperature.OutdoorTemp);
            if (!power.PowerOn) return;

            float delta = target - indoor;
            if (Mathf.Abs(delta) < 0.1f) return;
            float capacity = control.Props.energyPerSecond * (250f / 60f) * (room.CellCount / SectionArea);
            float change = GenTemperature.ControlTemperatureTempChange(Position, Map, delta > 0f ? capacity : -capacity, target);
            room.Temperature += change;
        }

        public override string GetInspectString()
        {
            string original = base.GetInspectString();
            string status = ConditionedRoom == null
                ? "TMM.BuildingClimate.NeedsRoom".Translate()
                : "TMM.BuildingClimate.Demand".Translate((-GetComp<CompPowerTrader>().PowerOutput).ToString("0"));
            return string.IsNullOrEmpty(original) ? status : original + "\n" + status;
        }
    }
}
