using NormativProekt.Core.Domain.Calculations;

namespace NormativProekt.Core.Contracts;

/// <summary>
/// Contract implemented by a platform-neutral calculation module.
/// </summary>
public interface ICalculationModule
{
    string Code { get; }

    string Version { get; }

    CalculationResult Calculate(CalculationContext context);
}
