using AkersSeptics.Core.Estimator;

namespace AkersSeptics.Tests.Estimator;

/// <summary>
/// Covers Features/05-repair-estimator-rules-engine/01-data-model-rules-engine.md
/// acceptance criteria: every repair type's rule set computes correctly,
/// minimum spread is enforced, every number traces to a stored rule ID, and
/// "I don't know" triggers widen the range rather than forcing a guess.
/// </summary>
public class EstimatorEngineTests
{
    private static EstimateRule MakeRule(
        RepairType repairType,
        decimal baseLow,
        decimal baseHigh,
        decimal minimumSpread,
        params (string Trigger, decimal LowDelta, decimal HighDelta, string Reason)[] modifiers)
    {
        var rule = new EstimateRule
        {
            RepairType = repairType,
            BaseLow = baseLow,
            BaseHigh = baseHigh,
            MinimumSpread = minimumSpread,
            Version = 3,
        };

        rule.Modifiers = modifiers
            .Select(m => new EstimateModifier
            {
                EstimateRuleId = rule.Id,
                Trigger = m.Trigger,
                LowDelta = m.LowDelta,
                HighDelta = m.HighDelta,
                Reason = m.Reason,
            })
            .ToList();

        return rule;
    }

    public static IEnumerable<object[]> AllRepairTypes() =>
        Enum.GetValues<RepairType>().Select(t => new object[] { t });

    [Theory]
    [MemberData(nameof(AllRepairTypes))]
    public void Calculate_NoTriggeredFactors_ReturnsBaseRangeWithRuleIdAndVersion(RepairType repairType)
    {
        var rule = MakeRule(repairType, 200m, 500m, 100m,
            ("access.hard-to-reach", 0m, 100m, "Harder to reach adds time."));

        var result = EstimatorEngine.Calculate(rule, new HashSet<string>());

        Assert.Equal(200m, result.Low);
        Assert.Equal(500m, result.High);
        Assert.Equal(rule.Id, result.EstimateRuleId);
        Assert.Equal(rule.Version, result.RuleVersion);
        Assert.Empty(result.AppliedModifiers);
    }

    [Theory]
    [MemberData(nameof(AllRepairTypes))]
    public void Calculate_TriggeredModifier_AppliesDeltaAndTracesRuleId(RepairType repairType)
    {
        var rule = MakeRule(repairType, 200m, 500m, 100m,
            ("access.hard-to-reach", 25m, 100m, "Harder to reach adds time."));

        var result = EstimatorEngine.Calculate(rule, new HashSet<string> { "access.hard-to-reach" });

        Assert.Equal(225m, result.Low);
        Assert.Equal(600m, result.High);
        Assert.Single(result.AppliedModifiers);
        var applied = result.AppliedModifiers[0];
        Assert.Equal("access.hard-to-reach", applied.Trigger);
        Assert.Equal("Harder to reach adds time.", applied.Reason);
        Assert.Contains(applied.ModifierId.ToString(), result.AppliedModifierIds);
    }

    [Fact]
    public void Calculate_MultipleTriggeredModifiers_StacksAllDeltas()
    {
        var rule = MakeRule(RepairType.Pump, 300m, 700m, 150m,
            ("access.hard-to-reach", 0m, 100m, "Harder to reach adds time."),
            ("symptom.not-running", 0m, 150m, "Pump fully dead may mean full replacement."));

        var result = EstimatorEngine.Calculate(rule, new HashSet<string> { "access.hard-to-reach", "symptom.not-running" });

        Assert.Equal(300m, result.Low);
        Assert.Equal(950m, result.High);
        Assert.Equal(2, result.AppliedModifiers.Count);
    }

    [Fact]
    public void Calculate_InactiveModifier_IsIgnoredEvenIfTriggered()
    {
        var rule = MakeRule(RepairType.Alarm, 100m, 300m, 100m);
        rule.Modifiers.Add(new EstimateModifier
        {
            EstimateRuleId = rule.Id,
            Trigger = "duration.unknown",
            LowDelta = 0m,
            HighDelta = 200m,
            Reason = "Retired rule, should not apply.",
            IsActive = false,
        });

        var result = EstimatorEngine.Calculate(rule, new HashSet<string> { "duration.unknown" });

        Assert.Equal(100m, result.Low);
        Assert.Equal(300m, result.High);
        Assert.Empty(result.AppliedModifiers);
    }

    [Fact]
    public void Calculate_SpreadBelowMinimum_WidensRangeSymmetrically()
    {
        // Base range of 400-430 is only a $30 spread; minimum is $100.
        var rule = MakeRule(RepairType.FloatSwitch, 400m, 430m, 100m);

        var result = EstimatorEngine.Calculate(rule, new HashSet<string>());

        Assert.Equal(100m, result.High - result.Low);
        // Deficit (70) split evenly: low drops 35, high rises 35.
        Assert.Equal(365m, result.Low);
        Assert.Equal(465m, result.High);
    }

    [Fact]
    public void Calculate_SpreadAlreadyAtOrAboveMinimum_LeavesRangeUnchanged()
    {
        var rule = MakeRule(RepairType.CrackedPipe, 200m, 600m, 100m);

        var result = EstimatorEngine.Calculate(rule, new HashSet<string>());

        Assert.Equal(200m, result.Low);
        Assert.Equal(600m, result.High);
    }

    [Fact]
    public void Calculate_UnknownAnswerTrigger_WidensRangeWithReason()
    {
        // "I don't know" answers are modeled as ".unknown"-suffixed triggers
        // that only add to the high end, widening the range rather than
        // forcing a guess, with the reason shown to the customer.
        var rule = MakeRule(RepairType.SprayHead, 150m, 350m, 100m,
            ("duration.unknown", 0m, 75m, "We don't know how long this has been broken, which can mean more wear on nearby parts."));

        var withoutUnknown = EstimatorEngine.Calculate(rule, new HashSet<string>());
        var withUnknown = EstimatorEngine.Calculate(rule, new HashSet<string> { "duration.unknown" });

        Assert.Equal(350m, withoutUnknown.High);
        Assert.Equal(425m, withUnknown.High);
        Assert.True(withUnknown.High - withUnknown.Low > withoutUnknown.High - withoutUnknown.Low);
        Assert.Contains(withUnknown.AppliedModifiers, m => m.Trigger == "duration.unknown");
    }

    [Fact]
    public void Calculate_NegativeLowAfterModifiers_ClampsToZeroAndStillEnforcesSpread()
    {
        var rule = MakeRule(RepairType.Other, 50m, 150m, 100m,
            ("credit.goodwill", -100m, 0m, "Large negative adjustment for test purposes."));

        var result = EstimatorEngine.Calculate(rule, new HashSet<string> { "credit.goodwill" });

        Assert.True(result.Low >= 0m);
        Assert.True(result.High - result.Low >= rule.MinimumSpread);
    }

    [Fact]
    public async Task CalculateAsync_NoActiveRuleConfigured_ThrowsEstimateRuleNotFoundException()
    {
        var store = new FakeEstimateRuleStore();
        var engine = new EstimatorEngine(store);

        await Assert.ThrowsAsync<EstimateRuleNotFoundException>(() =>
            engine.CalculateAsync(new EstimateRequest(RepairType.Pump, new HashSet<string>(), "{}")));
    }

    [Fact]
    public async Task CalculateAsync_ActiveRuleConfigured_ReturnsResultFromStore()
    {
        var store = new FakeEstimateRuleStore();
        var rule = MakeRule(RepairType.Aerator, 350m, 650m, 200m,
            ("symptom.not-running", 0m, 100m, "Aerator fully dead may mean full replacement."));
        store.Rules.Add(rule);
        var engine = new EstimatorEngine(store);

        var result = await engine.CalculateAsync(new EstimateRequest(
            RepairType.Aerator,
            new HashSet<string> { "symptom.not-running" },
            "{\"symptom\":\"not-running\"}"));

        Assert.Equal(350m, result.Low);
        Assert.Equal(750m, result.High);
        Assert.Equal(rule.Id, result.EstimateRuleId);
    }
}
