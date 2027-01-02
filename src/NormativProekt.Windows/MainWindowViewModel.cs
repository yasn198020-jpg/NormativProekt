using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using NormativProekt.Core.Contracts;
using NormativProekt.Core.Domain.Documents;

namespace NormativProekt.Windows;

/// <summary>Presentation state and user actions for the regulatory publication review workspace.</summary>
public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly WindowsApplicationServices _services;
    private string _searchQuery = string.Empty;
    private string _statusMessage = "Загружаем локальные данные…";
    private string _lastContentCheck = "Проверка содержимого ещё не выполнялась.";
    private string _lastComparison = "Сравнение текста ещё не выполнялось.";
    private DocumentUpdateCandidate? _selectedCandidate;
    private EditionChoice? _selectedEdition;
    private bool _isBusy;
    private DocumentCandidateArtifact? _selectedArtifact;

    public MainWindowViewModel(WindowsApplicationServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;

        DatabaseStatus = "Доступна";
        DatabaseLocation = services.StoragePaths.DatabaseFilePath;
        FileStorageStatus = "Служба подключена";
        var moduleCount = services.CalculationModules.GetRegisteredModules().Count;
        RegisteredModulesStatus = moduleCount == 0
            ? "Расчётные модули пока не зарегистрированы"
            : $"Зарегистрировано модулей: {moduleCount}";

        SearchCommand = new AsyncCommand(SearchAsync, () => !IsBusy && !string.IsNullOrWhiteSpace(SearchQuery));
        RefreshCommand = new AsyncCommand(RefreshAsync, () => !IsBusy);
        ConfirmEditionCommand = new AsyncCommand(ConfirmEditionAsync,
            () => !IsBusy && SelectedCandidate is not null && SelectedEdition is not null &&
                  SelectedCandidate.Kind != DocumentUpdateCandidateKind.KnownPublication);
        CheckContentCommand = new AsyncCommand(CheckContentAsync, () => !IsBusy && SelectedCandidate is not null);
        OpenCandidatePdfCommand = new AsyncCommand(OpenCandidatePdfAsync, () => !IsBusy && SelectedArtifact is not null);
        CompareTextCommand = new AsyncCommand(CompareTextAsync,
            () => !IsBusy && SelectedCandidate?.Kind == DocumentUpdateCandidateKind.KnownPublication);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<DocumentUpdateCandidate> Candidates { get; } = [];
    public ObservableCollection<EditionChoice> Editions { get; } = [];
    public ObservableCollection<string> HistoryItems { get; } = [];
    public ObservableCollection<string> DiffItems { get; } = [];
    public ObservableCollection<DocumentCandidateArtifact> CandidateArtifacts { get; } = [];

    public ICommand SearchCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ConfirmEditionCommand { get; }
    public ICommand CheckContentCommand { get; }
    public ICommand CompareTextCommand { get; }
    public ICommand OpenCandidatePdfCommand { get; }

    public string DatabaseStatus { get; }
    public string DatabaseLocation { get; }
    public string FileStorageStatus { get; }
    public string RegisteredModulesStatus { get; }
    public string ApplicationStatus => IsBusy ? "Выполняется операция…" : "Локальная база готова";

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
                (SearchCommand as AsyncCommand)?.NotifyCanExecuteChanged();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string LastContentCheck
    {
        get => _lastContentCheck;
        private set => SetProperty(ref _lastContentCheck, value);
    }

    public string LastComparison
    {
        get => _lastComparison;
        private set => SetProperty(ref _lastComparison, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(ApplicationStatus));
                NotifyCommands();
            }
        }
    }

    public DocumentUpdateCandidate? SelectedCandidate
    {
        get => _selectedCandidate;
        set
        {
            if (SetProperty(ref _selectedCandidate, value))
            {
                SelectedEdition = value?.KnownEditionId is { } knownEdition
                    ? Editions.FirstOrDefault(item => item.EditionId == knownEdition)
                    : value?.SuggestedDocumentId is { } suggested
                        ? Editions.FirstOrDefault(item => item.DocumentId == suggested)
                        : null;
                NotifyCommands();
                _ = LoadCandidateDetailsAsync(value);
            }
        }
    }

    public DocumentCandidateArtifact? SelectedArtifact
    {
        get => _selectedArtifact;
        set { if (SetProperty(ref _selectedArtifact, value)) NotifyCommands(); }
    }

    public EditionChoice? SelectedEdition
    {
        get => _selectedEdition;
        set
        {
            if (SetProperty(ref _selectedEdition, value))
                NotifyCommands();
        }
    }

    public async Task InitializeAsync()
    {
        await RunBusyAsync(async () =>
        {
            await LoadEditionsAsync();
            await LoadCandidatesAsync();
            StatusMessage = $"Локально сохранено кандидатов для проверки: {Candidates.Count}.";
        });
    }

    private async Task SearchAsync()
    {
        await RunBusyAsync(async () =>
        {
            var result = await _services.DocumentUpdateCandidateScan.ScanAsync(SearchQuery.Trim());
            await LoadCandidatesAsync();
            StatusMessage = $"Просмотрено публикаций: {result.PublicationsScanned}; новых кандидатов: {result.CandidatesAdded}; уже известных: {result.ExistingCandidatesSkipped}.";
        });
    }

    private async Task RefreshAsync()
    {
        await RunBusyAsync(async () =>
        {
            await LoadEditionsAsync();
            await LoadCandidatesAsync();
            StatusMessage = $"Список обновлён. Кандидатов, ожидающих решения: {Candidates.Count}.";
        });
    }

    private async Task ConfirmEditionAsync()
    {
        if (SelectedCandidate is null || SelectedEdition is null) return;
        var candidateId = SelectedCandidate.Id;
        var editionId = SelectedEdition.EditionId;
        await RunBusyAsync(async () =>
        {
            var confirmed = await _services.DocumentUpdateCandidateReview.ConfirmKnownEditionAsync(candidateId, editionId);
            var refreshed = await _services.DocumentUpdateCandidateReviews.GetByIdAsync(candidateId);
            if (refreshed is not null)
            {
                var old = Candidates.FirstOrDefault(item => item.Id == candidateId);
                if (old is not null) Candidates.Remove(old);
                Candidates.Insert(0, refreshed);
                SelectedCandidate = refreshed;
            }
            StatusMessage = confirmed
                ? "Связь кандидата с выбранной архивной редакцией записана как ручное решение. Юридическая применимость этим не подтверждается."
                : "Для этого кандидата уже существует решение о связи с редакцией.";
            await LoadCandidateDetailsAsync(refreshed);
        });
    }

    private async Task CheckContentAsync()
    {
        if (SelectedCandidate is null) return;
        var candidateId = SelectedCandidate.Id;
        await RunBusyAsync(async () =>
        {
            var candidate = await _services.DocumentUpdateCandidateReviews.GetByIdAsync(candidateId)
                ?? throw new InvalidOperationException("Кандидат больше не найден в локальной базе.");
            var result = await _services.DocumentUpdateContentCheck.CheckAsync(candidate);
            LastContentCheck = FormatContentCheck(result);
            await LoadHistoryAsync(candidateId);
            await LoadCandidateArtifactsAsync(candidateId);
            StatusMessage = result.RequiresManualVerification
                ? "Проверка завершена через HTTP. Результат требует ручной проверки источника и документа."
                : "Проверка содержимого завершена. Это не подтверждает юридическую силу публикации.";
        });
    }

    private async Task CompareTextAsync()
    {
        if (SelectedCandidate is null) return;
        var candidateId = SelectedCandidate.Id;
        await RunBusyAsync(async () =>
        {
            var candidate = await _services.DocumentUpdateCandidateReviews.GetByIdAsync(candidateId)
                ?? throw new InvalidOperationException("Кандидат больше не найден в локальной базе.");
            var result = await _services.DocumentUpdateTextComparison.CompareAsync(candidate);
            LastComparison = FormatComparison(result);
            DiffItems.Clear();
            foreach (var segment in result.Segments)
            {
                var lines = segment.Kind switch
                {
                    DocumentTextDiffKind.Added => $"Добавлено · строка {segment.CurrentStartLine}",
                    DocumentTextDiffKind.Removed => $"Удалено · строка {segment.OriginalStartLine}",
                    _ => $"Изменено · строки {segment.OriginalStartLine} → {segment.CurrentStartLine}"
                };
                DiffItems.Add($"{lines}{Environment.NewLine}− {segment.OriginalText}{Environment.NewLine}+ {segment.CurrentText}");
            }
            await LoadHistoryAsync(candidateId);
            StatusMessage = result.RequiresManualVerification
                ? "Сравнение выполнено по HTTP и требует ручной проверки."
                : "Сравнение завершено. Различия показывают текстовые изменения, а не правовой статус.";
        });
    }

    private async Task LoadCandidatesAsync()
    {
        var selectedId = SelectedCandidate?.Id;
        var pending = new List<DocumentUpdateCandidate>();
        const int pageSize = 200;
        for (var offset = 0; ; offset += pageSize)
        {
            var page = await _services.DocumentUpdateCandidates.GetPendingAsync(pageSize, offset);
            pending.AddRange(page);
            if (page.Count < pageSize) break;
        }
        Candidates.Clear();
        foreach (var candidate in pending) Candidates.Add(candidate);

        if (selectedId is { } id && Candidates.All(item => item.Id != id))
        {
            var reviewed = await _services.DocumentUpdateCandidateReviews.GetByIdAsync(id);
            if (reviewed is not null) Candidates.Insert(0, reviewed);
        }

        if (selectedId is { } preserve)
            SelectedCandidate = Candidates.FirstOrDefault(item => item.Id == preserve);
        else if (Candidates.Count > 0)
            SelectedCandidate = Candidates[0];
    }

    private async Task LoadEditionsAsync()
    {
        var entries = new List<DocumentCatalogEntry>();
        const int pageSize = 200;
        for (var offset = 0; ; offset += pageSize)
        {
            var page = await _services.DocumentCatalog.SearchAsync(null, pageSize, offset);
            entries.AddRange(page);
            if (page.Count < pageSize) break;
        }

        Editions.Clear();
        foreach (var entry in entries)
            Editions.Add(new EditionChoice(entry));
    }

    private async Task LoadCandidateDetailsAsync(DocumentUpdateCandidate? candidate)
    {
        if (candidate is null)
        {
            HistoryItems.Clear();
            CandidateArtifacts.Clear();
            SelectedArtifact = null;
            DiffItems.Clear();
            LastContentCheck = "Проверка содержимого ещё не выполнялась.";
            LastComparison = "Сравнение текста ещё не выполнялось.";
            return;
        }

        try
        {
            await LoadHistoryAsync(candidate.Id);
            await LoadCandidateArtifactsAsync(candidate.Id);
        }
        catch (Exception exception)
        {
            StatusMessage = $"Не удалось загрузить историю: {exception.Message}";
        }
    }

    private async Task LoadHistoryAsync(Guid candidateId)
    {
        var checks = await _services.DocumentUpdateContentChecks.GetByCandidateAsync(candidateId, 50, 0);
        var comparisons = await _services.DocumentUpdateTextComparisons.GetByCandidateAsync(candidateId, 50, 0);
        var inspections = await _services.CandidateInspections.GetByCandidateAsync(candidateId, 50, 0);
        HistoryItems.Clear();
        foreach (var check in checks)
            HistoryItems.Add($"Проверка файла · {check.CheckedAtUtc.ToLocalTime():g} · {check.Status}{(check.RequiresManualVerification ? " · HTTP: ручная проверка" : string.Empty)}");
        foreach (var inspection in inspections)
            HistoryItems.Add($"Просмотр PDF · {inspection.InspectedAtUtc.ToLocalTime():g} · {inspection.Note ?? "без заметки"}");
        foreach (var comparison in comparisons)
            HistoryItems.Add($"Сравнение текста · {comparison.ComparedAtUtc.ToLocalTime():g} · {comparison.Status}{(comparison.RequiresManualVerification ? " · HTTP: ручная проверка" : string.Empty)}");
        LastContentCheck = checks.Count > 0
            ? FormatContentCheck(checks[0])
            : "Проверка содержимого ещё не выполнялась.";
        if (comparisons.Count > 0)
        {
            LastComparison = FormatComparison(comparisons[0]);
            DiffItems.Clear();
            foreach (var segment in comparisons[0].Segments)
                DiffItems.Add($"{segment.Kind} · {segment.OriginalStartLine?.ToString() ?? "—"} → {segment.CurrentStartLine?.ToString() ?? "—"}{Environment.NewLine}− {segment.OriginalText}{Environment.NewLine}+ {segment.CurrentText}");
        }
        else
        {
            LastComparison = "Сравнение текста ещё не выполнялось.";
            DiffItems.Clear();
        }
    }


    private async Task LoadCandidateArtifactsAsync(Guid candidateId)
    {
        var items = await _services.CandidateArtifacts.GetByCandidateAsync(candidateId, 200, 0);
        CandidateArtifacts.Clear();
        foreach (var item in items) CandidateArtifacts.Add(item);
        SelectedArtifact = CandidateArtifacts.FirstOrDefault();
    }

    private async Task OpenCandidatePdfAsync()
    {
        if (SelectedArtifact is null) return;
        var artifact = SelectedArtifact;
        var window = new CandidatePdfViewerWindow(_services, artifact);
        window.Owner = System.Windows.Application.Current.MainWindow;
        window.ShowDialog();
        await LoadHistoryAsync(artifact.CandidateId);
    }

    private static string FormatContentCheck(DocumentUpdateContentCheck check)
    {
        var candidateHash = check.CandidateSha256 is null ? "не получен" : check.CandidateSha256;
        var baselineHash = check.BaselineSha256 is null ? "нет архивной базы" : check.BaselineSha256;
        return $"{check.Status}. Размер публикации: {check.CandidateLength?.ToString() ?? "—"} байт. SHA-256: {candidateHash}. Архивный SHA-256: {baselineHash}. " +
               (check.Diagnostic ?? string.Empty) +
               (check.RequiresManualVerification ? " Канал HTTP — требуется самостоятельная проверка." : string.Empty);
    }

    private static string FormatComparison(DocumentUpdateTextComparison comparison) =>
        $"{comparison.Status}. Добавлено: {comparison.AddedFragmentCount}; удалено: {comparison.RemovedFragmentCount}; изменено: {comparison.ChangedFragmentCount}. " +
        $"Страниц: {comparison.BaselinePageCount?.ToString() ?? "—"} → {comparison.CandidatePageCount?.ToString() ?? "—"}. " +
        (comparison.Diagnostic ?? string.Empty) +
        (comparison.RequiresManualVerification ? " Канал HTTP — требуется самостоятельная проверка." : string.Empty);

    private async Task RunBusyAsync(Func<Task> action)
    {
        if (IsBusy) return;
        IsBusy = true;
        try { await action(); }
        catch (OperationCanceledException) { StatusMessage = "Операция отменена."; }
        catch (Exception exception) { StatusMessage = $"Ошибка: {exception.Message}"; }
        finally { IsBusy = false; }
    }

    private void NotifyCommands()
    {
        foreach (var command in new[] { SearchCommand, RefreshCommand, ConfirmEditionCommand, CheckContentCommand, CompareTextCommand, OpenCandidatePdfCommand })
            (command as AsyncCommand)?.NotifyCanExecuteChanged();
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public sealed class EditionChoice
    {
        public EditionChoice(DocumentCatalogEntry entry)
        {
            EditionId = entry.Edition.Id;
            DocumentId = entry.Document.Id;
            var date = entry.Edition.PublishedOn?.ToString("dd.MM.yyyy") ?? "дата не указана";
            var edition = entry.Edition.EditionLabel ?? "редакция без обозначения";
            DisplayName = $"{entry.Document.Designation} — {entry.Document.Title} · {edition} · {date}" +
                          (entry.OriginalFile is null ? " · оригинал PDF отсутствует" : " · PDF архивирован");
        }
        public Guid EditionId { get; }
        public Guid DocumentId { get; }
        public string DisplayName { get; }
    }

    private sealed class AsyncCommand(Func<Task> execute, Func<bool> canExecute) : ICommand
    {
        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => canExecute();
        public async void Execute(object? parameter) => await execute();
        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
