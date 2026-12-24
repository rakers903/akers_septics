namespace AkersSeptics.Core.Estimator;

/// <summary>
/// Repair types selectable on the first estimator screen. Per
/// Features/05-repair-estimator-rules-engine/_index.md step 1 and the
/// "Out of Scope" guardrail: no pumping/inspection types — repairs only.
/// </summary>
public enum RepairType
{
    SprayHead,
    Aerator,
    Pump,
    FloatSwitch,
    Alarm,
    CrackedPipe,
    Other,
}
