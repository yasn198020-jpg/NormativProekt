namespace NormativProekt.Windows;

public partial class MainWindow : System.Windows.Window
{
    public MainWindow(WindowsApplicationServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        InitializeComponent();
        DataContext = new MainWindowViewModel(services);
    }
}
