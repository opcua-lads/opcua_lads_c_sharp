namespace OpcUa.Lads.Foundation.Server.Steps;

/// <summary>
/// A step of the LADS workshop (see <c>src/lads-server.ts</c> in the workshop repository).
/// </summary>
/// <remarks>
/// The workshop runs all steps after the server has started. Here a step can work in two phases:
/// <list type="bullet">
/// <item><see cref="Configure"/> runs while the server builds its address space. Steps that
/// attach application code to nodes (value updates, write and method handlers, history,
/// events) register it here, through the typed builder the source generator creates from the
/// nodeset.</item>
/// <item><see cref="RunAsync"/> (or <see cref="Run"/>) runs once the server is ready, in
/// workshop order.</item>
/// </list>
/// </remarks>
internal interface IWorkshopStep
{
    /// <summary>
    /// The number of the step in the workshop.
    /// </summary>
    int Number { get; }

    /// <summary>
    /// Attaches application code to the nodes of the device, while the server builds its address space.
    /// </summary>
    /// <param name="builder">The typed builder for the LuminescenceReader nodes.</param>
    void Configure(ILuminescenceReaderNodeManagerBuilder builder) { }

    /// <summary>
    /// Runs the step once the server is ready.
    /// </summary>
    /// <param name="cancellationToken">Cancels the startup.</param>
    Task RunAsync(CancellationToken cancellationToken)
    {
        Run();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Runs the step once the server is ready, for steps that don't need to wait for anything.
    /// </summary>
    void Run() { }
}
