using AkersSeptics.Core.Estimator;
using Microsoft.EntityFrameworkCore;

namespace AkersSeptics.Data;

/// <summary>
/// Seeds a starter <see cref="EstimateRule"/>/<see cref="EstimateModifier"/>
/// row per <see cref="RepairType"/> so the estimator has something to quote
/// from day one. Per Features/05's "Out of Scope" guardrail, every dollar
/// value here is illustrative/placeholder — the owner must replace these
/// with real numbers validated against invoices before launch
/// (project_start_revised.md Section 6, "Estimator pricing governance").
/// Idempotent: only inserts when no rule exists yet for a repair type, so
/// re-running (e.g. on every app start) never overwrites owner edits.
/// </summary>
public static class EstimateRuleSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        foreach (var (repairType, rule) in BuildSeedRules())
        {
            var exists = await db.EstimateRules.AnyAsync(r => r.RepairType == repairType, cancellationToken);
            if (!exists)
            {
                db.EstimateRules.Add(rule);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static IEnumerable<(RepairType RepairType, EstimateRule Rule)> BuildSeedRules()
    {
        yield return (RepairType.SprayHead, NewRule(RepairType.SprayHead, 150m, 350m, 150m,
        [
            ("access.hard-to-reach", 0m, 100m, "The spray head is buried or hard to reach, which adds digging/setup time."),
            ("symptom.multiple-heads", 50m, 150m, "More than one spray head needs replacement."),
            ("duration.unknown", 0m, 75m, "We don't know how long this has been broken, which can mean more wear on nearby parts."),
        ]));

        yield return (RepairType.Aerator, NewRule(RepairType.Aerator, 350m, 650m, 200m,
        [
            ("symptom.not-running", 0m, 100m, "The aerator isn't running at all, which can mean a motor replacement rather than a simple repair."),
            ("access.hard-to-reach", 0m, 100m, "The aerator is hard to access, which adds setup time."),
            ("duration.unknown", 0m, 100m, "We don't know how long this has been broken, which can mean more wear on the system."),
        ]));

        yield return (RepairType.Pump, NewRule(RepairType.Pump, 300m, 700m, 200m,
        [
            ("symptom.not-running", 0m, 150m, "The pump isn't running at all, which can mean a full pump replacement."),
            ("access.hard-to-reach", 0m, 100m, "The pump is buried or hard to reach, which adds digging/setup time."),
            ("duration.unknown", 0m, 100m, "We don't know how long this has been broken, which can mean more wear on the system."),
        ]));

        yield return (RepairType.FloatSwitch, NewRule(RepairType.FloatSwitch, 150m, 350m, 125m,
        [
            ("symptom.multiple-switches", 50m, 125m, "More than one float switch needs replacement."),
            ("access.hard-to-reach", 0m, 75m, "The float switches are hard to reach, which adds setup time."),
            ("duration.unknown", 0m, 75m, "We don't know how long this has been broken, which can mean more wear on nearby parts."),
        ]));

        yield return (RepairType.Alarm, NewRule(RepairType.Alarm, 100m, 300m, 100m,
        [
            ("symptom.panel-issue", 0m, 100m, "The alarm panel itself may need replacement, not just the sensor."),
            ("duration.unknown", 0m, 75m, "We don't know how long the alarm has been sounding, which can mean an underlying issue has gone unaddressed."),
        ]));

        yield return (RepairType.CrackedPipe, NewRule(RepairType.CrackedPipe, 200m, 600m, 200m,
        [
            ("symptom.multiple-breaks", 75m, 200m, "More than one break or crack needs repair."),
            ("access.buried-deep", 0m, 150m, "The pipe is buried deep, which adds digging/setup time."),
            ("duration.unknown", 0m, 100m, "We don't know how long this has been leaking, which can mean more saturation/erosion to fix."),
        ]));

        yield return (RepairType.Other, NewRule(RepairType.Other, 150m, 500m, 250m,
        [
            ("duration.unknown", 0m, 150m, "The symptom and its cause aren't yet known, so the range stays wide until a technician diagnoses it on-site."),
        ]));
    }

    private static EstimateRule NewRule(
        RepairType repairType,
        decimal baseLow,
        decimal baseHigh,
        decimal minimumSpread,
        (string Trigger, decimal LowDelta, decimal HighDelta, string Reason)[] modifiers)
    {
        var rule = new EstimateRule
        {
            RepairType = repairType,
            BaseLow = baseLow,
            BaseHigh = baseHigh,
            MinimumSpread = minimumSpread,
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
}
