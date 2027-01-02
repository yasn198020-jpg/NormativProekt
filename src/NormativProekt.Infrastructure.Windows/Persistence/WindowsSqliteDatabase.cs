using Microsoft.Data.Sqlite;
using NormativProekt.Infrastructure.Windows.Storage;

namespace NormativProekt.Infrastructure.Windows.Persistence;

/// <summary>
/// Opens and initializes the local SQLite database for this Windows installation.
/// Schema changes are applied once and recorded in the database itself.
/// </summary>
public sealed class WindowsSqliteDatabase
{
    private readonly WindowsStoragePaths _paths;
    private readonly string _connectionString;

    public WindowsSqliteDatabase(WindowsStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _paths.DatabaseFilePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false
        };

        _connectionString = connectionString.ToString();
    }

    /// <summary>
    /// Opens the local database, creating its directory and file when necessary.
    /// The caller owns and must dispose the returned connection.
    /// </summary>
    public async Task<SqliteConnection> OpenConnectionAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(_paths.DatabaseDirectory);

        var connection = new SqliteConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Applies all pending schema migrations atomically.
    /// Safe to call on every application startup.
    /// </summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using (var historyCommand = connection.CreateCommand())
        {
            historyCommand.CommandText = """
                CREATE TABLE IF NOT EXISTS schema_migrations (
                    version INTEGER NOT NULL PRIMARY KEY,
                    name TEXT NOT NULL,
                    applied_at_utc TEXT NOT NULL
                );
                """;
            await historyCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await ApplyMigrationAsync(
            connection,
            1,
            "Initial regulatory document catalog",
            InitialCatalogSchema,
            cancellationToken);

        await ApplyMigrationAsync(
            connection,
            2,
            "PDF text extraction provenance",
            PdfTextExtractionSchema,
            cancellationToken);

        await ApplyMigrationAsync(
            connection,
            3,
            "PDF document metadata",
            PdfDocumentMetadataSchema,
            cancellationToken);

        await ApplyMigrationAsync(
            connection,
            4,
            "PDF OCR provenance",
            PdfOcrMetadataSchema,
            cancellationToken);

        await ApplyMigrationAsync(
            connection,
            5,
            "Discovered document update candidates",
            DocumentUpdateCandidatesSchema,
            cancellationToken);

        await ApplyMigrationAsync(
            connection,
            6,
            "Document source provider identity",
            DocumentSourceProviderIdentitySchema,
            cancellationToken);

        await ApplyMigrationAsync(
            connection,
            7,
            "Document update content check history",
            DocumentUpdateContentChecksSchema,
            cancellationToken);

        await ApplyMigrationAsync(
            connection,
            8,
            "Document update text comparison history",
            DocumentUpdateTextComparisonsSchema,
            cancellationToken);

        await ApplyMigrationAsync(
            connection,
            9,
            "Manual publication-to-edition review decisions",
            DocumentUpdateCandidateReviewsSchema,
            cancellationToken);

        await ApplyMigrationAsync(
            connection,
            10,
            "Downloaded candidate PDF artifacts",
            DocumentCandidateArtifactsSchema,
            cancellationToken);

        await ApplyMigrationAsync(
            connection,
            11,
            "Manual candidate PDF inspection history",
            DocumentCandidateInspectionsSchema,
            cancellationToken);
    }

    private static async Task ApplyMigrationAsync(
        SqliteConnection connection,
        int version,
        string name,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var checkCommand = connection.CreateCommand())
        {
            checkCommand.Transaction = (SqliteTransaction)transaction;
            checkCommand.CommandText =
                "SELECT COUNT(*) FROM schema_migrations WHERE version = $version;";
            checkCommand.Parameters.AddWithValue("$version", version);
            var exists = Convert.ToInt32(
                await checkCommand.ExecuteScalarAsync(cancellationToken));

            if (exists != 0)
            {
                await transaction.CommitAsync(cancellationToken);
                return;
            }
        }

        await using (var migrationCommand = connection.CreateCommand())
        {
            migrationCommand.Transaction = (SqliteTransaction)transaction;
            migrationCommand.CommandText = sql;
            await migrationCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var recordCommand = connection.CreateCommand())
        {
            recordCommand.Transaction = (SqliteTransaction)transaction;
            recordCommand.CommandText = """
                INSERT INTO schema_migrations (version, name, applied_at_utc)
                VALUES ($version, $name, $appliedAtUtc);
                """;
            recordCommand.Parameters.AddWithValue("$version", version);
            recordCommand.Parameters.AddWithValue("$name", name);
            recordCommand.Parameters.AddWithValue(
                "$appliedAtUtc",
                DateTimeOffset.UtcNow.ToString("O"));
            await recordCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }


    private const string DocumentCandidateInspectionsSchema = """
        CREATE TABLE document_candidate_inspections (
            id TEXT NOT NULL PRIMARY KEY,
            candidate_id TEXT NOT NULL,
            artifact_id TEXT NOT NULL,
            inspected_at_utc TEXT NOT NULL,
            note TEXT NULL,
            FOREIGN KEY(candidate_id) REFERENCES document_update_candidates(id) ON DELETE RESTRICT,
            FOREIGN KEY(artifact_id) REFERENCES document_candidate_artifacts(id) ON DELETE RESTRICT
        );
        CREATE INDEX ix_document_candidate_inspections_candidate
            ON document_candidate_inspections(candidate_id, inspected_at_utc DESC);
        """;

    private const string DocumentCandidateArtifactsSchema = """
        CREATE TABLE document_candidate_artifacts (
            id TEXT NOT NULL PRIMARY KEY,
            candidate_id TEXT NOT NULL,
            created_at_utc TEXT NOT NULL,
            original_file_name TEXT NOT NULL,
            media_type TEXT NOT NULL,
            length INTEGER NOT NULL CHECK (length >= 0),
            sha256 TEXT NOT NULL CHECK (
                length(sha256) = 64 AND sha256 NOT GLOB '*[^0-9a-f]*'),
            source_uri TEXT NOT NULL,
            transport INTEGER NOT NULL CHECK (transport IN (1, 2)),
            FOREIGN KEY (candidate_id) REFERENCES document_update_candidates(id)
                ON UPDATE RESTRICT ON DELETE RESTRICT
        );
        CREATE INDEX ix_document_candidate_artifacts_candidate
            ON document_candidate_artifacts(candidate_id, created_at_utc DESC);
        """;

    private const string DocumentUpdateCandidateReviewsSchema = """
        CREATE TABLE document_update_candidate_reviews (
            candidate_id TEXT NOT NULL PRIMARY KEY,
            edition_id TEXT NOT NULL,
            confirmed_at_utc TEXT NOT NULL,
            FOREIGN KEY (candidate_id) REFERENCES document_update_candidates(id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            FOREIGN KEY (edition_id) REFERENCES document_editions(id)
                ON UPDATE RESTRICT ON DELETE RESTRICT
        );
        CREATE INDEX ix_document_update_candidate_reviews_edition
            ON document_update_candidate_reviews(edition_id);
        """;

    private const string DocumentUpdateTextComparisonsSchema = """
        CREATE TABLE document_update_text_comparisons (
            id TEXT NOT NULL PRIMARY KEY,
            candidate_id TEXT NOT NULL,
            compared_at_utc TEXT NOT NULL,
            status INTEGER NOT NULL CHECK (status BETWEEN 1 AND 10),
            baseline_edition_id TEXT NULL,
            baseline_original_file_id TEXT NULL,
            baseline_text_file_id TEXT NULL,
            baseline_text_sha256 TEXT NULL CHECK (baseline_text_sha256 IS NULL OR
                (length(baseline_text_sha256) = 64 AND baseline_text_sha256 NOT GLOB '*[^0-9a-f]*')),
            candidate_text_sha256 TEXT NULL CHECK (candidate_text_sha256 IS NULL OR
                (length(candidate_text_sha256) = 64 AND candidate_text_sha256 NOT GLOB '*[^0-9a-f]*')),
            baseline_page_count INTEGER NULL CHECK (baseline_page_count IS NULL OR baseline_page_count >= 0),
            candidate_page_count INTEGER NULL CHECK (candidate_page_count IS NULL OR candidate_page_count >= 0),
            candidate_extractor TEXT NULL,
            segments_json TEXT NOT NULL,
            acquisition_uri TEXT NULL,
            transport INTEGER NULL CHECK (transport IS NULL OR transport IN (1, 2)),
            diagnostic TEXT NULL,
            FOREIGN KEY (candidate_id) REFERENCES document_update_candidates (id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            FOREIGN KEY (baseline_edition_id) REFERENCES document_editions (id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            FOREIGN KEY (baseline_original_file_id) REFERENCES stored_document_files (id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            FOREIGN KEY (baseline_text_file_id) REFERENCES stored_document_files (id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            CHECK ((acquisition_uri IS NULL AND transport IS NULL) OR
                   (acquisition_uri IS NOT NULL AND transport IS NOT NULL)),
            CHECK (status != 1 OR
                   (baseline_edition_id IS NOT NULL AND baseline_original_file_id IS NOT NULL AND
                    baseline_text_file_id IS NOT NULL AND baseline_text_sha256 IS NOT NULL AND
                    candidate_text_sha256 IS NOT NULL AND baseline_page_count IS NOT NULL AND
                    candidate_page_count IS NOT NULL AND candidate_extractor IS NOT NULL))
        );

        CREATE INDEX ix_document_update_text_comparisons_candidate
            ON document_update_text_comparisons (candidate_id, compared_at_utc);
        """;

    private const string DocumentUpdateContentChecksSchema = """
        CREATE TABLE document_update_content_checks (
            id TEXT NOT NULL PRIMARY KEY,
            candidate_id TEXT NOT NULL,
            checked_at_utc TEXT NOT NULL,
            status INTEGER NOT NULL CHECK (status IN (1, 2, 3, 4, 5, 6, 7)),
            candidate_length INTEGER NULL CHECK (candidate_length IS NULL OR candidate_length >= 0),
            candidate_sha256 TEXT NULL CHECK (candidate_sha256 IS NULL OR
                (length(candidate_sha256) = 64 AND candidate_sha256 NOT GLOB '*[^0-9a-f]*')),
            baseline_edition_id TEXT NULL,
            baseline_file_id TEXT NULL,
            baseline_length INTEGER NULL CHECK (baseline_length IS NULL OR baseline_length >= 0),
            baseline_sha256 TEXT NULL CHECK (baseline_sha256 IS NULL OR
                (length(baseline_sha256) = 64 AND baseline_sha256 NOT GLOB '*[^0-9a-f]*')),
            acquisition_uri TEXT NULL,
            transport INTEGER NULL CHECK (transport IS NULL OR transport IN (1, 2)),
            diagnostic TEXT NULL,
            FOREIGN KEY (candidate_id) REFERENCES document_update_candidates(id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            FOREIGN KEY (baseline_edition_id) REFERENCES document_editions(id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            FOREIGN KEY (baseline_file_id) REFERENCES stored_document_files(id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            CHECK ((acquisition_uri IS NULL AND transport IS NULL) OR
                   (acquisition_uri IS NOT NULL AND transport IS NOT NULL))
        );
        CREATE INDEX ix_document_update_content_checks_candidate
            ON document_update_content_checks(candidate_id, checked_at_utc DESC);
        """;

    private const string DocumentSourceProviderIdentitySchema = """
        ALTER TABLE document_sources ADD COLUMN source_code TEXT NULL;
        CREATE INDEX ix_document_sources_source_reference
            ON document_sources (source_code COLLATE NOCASE, locator);
        """;

    private const string DocumentUpdateCandidatesSchema = """
        CREATE TABLE document_update_candidates (
            id TEXT NOT NULL PRIMARY KEY,
            source_code TEXT NOT NULL COLLATE NOCASE,
            locator TEXT NOT NULL,
            title TEXT NOT NULL,
            designation TEXT NULL,
            detected_at_utc TEXT NOT NULL,
            candidate_kind INTEGER NOT NULL CHECK (candidate_kind IN (1, 2, 3, 4)),
            suggested_document_id TEXT NULL,
            known_edition_id TEXT NULL,
            review_status INTEGER NOT NULL DEFAULT 1 CHECK (review_status = 1),
            CHECK ((candidate_kind = 2 AND suggested_document_id IS NOT NULL) OR
                   (candidate_kind <> 2 AND suggested_document_id IS NULL)),
            CHECK ((candidate_kind = 4 AND known_edition_id IS NOT NULL) OR
                   (candidate_kind <> 4 AND known_edition_id IS NULL))
        );

        CREATE UNIQUE INDEX ux_document_update_candidates_source_locator
            ON document_update_candidates (source_code COLLATE NOCASE, locator);

        CREATE INDEX ix_document_update_candidates_pending
            ON document_update_candidates (review_status, detected_at_utc);
        """;

    private const string PdfDocumentMetadataSchema = """
        ALTER TABLE document_text_extractions
            ADD COLUMN metadata_json TEXT NULL;
        """;

    private const string PdfOcrMetadataSchema = """
        ALTER TABLE document_text_extractions
            ADD COLUMN ocr_metadata_json TEXT NULL;
        """;

    private const string PdfTextExtractionSchema = """
        CREATE TABLE document_text_extractions (
            id TEXT NOT NULL PRIMARY KEY,
            edition_id TEXT NOT NULL,
            original_file_id TEXT NOT NULL,
            derived_file_id TEXT NULL,
            status INTEGER NOT NULL,
            page_count INTEGER NOT NULL CHECK (page_count >= 0),
            character_count INTEGER NOT NULL CHECK (character_count >= 0),
            extractor TEXT NOT NULL,
            diagnostic TEXT NULL,
            extracted_at_utc TEXT NOT NULL,
            original_sha256 TEXT NOT NULL CHECK (
                length(original_sha256) = 64 AND original_sha256 NOT GLOB '*[^0-9a-f]*'),
            FOREIGN KEY (edition_id) REFERENCES document_editions (id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            FOREIGN KEY (original_file_id) REFERENCES stored_document_files (id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            FOREIGN KEY (derived_file_id) REFERENCES stored_document_files (id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            CHECK ((status = 1 AND derived_file_id IS NOT NULL AND character_count > 0) OR
                   (status IN (2, 3) AND derived_file_id IS NULL AND character_count = 0))
        );

        CREATE INDEX ix_document_text_extractions_original_file_id
            ON document_text_extractions (original_file_id);

        CREATE INDEX ix_document_text_extractions_edition_id
            ON document_text_extractions (edition_id);
        """;

    private const string InitialCatalogSchema = """
        CREATE TABLE normative_documents (
            id TEXT NOT NULL PRIMARY KEY,
            designation TEXT NOT NULL,
            title TEXT NOT NULL,
            created_at_utc TEXT NOT NULL,
            updated_at_utc TEXT NOT NULL
        );

        CREATE INDEX ix_normative_documents_designation
            ON normative_documents (designation);

        CREATE TABLE document_editions (
            id TEXT NOT NULL PRIMARY KEY,
            document_id TEXT NOT NULL,
            edition_label TEXT NULL,
            adopted_on TEXT NULL,
            published_on TEXT NULL,
            effective_from TEXT NULL,
            ceased_on TEXT NULL,
            created_at_utc TEXT NOT NULL,
            FOREIGN KEY (document_id) REFERENCES normative_documents (id)
                ON UPDATE RESTRICT ON DELETE RESTRICT
        );

        CREATE INDEX ix_document_editions_document_id
            ON document_editions (document_id);

        CREATE TABLE document_sources (
            id TEXT NOT NULL PRIMARY KEY,
            edition_id TEXT NOT NULL,
            locator TEXT NOT NULL,
            source_type INTEGER NOT NULL,
            retrieved_at_utc TEXT NOT NULL,
            content_sha256 TEXT NULL,
            verification_status INTEGER NOT NULL,
            acquisition_uri TEXT NULL,
            transport INTEGER NULL,
            FOREIGN KEY (edition_id) REFERENCES document_editions (id)
                ON UPDATE RESTRICT ON DELETE RESTRICT,
            CHECK ((acquisition_uri IS NULL AND transport IS NULL) OR
                   (acquisition_uri IS NOT NULL AND transport IS NOT NULL)),
            CHECK (content_sha256 IS NULL OR
                   (length(content_sha256) = 64 AND content_sha256 NOT GLOB '*[^0-9a-f]*'))
        );

        CREATE INDEX ix_document_sources_edition_id
            ON document_sources (edition_id);

        CREATE TABLE stored_document_files (
            id TEXT NOT NULL PRIMARY KEY,
            edition_id TEXT NOT NULL,
            kind INTEGER NOT NULL,
            file_name TEXT NOT NULL,
            media_type TEXT NOT NULL,
            length INTEGER NOT NULL CHECK (length >= 0),
            sha256 TEXT NOT NULL CHECK (
                length(sha256) = 64 AND sha256 NOT GLOB '*[^0-9a-f]*'),
            stored_at_utc TEXT NOT NULL,
            FOREIGN KEY (edition_id) REFERENCES document_editions (id)
                ON UPDATE RESTRICT ON DELETE RESTRICT
        );

        CREATE INDEX ix_stored_document_files_edition_id
            ON stored_document_files (edition_id);

        CREATE UNIQUE INDEX ux_stored_document_files_original_per_edition
            ON stored_document_files (edition_id)
            WHERE kind = 1;
        """;
}
