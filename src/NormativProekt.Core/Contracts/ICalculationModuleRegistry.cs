namespace NormativProekt.Core.Contracts;

/// <summary>
/// Resolves explicitly registered calculation modules by their stable, exact module code.
/// </summary>
public interface ICalculationModuleRegistry
{
    /// <summary>
    /// Finds a module by its exact code. Returns false and null when the code is not registered.
    /// </summary>
    bool TryGetModule(string moduleCode, out ICalculationModule? module);

    /// <summary>
    /// Returns the registered modules in registration order as a read-only collection.
    /// </summary>
    IReadOnlyCollection<ICalculationModule> GetRegisteredModules();
}
