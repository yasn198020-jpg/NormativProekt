using NormativProekt.Core.Domain.Calculations;
using NormativProekt.Core.Domain.Documents;
using NormativProekt.Core.Domain.Objects;
using NormativProekt.Core.Domain.Projects;
using NormativProekt.Core.Domain.Requirements;
using NormativProekt.Core.Domain.Territories;

namespace NormativProekt.Core.Contracts;

public interface INormativeDocumentRepository : IRepository<NormativeDocument>
{
    ValueTask<IReadOnlyList<NormativeDocument>> FindByDesignationAsync(
        string designation, CancellationToken cancellationToken = default);
}

public interface IDocumentEditionRepository : IRepository<DocumentEdition>
{
    ValueTask<IReadOnlyList<DocumentEdition>> GetByDocumentIdAsync(
        Guid documentId, CancellationToken cancellationToken = default);
}

public interface INormativeRequirementRepository : IRepository<NormativeRequirement>
{
    ValueTask<IReadOnlyList<NormativeRequirement>> GetByProvisionIdAsync(
        Guid provisionId, CancellationToken cancellationToken = default);

    ValueTask<IReadOnlyList<NormativeRequirement>> GetByIndicatorCodeAsync(
        string indicatorCode, CancellationToken cancellationToken = default);
}

public interface ITerritoryRepository : IRepository<Territory>
{
    ValueTask<IReadOnlyList<Territory>> GetAncestorsAsync(
        Guid territoryId, CancellationToken cancellationToken = default);
}

public interface IRegulatedObjectRepository : IRepository<RegulatedObject>
{
    ValueTask<IReadOnlyList<RegulatedObject>> GetByTerritoryIdAsync(
        Guid territoryId, CancellationToken cancellationToken = default);
}

public interface IProjectRepository : IRepository<Project>
{
}

public interface ICalculationRecordRepository : IAppendOnlyRepository<CalculationRecord>
{
    ValueTask<IReadOnlyList<CalculationRecord>> GetByProjectIdAsync(
        Guid projectId, CancellationToken cancellationToken = default);
}


public interface ICalculationResultRepository : IAppendOnlyRepository<NormativProekt.Core.Domain.Calculations.CalculationResult>
{
    ValueTask<NormativProekt.Core.Domain.Calculations.CalculationResult?> GetByCalculationIdAsync(
        Guid calculationId, CancellationToken cancellationToken = default);
}


public interface IProjectObjectRepository : IRepository<ProjectObject>
{
    ValueTask<IReadOnlyList<ProjectObject>> GetByProjectIdAsync(
        Guid projectId, CancellationToken cancellationToken = default);
}
