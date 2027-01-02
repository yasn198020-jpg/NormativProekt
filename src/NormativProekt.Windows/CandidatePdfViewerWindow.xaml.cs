using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using NormativProekt.Core.Domain.Documents;
using UglyToad.PdfPig;

namespace NormativProekt.Windows;

public partial class CandidatePdfViewerWindow : Window
{
    private readonly WindowsApplicationServices _services;
    private readonly DocumentCandidateArtifact _artifact;
    private int _pageIndex;
    private int _pageCount;

    public CandidatePdfViewerWindow(WindowsApplicationServices services, DocumentCandidateArtifact artifact)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _artifact = artifact ?? throw new ArgumentNullException(nameof(artifact));
        InitializeComponent();
        Loaded += async (_, _) => await LoadPdfAsync();
    }

    private async Task LoadPdfAsync()
    {
        try
        {
            if (!await _services.CandidatePdfStorage.VerifyIntegrityAsync(
                    _artifact.CandidateId, _artifact.Id, _artifact.Length, _artifact.Sha256))
                throw new InvalidDataException("Файл не прошёл проверку длины и SHA-256. Просмотр заблокирован.");
            await using var stream = await _services.CandidatePdfStorage.OpenReadAsync(_artifact.CandidateId, _artifact.Id);
            using (var document = PdfDocument.Open(stream))
                _pageCount = document.NumberOfPages;
            if (_pageCount < 1) throw new InvalidDataException("PDF не содержит страниц.");
            FileTitle.Text = _artifact.OriginalFileName;
            Provenance.Text = $"Получен: {_artifact.CreatedAtUtc.ToLocalTime():g} · {_artifact.Transport.ToString().ToUpperInvariant()} · {_artifact.SourceUri} · {_artifact.Length:N0} байт · SHA-256 {_artifact.Sha256}";
            await RenderPageAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Не удалось открыть PDF", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
        }
    }

    private async Task RenderPageAsync()
    {
        if (!await _services.CandidatePdfStorage.VerifyIntegrityAsync(
                _artifact.CandidateId, _artifact.Id, _artifact.Length, _artifact.Sha256))
            throw new InvalidDataException("Целостность PDF изменилась. Рендеринг остановлен.");
        await using var stream = await _services.CandidatePdfStorage.OpenReadAsync(_artifact.CandidateId, _artifact.Id);
        var bytes = _services.CandidatePdfRenderer.RenderPage(stream, _pageIndex);
        var bitmap = new BitmapImage();
        using var memory = new MemoryStream(bytes);
        bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = memory; bitmap.EndInit(); bitmap.Freeze();
        PageImage.Source = bitmap;
        PageLabel.Text = $"Страница {_pageIndex + 1} из {_pageCount}";
        PreviousButton.IsEnabled = _pageIndex > 0;
        NextButton.IsEnabled = _pageIndex + 1 < _pageCount;
    }

    private async void Previous_Click(object sender, RoutedEventArgs e)
    {
        if (_pageIndex <= 0) return;
        _pageIndex--;
        await RenderPageAsync();
    }

    private async void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_pageIndex + 1 >= _pageCount) return;
        _pageIndex++;
        await RenderPageAsync();
    }

    private async void Inspect_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new InspectionNoteWindow { Owner = this };
        if (dialog.ShowDialog() != true) return;
        await _services.CandidateInspections.AddAsync(new DocumentCandidateInspection(
            _artifact.CandidateId, _artifact.Id, DateTimeOffset.UtcNow, dialog.Note));
        MessageBox.Show(this,
            "Факт просмотра записан в локальную историю. Эта отметка не подтверждает подлинность, юридическую силу или применимость документа.",
            "Просмотр зафиксирован", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}

internal sealed class InspectionNoteWindow : Window
{
    private readonly System.Windows.Controls.TextBox _note;
    public string? Note => _note.Text;
    public InspectionNoteWindow()
    {
        Title = "Зафиксировать просмотр"; Width = 480; Height = 230; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new System.Windows.Controls.StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new System.Windows.Controls.TextBlock {
            Text = "Отметка означает только то, что содержимое было просмотрено. Не является юридической проверкой.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,10)
        });
        _note = new System.Windows.Controls.TextBox { AcceptsReturn = true, Height = 75, TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(_note);
        var buttons = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,12,0,0) };
        var ok = new System.Windows.Controls.Button { Content = "Зафиксировать", Padding = new Thickness(12,5,12,5), IsDefault = true, Margin = new Thickness(0,0,8,0) };
        ok.Click += (_, _) => { DialogResult = true; };
        var cancel = new System.Windows.Controls.Button { Content = "Отмена", Padding = new Thickness(12,5,12,5), IsCancel = true };
        buttons.Children.Add(ok); buttons.Children.Add(cancel); panel.Children.Add(buttons); Content = panel;
    }
}
