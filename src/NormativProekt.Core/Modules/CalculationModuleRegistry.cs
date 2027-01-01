using NormativProekt.Core.Contracts;

namespace NormativProekt.Core.Modules;

/// <summary>
/// Immutable registry of explicitly supplied calculation modules.
/// The application composition root is responsible for providing the module set.
/// </summary>
public sealed class CalculationModuleRegistry : ICalculationModuleRegistry
{
    private readonly IReadOnlyDictionary<string, ICalculationModule> _modules;
    private readonly IReadOnlyCollection<ICalculationModule> _registeredModules;

    public CalculationModuleRegistry(IEnumerable<ICalculationModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);

        var moduleMap = new Dictionary<string, ICalculationModule>(StringComparer.Ordinal);
        var registeredModules = new List<ICalculationModule>();

        foreach (var module in modules)
        {
            ArgumentNullException.ThrowIfNull(module);

            var code = module.Code;
            ArgumentException.ThrowIfNullOrWhiteSpace(code);

            if (!moduleMap.TryAdd(code, module))
            {
                throw new InvalidOperationException(
                    $"A calculation module with code '{code}' is already registered.");
            }

            registeredModules.Add(module);
        }

        _modules = moduleMap;
        _registeredModules = Array.AsReadOnly(registeredModules.ToArray());
    }

    /// <inheritdoc />
    public bool TryGetModule(string moduleCode, out ICalculationModule? module)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleCode);
        return _modules.TryGetValue(moduleCode, out module);
    }

    /// <inheritdoc />
    public IReadOnlyCollection<ICalculationModule> GetRegisteredModules() =>
        _registeredModules;
}
