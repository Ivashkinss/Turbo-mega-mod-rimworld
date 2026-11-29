using System;
using System.Collections.Generic;

namespace TurboMegaMod.Ransom
{
    /// <summary>
    /// Статус расчёта предложения выкупа.
    /// Допустимым к отправке считается только статус Valid.
    /// При любом другом статусе IsAllowed == false и AcceptanceChance == 0.0.
    /// </summary>
    public enum RansomQuoteStatus
    {
        Valid = 0,
        InvalidMarketValue = 1,
        RequestedPercentOutOfRange = 2,
        ForbiddenFaction = 3,
        PriceBelowMinimum = 4,
        PriceExceedsMaximum = 5
    }

    /// <summary>
    /// Неизменяемая конфигурация порогов и базовых вероятностей фракций.
    /// Единица вероятности: доля типа double в диапазоне [0.0, 1.0] (0.5 = 50%).
    /// </summary>
    public sealed class RansomPricingConfig
    {
        private readonly int minRequestedPercent;
        private readonly int maxRequestedPercent;
        private readonly int minPriceSilver;
        private readonly int maxPriceSilver;
        private readonly double defaultFactionBaseChance;
        private readonly double overpriceDecayExponent;
        private readonly Dictionary<string, double> factionBaseChances;

        public RansomPricingConfig(
            int minRequestedPercent,
            int maxRequestedPercent,
            int minPriceSilver,
            int maxPriceSilver,
            double defaultFactionBaseChance,
            double overpriceDecayExponent,
            IEnumerable<KeyValuePair<string, double>> factionBaseChances)
        {
            if (minRequestedPercent < 1 || minRequestedPercent > 100)
            {
                throw new ArgumentOutOfRangeException("minRequestedPercent", "Must be in range [1, 100].");
            }

            if (maxRequestedPercent < 100)
            {
                throw new ArgumentOutOfRangeException("maxRequestedPercent", "Must be >= 100.");
            }

            if (minPriceSilver < 1)
            {
                throw new ArgumentOutOfRangeException("minPriceSilver", "Must be >= 1.");
            }

            if (maxPriceSilver < minPriceSilver)
            {
                throw new ArgumentOutOfRangeException("maxPriceSilver", "Must be >= minPriceSilver.");
            }

            if (double.IsNaN(defaultFactionBaseChance) ||
                double.IsInfinity(defaultFactionBaseChance) ||
                defaultFactionBaseChance < 0.0 ||
                defaultFactionBaseChance > 1.0)
            {
                throw new ArgumentOutOfRangeException("defaultFactionBaseChance", "Must be in range [0.0, 1.0].");
            }

            if (double.IsNaN(overpriceDecayExponent) ||
                double.IsInfinity(overpriceDecayExponent) ||
                overpriceDecayExponent <= 1.0)
            {
                throw new ArgumentOutOfRangeException("overpriceDecayExponent", "Must be finite and > 1.0.");
            }

            Dictionary<string, double> copied = new Dictionary<string, double>(StringComparer.Ordinal);
            if (factionBaseChances != null)
            {
                foreach (KeyValuePair<string, double> entry in factionBaseChances)
                {
                    if (string.IsNullOrEmpty(entry.Key))
                    {
                        throw new ArgumentException("Faction ID must not be null or empty.", "factionBaseChances");
                    }

                    if (double.IsNaN(entry.Value) ||
                        double.IsInfinity(entry.Value) ||
                        entry.Value < 0.0 ||
                        entry.Value > 1.0)
                    {
                        throw new ArgumentOutOfRangeException("factionBaseChances", "Faction base chance must be in range [0.0, 1.0].");
                    }

                    copied[entry.Key] = entry.Value;
                }
            }

            this.minRequestedPercent = minRequestedPercent;
            this.maxRequestedPercent = maxRequestedPercent;
            this.minPriceSilver = minPriceSilver;
            this.maxPriceSilver = maxPriceSilver;
            this.defaultFactionBaseChance = defaultFactionBaseChance;
            this.overpriceDecayExponent = overpriceDecayExponent;
            this.factionBaseChances = copied;
        }

        public int MinRequestedPercent
        {
            get { return this.minRequestedPercent; }
        }

        public int MaxRequestedPercent
        {
            get { return this.maxRequestedPercent; }
        }

        public int MinPriceSilver
        {
            get { return this.minPriceSilver; }
        }

        public int MaxPriceSilver
        {
            get { return this.maxPriceSilver; }
        }

        public double DefaultFactionBaseChance
        {
            get { return this.defaultFactionBaseChance; }
        }

        public double OverpriceDecayExponent
        {
            get { return this.overpriceDecayExponent; }
        }

        public bool IsKnownFaction(string factionId)
        {
            return !string.IsNullOrEmpty(factionId) && this.factionBaseChances.ContainsKey(factionId);
        }

        public double GetBaseChance(string factionId)
        {
            if (!string.IsNullOrEmpty(factionId))
            {
                double configured;
                if (this.factionBaseChances.TryGetValue(factionId, out configured))
                {
                    return configured;
                }
            }

            return this.defaultFactionBaseChance;
        }

        public static RansomPricingConfig CreateDefault()
        {
            Dictionary<string, double> factions = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                { "TMM_RailroadFaction", 0.75 },
                { "TMM_HeavenFaction", 0.70 },
                { "TMM_BrotherhoodFaction", 0.65 },
                { "TMM_MinutemenHuntersFaction", 0.60 },
                { "TMM_InstituteFaction", 0.50 },
                { "TMM_GunnersFaction", 0.40 },
                { "TMM_EnclaveFaction", 0.35 },
                { "TMM_GhoulsFaction", 0.25 },
                { "TMM_HellFaction", 0.00 }
            };

            return new RansomPricingConfig(
                FactionRansomPricing.DefaultMinRequestedPercent,
                FactionRansomPricing.DefaultMaxRequestedPercent,
                FactionRansomPricing.DefaultMinPriceSilver,
                FactionRansomPricing.DefaultMaxPriceSilver,
                FactionRansomPricing.DefaultUnknownFactionBaseChance,
                FactionRansomPricing.DefaultOverpriceDecayExponent,
                factions);
        }
    }

    /// <summary>
    /// Неизменяемый результат расчёта выкупа.
    /// Используется одновременно для отображения на экране и при отправке предложения.
    /// </summary>
    public struct RansomQuote
    {
        private readonly RansomQuoteStatus status;
        private readonly string factionId;
        private readonly bool isKnownFaction;
        private readonly int requestedPercent;
        private readonly int baselinePriceSilver;
        private readonly int priceSilver;
        private readonly double baseAcceptanceChance;
        private readonly double acceptanceChance;

        public RansomQuote(
            RansomQuoteStatus status,
            string factionId,
            bool isKnownFaction,
            int requestedPercent,
            int baselinePriceSilver,
            int priceSilver,
            double baseAcceptanceChance,
            double acceptanceChance)
        {
            this.status = status;
            this.factionId = factionId ?? string.Empty;
            this.isKnownFaction = isKnownFaction;
            this.requestedPercent = requestedPercent;
            this.baselinePriceSilver = baselinePriceSilver;
            this.priceSilver = priceSilver;
            this.baseAcceptanceChance = baseAcceptanceChance;
            this.acceptanceChance = acceptanceChance;
        }

        public RansomQuoteStatus Status
        {
            get { return this.status; }
        }

        public bool IsAllowed
        {
            get { return this.status == RansomQuoteStatus.Valid; }
        }

        public string FactionId
        {
            get { return this.factionId; }
        }

        public bool IsKnownFaction
        {
            get { return this.isKnownFaction; }
        }

        public int RequestedPercent
        {
            get { return this.requestedPercent; }
        }

        /// <summary>
        /// Целая цена в серебре при 100% рыночной оценки (округление AwayFromZero), либо 0 при недопустимом входе/переполнении.
        /// </summary>
        public int BaselinePriceSilver
        {
            get { return this.baselinePriceSilver; }
        }

        /// <summary>
        /// Итоговая целая цена выкупа в серебре (округление AwayFromZero), либо 0 при недопустимом входе/переполнении.
        /// </summary>
        public int PriceSilver
        {
            get { return this.priceSilver; }
        }

        /// <summary>
        /// Базовая вероятность согласия фракции при 100% в диапазоне [0.0, 1.0].
        /// </summary>
        public double BaseAcceptanceChance
        {
            get { return this.baseAcceptanceChance; }
        }

        /// <summary>
        /// Итоговая вероятность согласия в диапазоне [0.0, 1.0] (0.5 = 50%).
        /// Всегда 0.0, если IsAllowed == false.
        /// </summary>
        public double AcceptanceChance
        {
            get { return this.acceptanceChance; }
        }

        /// <summary>
        /// Ожидаемый доход в серебре: PriceSilver * AcceptanceChance при допустимом предложении, иначе 0.0.
        /// </summary>
        public double ExpectedSilver
        {
            get { return this.IsAllowed ? this.priceSilver * this.acceptanceChance : 0.0; }
        }
    }

    /// <summary>
    /// Чистый детерминированный расчёт цены и шанса выкупа пешки из гостиницы.
    ///
    /// Контракт входов:
    /// - marketValueSilver: рыночная стоимость пешки в серебре (конечное число > 0; оценка при 100% должна округляться >= 1).
    /// - factionId: строковый идентификатор родной фракции (сравнение Ordinal; null/пустой/неизвестный используют базу по умолчанию).
    /// - requestedPercent: целый процент от оценки в пределах [config.MinRequestedPercent, config.MaxRequestedPercent] (по умолчанию [50, 1000]).
    ///
    /// Денежное округление:
    /// - Десятичный расчёт (decimal) с округлением к ближайшему целому серебру от нуля (MidpointRounding.AwayFromZero).
    ///
    /// Единица вероятности:
    /// - Доля типа double в [0.0, 1.0], где 0.0 = 0%, 0.5 = 50%, 1.0 = 100%.
    /// </summary>
    public static class FactionRansomPricing
    {
        public const int DefaultMinRequestedPercent = 50;
        public const int DefaultMaxRequestedPercent = 1000;
        public const int DefaultMinPriceSilver = 1;
        public const int DefaultMaxPriceSilver = 25000;
        public const double DefaultUnknownFactionBaseChance = 0.45;
        public const double DefaultOverpriceDecayExponent = 1.5;

        // Верхняя граница безопасного перевода double -> decimal до проверки переполнения int.
        private const double MaxSafeDecimalMarketValue = 1e15;

        public static readonly RansomPricingConfig DefaultConfig = RansomPricingConfig.CreateDefault();

        public static RansomQuote CalculateQuote(double marketValueSilver, string factionId, int requestedPercent)
        {
            return CalculateQuote(marketValueSilver, factionId, requestedPercent, DefaultConfig);
        }

        public static RansomQuote CalculateQuote(
            double marketValueSilver,
            string factionId,
            int requestedPercent,
            RansomPricingConfig config)
        {
            RansomPricingConfig effectiveConfig = config ?? DefaultConfig;
            string normalizedFactionId = factionId ?? string.Empty;
            bool isKnownFaction = effectiveConfig.IsKnownFaction(normalizedFactionId);
            double baseChance = effectiveConfig.GetBaseChance(normalizedFactionId);

            if (double.IsNaN(marketValueSilver) ||
                double.IsInfinity(marketValueSilver) ||
                marketValueSilver <= 0.0)
            {
                return new RansomQuote(
                    RansomQuoteStatus.InvalidMarketValue,
                    normalizedFactionId,
                    isKnownFaction,
                    requestedPercent,
                    0,
                    0,
                    baseChance,
                    0.0);
            }

            if (requestedPercent < effectiveConfig.MinRequestedPercent ||
                requestedPercent > effectiveConfig.MaxRequestedPercent)
            {
                return new RansomQuote(
                    RansomQuoteStatus.RequestedPercentOutOfRange,
                    normalizedFactionId,
                    isKnownFaction,
                    requestedPercent,
                    0,
                    0,
                    baseChance,
                    0.0);
            }

            int baselinePriceSilver;
            bool baselineOk = TryComputeRoundedSilver(marketValueSilver, 100, out baselinePriceSilver);

            int priceSilver;
            bool priceOk = TryComputeRoundedSilver(marketValueSilver, requestedPercent, out priceSilver);

            if (baselineOk && baselinePriceSilver < 1)
            {
                return new RansomQuote(
                    RansomQuoteStatus.InvalidMarketValue,
                    normalizedFactionId,
                    isKnownFaction,
                    requestedPercent,
                    0,
                    0,
                    baseChance,
                    0.0);
            }

            if (baseChance <= 0.0)
            {
                return new RansomQuote(
                    RansomQuoteStatus.ForbiddenFaction,
                    normalizedFactionId,
                    isKnownFaction,
                    requestedPercent,
                    baselineOk ? baselinePriceSilver : 0,
                    priceOk ? priceSilver : 0,
                    0.0,
                    0.0);
            }

            if (!baselineOk || !priceOk || priceSilver > effectiveConfig.MaxPriceSilver)
            {
                return new RansomQuote(
                    RansomQuoteStatus.PriceExceedsMaximum,
                    normalizedFactionId,
                    isKnownFaction,
                    requestedPercent,
                    baselineOk ? baselinePriceSilver : 0,
                    priceOk ? priceSilver : 0,
                    baseChance,
                    0.0);
            }

            if (priceSilver < effectiveConfig.MinPriceSilver)
            {
                return new RansomQuote(
                    RansomQuoteStatus.PriceBelowMinimum,
                    normalizedFactionId,
                    isKnownFaction,
                    requestedPercent,
                    baselinePriceSilver,
                    priceSilver,
                    baseChance,
                    0.0);
            }

            double acceptanceChance = ComputeAcceptanceChance(
                baseChance,
                requestedPercent,
                baselinePriceSilver,
                priceSilver,
                effectiveConfig.OverpriceDecayExponent);

            return new RansomQuote(
                RansomQuoteStatus.Valid,
                normalizedFactionId,
                isKnownFaction,
                requestedPercent,
                baselinePriceSilver,
                priceSilver,
                baseChance,
                acceptanceChance);
        }

        private static bool TryComputeRoundedSilver(double marketValueSilver, int percent, out int roundedSilver)
        {
            roundedSilver = 0;

            if (double.IsNaN(marketValueSilver) ||
                double.IsInfinity(marketValueSilver) ||
                marketValueSilver <= 0.0 ||
                marketValueSilver > MaxSafeDecimalMarketValue ||
                percent <= 0)
            {
                return false;
            }

            decimal rawSilver = ((decimal)marketValueSilver * (decimal)percent) / 100m;
            decimal rounded = Math.Round(rawSilver, 0, MidpointRounding.AwayFromZero);

            if (rounded > int.MaxValue)
            {
                return false;
            }

            roundedSilver = (int)rounded;
            return true;
        }

        private static double ComputeAcceptanceChance(
            double baseChance,
            int requestedPercent,
            int baselinePriceSilver,
            int priceSilver,
            double overpriceDecayExponent)
        {
            if (baseChance <= 0.0)
            {
                return 0.0;
            }

            if (requestedPercent == 100)
            {
                return baseChance;
            }

            double ratio = requestedPercent / 100.0;

            if (requestedPercent < 100)
            {
                if (baseChance >= 1.0)
                {
                    return 1.0;
                }

                // Не даём бонус к шансу сильнее фактической скидки в целом серебре.
                double actualPriceRatio = (double)priceSilver / (double)baselinePriceSilver;
                double effectiveRatio = actualPriceRatio > ratio ? actualPriceRatio : ratio;
                if (effectiveRatio >= 1.0)
                {
                    return baseChance;
                }

                double boosted = 1.0 - Math.Pow(1.0 - baseChance, 1.0 / effectiveRatio);
                return ClampProbability(boosted);
            }

            double rawChance = baseChance / Math.Pow(ratio, overpriceDecayExponent);

            // Поправка на округление цены вверх: гарантирует EV(p) <= EV(100%) / r^(alpha - 1) < EV(100%).
            double expectedPriceAtRatio = baselinePriceSilver * ratio;
            double roundingGuard = priceSilver > expectedPriceAtRatio
                ? expectedPriceAtRatio / (double)priceSilver
                : 1.0;

            return ClampProbability(rawChance * roundingGuard);
        }

        private static double ClampProbability(double value)
        {
            if (double.IsNaN(value) || value <= 0.0)
            {
                return 0.0;
            }

            if (value >= 1.0)
            {
                return 1.0;
            }

            return value;
        }
    }
}
