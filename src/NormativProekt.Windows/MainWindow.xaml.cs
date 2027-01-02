namespace NormativProekt.Windows;

public partial class MainWindow : System.Windows.Window
{
    public MainWindow(WindowsApplicationServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        InitializeComponent();
        var viewModel = new MainWindowViewModel(services);
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitializeAsync();
    }
}
