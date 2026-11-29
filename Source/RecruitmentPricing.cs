using System;
using System.Collections.Generic;

namespace TurboMegaMod
{
    public enum XenotypePricingTier
    {
        Any = 0,
        Common = 1,
        Rare = 2
    }

    public enum HealthRequirement
    {
        Any = 0,
        NoChronicOrSevere = 1,
        FullyHealthy = 2
    }

    public enum ImplantRequirement
    {
        Any = 0,
        None = 1,
        SimpleProsthetics = 2,
        Bionics = 3
    }

    public sealed class RecruitmentPricingRequest
    {
        private IList<int> skillLevels;
        private int? ageSpanYears;
        private bool specificGender;
        private XenotypePricingTier xenotype;
        private HealthRequirement health;
        private ImplantRequirement implants;

        public RecruitmentPricingRequest()
        {
            this.skillLevels = new List<int>();
            this.ageSpanYears = null;
            this.specificGender = false;
            this.xenotype = XenotypePricingTier.Any;
            this.health = HealthRequirement.Any;
            this.implants = ImplantRequirement.Any;
        }

        public RecruitmentPricingRequest(
            IList<int> skillLevels,
            int? ageSpanYears,
            bool specificGender,
            XenotypePricingTier xenotype,
            HealthRequirement health,
            ImplantRequirement implants)
        {
            this.skillLevels = skillLevels;
            this.ageSpanYears = ageSpanYears;
            this.specificGender = specificGender;
            this.xenotype = xenotype;
            this.health = health;
            this.implants = implants;
        }

        public IList<int> SkillLevels
        {
            get { return this.skillLevels; }
            set { this.skillLevels = value; }
        }

        public int? AgeSpanYears
        {
            get { return this.ageSpanYears; }
            set { this.ageSpanYears = value; }
        }

        public bool SpecificGender
        {
            get { return this.specificGender; }
            set { this.specificGender = value; }
        }

        public XenotypePricingTier Xenotype
        {
            get { return this.xenotype; }
            set { this.xenotype = value; }
        }

        public HealthRequirement Health
        {
            get { return this.health; }
            set { this.health = value; }
        }

        public ImplantRequirement Implants
        {
            get { return this.implants; }
            set { this.implants = value; }
        }
    }

    public struct RecruitmentPriceQuote
    {
        private readonly int applicationFee;
        private readonly int hireFee;

        public RecruitmentPriceQuote(int applicationFee, int hireFee)
        {
            this.applicationFee = applicationFee;
            this.hireFee = hireFee;
        }

        public int ApplicationFee
        {
            get { return this.applicationFee; }
        }

        public int HireFee
        {
            get { return this.hireFee; }
        }

        public int TotalCost
        {
            get { return checked(this.applicationFee + this.hireFee); }
        }
    }

    public static class RecruitmentPricing
    {
        public const int MaxSkillFilters = 4;
        public const int MinSkillLevel = 1;
        public const int MaxSkillLevel = 20;
        public const int RoundingStep = 50;
        public const int MinApplicationFee = 300;

        private const decimal BaseHireCost = 1500m;
        private const decimal SkillSquareWeight = 45m;
        private const decimal ExtraSkillMultiplierStep = 0.22m;
        private const decimal ApplicationFeeRatio = 0.30m;

        public static int AgeSpanFromRange(int minAge, int maxAge)
        {
            if (minAge < 0)
            {
                throw new ArgumentOutOfRangeException("minAge", "Minimum age cannot be negative.");
            }
            if (maxAge < minAge)
            {
                throw new ArgumentOutOfRangeException("maxAge", "Maximum age cannot be less than minimum age.");
            }
            return checked(maxAge - minAge + 1);
        }

        public static RecruitmentPriceQuote Calculate(RecruitmentPricingRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            return Calculate(
                request.SkillLevels,
                request.AgeSpanYears,
                request.SpecificGender,
                request.Xenotype,
                request.Health,
                request.Implants);
        }

        public static RecruitmentPriceQuote Calculate(
            IList<int> skillLevels,
            int? ageSpanYears,
            bool specificGender,
            XenotypePricingTier xenotype,
            HealthRequirement health,
            ImplantRequirement implants)
        {
            string error;
            string paramName;
            if (!ValidateInputs(skillLevels, ageSpanYears, xenotype, health, implants, out paramName, out error))
            {
                throw new ArgumentOutOfRangeException(paramName, error);
            }

            return ComputeValidated(skillLevels, ageSpanYears, specificGender, xenotype, health, implants);
        }

        public static bool TryCalculate(
            RecruitmentPricingRequest request,
            out RecruitmentPriceQuote quote,
            out string error)
        {
            if (request == null)
            {
                quote = default(RecruitmentPriceQuote);
                error = "Pricing request cannot be null.";
                return false;
            }

            return TryCalculate(
                request.SkillLevels,
                request.AgeSpanYears,
                request.SpecificGender,
                request.Xenotype,
                request.Health,
                request.Implants,
                out quote,
                out error);
        }

        public static bool TryCalculate(
            IList<int> skillLevels,
            int? ageSpanYears,
            bool specificGender,
            XenotypePricingTier xenotype,
            HealthRequirement health,
            ImplantRequirement implants,
            out RecruitmentPriceQuote quote,
            out string error)
        {
            string paramName;
            if (!ValidateInputs(skillLevels, ageSpanYears, xenotype, health, implants, out paramName, out error))
            {
                quote = default(RecruitmentPriceQuote);
                return false;
            }

            quote = ComputeValidated(skillLevels, ageSpanYears, specificGender, xenotype, health, implants);
            error = null;
            return true;
        }

        public static int RoundToFiftyHalfUp(decimal value)
        {
            if (value < 0m)
            {
                throw new ArgumentOutOfRangeException("value", "Price cannot be negative.");
            }

            decimal steps = Math.Round(value / 50m, 0, MidpointRounding.AwayFromZero);
            decimal rounded = steps * 50m;
            return checked((int)rounded);
        }

        public static int CalculateApplicationFee(int roundedHireFee)
        {
            if (roundedHireFee < 0)
            {
                throw new ArgumentOutOfRangeException("roundedHireFee", "Hire fee cannot be negative.");
            }

            int rawRounded = RoundToFiftyHalfUp(roundedHireFee * ApplicationFeeRatio);
            return rawRounded < MinApplicationFee ? MinApplicationFee : rawRounded;
        }

        public static decimal GetSkillCountMultiplier(int skillCount)
        {
            if (skillCount < 0 || skillCount > MaxSkillFilters)
            {
                throw new ArgumentOutOfRangeException("skillCount", "Skill count must be between 0 and 4.");
            }

            int extraSkills = skillCount > 1 ? (skillCount - 1) : 0;
            return 1m + ExtraSkillMultiplierStep * extraSkills;
        }

        public static decimal GetAgeMultiplier(int? ageSpanYears)
        {
            if (!ageSpanYears.HasValue)
            {
                return 1.00m;
            }

            int span = ageSpanYears.Value;
            if (span < 1)
            {
                throw new ArgumentOutOfRangeException("ageSpanYears", "Age span must be at least 1 year.");
            }
            if (span >= 30)
            {
                return 1.00m;
            }
            if (span >= 15)
            {
                return 1.10m;
            }
            if (span >= 6)
            {
                return 1.25m;
            }
            return 1.45m;
        }

        public static decimal GetGenderMultiplier(bool specificGender)
        {
            return specificGender ? 1.10m : 1.00m;
        }

        public static decimal GetXenotypeMultiplier(XenotypePricingTier xenotype)
        {
            switch (xenotype)
            {
                case XenotypePricingTier.Any:
                    return 1.00m;
                case XenotypePricingTier.Common:
                    return 1.15m;
                case XenotypePricingTier.Rare:
                    return 1.50m;
                default:
                    throw new ArgumentOutOfRangeException("xenotype", "Unknown xenotype pricing tier.");
            }
        }

        public static decimal GetHealthMultiplier(HealthRequirement health)
        {
            switch (health)
            {
                case HealthRequirement.Any:
                    return 1.00m;
                case HealthRequirement.NoChronicOrSevere:
                    return 1.20m;
                case HealthRequirement.FullyHealthy:
                    return 1.40m;
                default:
                    throw new ArgumentOutOfRangeException("health", "Unknown health requirement.");
            }
        }

        public static decimal GetImplantSurcharge(ImplantRequirement implants)
        {
            switch (implants)
            {
                case ImplantRequirement.Any:
                    return 0m;
                case ImplantRequirement.None:
                    return 0m;
                case ImplantRequirement.SimpleProsthetics:
                    return 1000m;
                case ImplantRequirement.Bionics:
                    return 4500m;
                default:
                    throw new ArgumentOutOfRangeException("implants", "Unknown implant requirement.");
            }
        }

        private static bool ValidateInputs(
            IList<int> skillLevels,
            int? ageSpanYears,
            XenotypePricingTier xenotype,
            HealthRequirement health,
            ImplantRequirement implants,
            out string paramName,
            out string error)
        {
            if (skillLevels != null)
            {
                if (skillLevels.Count > MaxSkillFilters)
                {
                    paramName = "skillLevels";
                    error = "At most 4 skill filters are allowed.";
                    return false;
                }

                for (int i = 0; i < skillLevels.Count; i++)
                {
                    int level = skillLevels[i];
                    if (level < MinSkillLevel || level > MaxSkillLevel)
                    {
                        paramName = "skillLevels";
                        error = "Each skill level must be between 1 and 20.";
                        return false;
                    }
                }
            }

            if (ageSpanYears.HasValue && ageSpanYears.Value < 1)
            {
                paramName = "ageSpanYears";
                error = "Age span in years must be at least 1 when specified.";
                return false;
            }

            if (!Enum.IsDefined(typeof(XenotypePricingTier), xenotype))
            {
                paramName = "xenotype";
                error = "Undefined xenotype pricing tier.";
                return false;
            }

            if (!Enum.IsDefined(typeof(HealthRequirement), health))
            {
                paramName = "health";
                error = "Undefined health requirement.";
                return false;
            }

            if (!Enum.IsDefined(typeof(ImplantRequirement), implants))
            {
                paramName = "implants";
                error = "Undefined implant requirement.";
                return false;
            }

            paramName = null;
            error = null;
            return true;
        }

        private static RecruitmentPriceQuote ComputeValidated(
            IList<int> skillLevels,
            int? ageSpanYears,
            bool specificGender,
            XenotypePricingTier xenotype,
            HealthRequirement health,
            ImplantRequirement implants)
        {
            int skillCount = skillLevels == null ? 0 : skillLevels.Count;
            decimal sumSquares = 0m;
            for (int i = 0; i < skillCount; i++)
            {
                decimal lvl = skillLevels[i];
                sumSquares += lvl * lvl;
            }

            decimal baseTotal = BaseHireCost
                + SkillSquareWeight * sumSquares
                + GetImplantSurcharge(implants);

            decimal rawHire = baseTotal
                * GetSkillCountMultiplier(skillCount)
                * GetAgeMultiplier(ageSpanYears)
                * GetGenderMultiplier(specificGender)
                * GetXenotypeMultiplier(xenotype)
                * GetHealthMultiplier(health);

            int hireFee = RoundToFiftyHalfUp(rawHire);
            int applicationFee = CalculateApplicationFee(hireFee);

            return new RecruitmentPriceQuote(applicationFee, hireFee);
        }
    }
}
