namespace NormativProekt.Core.Contracts;

/// <summary>
/// Resolves explicitly registered calculation modules by stable module code.
/// </summary>
public interface ICalculationModuleRegistry
{
    bool TryGetModule(string moduleCode, out ICalculationModule? module);

    IReadOnlyCollection<ICalculationModule> GetRegisteredModules();
}
