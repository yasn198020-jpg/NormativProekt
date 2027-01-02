using NormativProekt.Core.Contracts;

namespace NormativProekt.Infrastructure.Windows.Storage;

/// <summary>
/// Resolves the approved local data directories for the Windows installation.
/// This type only resolves paths; directories are created by the component that uses them.
/// </summary>
public sealed class WindowsStoragePaths
{
    public const string ApplicationDirectoryName = "NormativProekt";

    public WindowsStoragePaths(string? rootDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
        {
            var localApplicationData = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData);

            if (string.IsNullOrWhiteSpace(localApplicationData))
            {
                throw new InvalidOperationException(
                    "Windows did not provide a LocalApplicationData directory.");
            }

            rootDirectory = Path.Combine(localApplicationData, ApplicationDirectoryName);
        }

        RootDirectory = Path.GetFullPath(rootDirectory);
        DatabaseDirectory = Path.Combine(RootDirectory, "Database");
        DocumentsDirectory = Path.Combine(RootDirectory, "Documents");
        OriginalsDirectory = Path.Combine(DocumentsDirectory, "Originals");
        DerivedDirectory = Path.Combine(DocumentsDirectory, "Derived");
        CandidatesDirectory = Path.Combine(DocumentsDirectory, "Candidates");
        MetadataDirectory = Path.Combine(DocumentsDirectory, "Metadata");
        LogsDirectory = Path.Combine(RootDirectory, "Logs");
        TempDirectory = Path.Combine(RootDirectory, "Temp");
        SettingsDirectory = Path.Combine(RootDirectory, "Settings");
        DatabaseFilePath = Path.Combine(DatabaseDirectory, "normativproekt.db");
    }

    public string RootDirectory { get; }

    public string DatabaseDirectory { get; }

    public string DatabaseFilePath { get; }

    public string DocumentsDirectory { get; }

    public string OriginalsDirectory { get; }

    public string DerivedDirectory { get; }

    public string CandidatesDirectory { get; }

    /// <summary>
    /// Stores the file-storage metadata index. The normative application metadata
    /// remains the responsibility of the database infrastructure.
    /// </summary>
    public string MetadataDirectory { get; }

    public string LogsDirectory { get; }

    public string TempDirectory { get; }

    public string SettingsDirectory { get; }

    internal string GetCandidateDirectory(Guid candidateId) =>
        Path.Combine(CandidatesDirectory, candidateId.ToString("N"));

    internal string GetCandidateArtifactPath(Guid candidateId, Guid artifactId) =>
        Path.Combine(GetCandidateDirectory(candidateId), artifactId.ToString("N") + ".pdf");

    internal void EnsureFileStorageDirectories()
    {
        Directory.CreateDirectory(OriginalsDirectory);
        Directory.CreateDirectory(DerivedDirectory);
        Directory.CreateDirectory(MetadataDirectory);
    }

    internal string GetEditionDirectory(StoredDocumentFileKind kind, Guid editionId)
    {
        var parentDirectory = kind switch
        {
            StoredDocumentFileKind.Original => OriginalsDirectory,
            StoredDocumentFileKind.Derived => DerivedDirectory,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        return Path.Combine(parentDirectory, editionId.ToString("N"));
    }
}
