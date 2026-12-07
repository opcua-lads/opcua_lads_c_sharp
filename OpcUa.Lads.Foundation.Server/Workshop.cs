namespace OpcUa.Lads.Foundation.Server;

/// <summary>
/// Selects how many workshop steps the server runs.
/// </summary>
public static class Workshop
{
    /// <summary>
    /// The highest step this server implements
    /// </summary>
    public const int LatestStep = 13;

    /// <summary>
    /// The step to stop at, like <c>workshopStep</c> in lads-server.ts
    /// </summary>
    public static int Step { get; set; } = LatestStep;
}