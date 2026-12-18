using System.Windows;
using DoctorX.Desktop.ViewModels;

namespace DoctorX.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(MainShellViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
