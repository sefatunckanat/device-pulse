namespace DevicePulse.Services;

public enum DeviceSnapshotMode
{
    /// <summary>Diff + izleme için yeterli alanlar (arka plan).</summary>
    Lean,

    /// <summary>Ayrıntı paneli ve tam envanter için tüm alanlar.</summary>
    Full
}
