using System.Windows;
using System.Windows.Controls;
using DoctorX.Desktop.ViewModels;

namespace DoctorX.Desktop.Views;

public partial class WelcomeView : UserControl
{
    public WelcomeView()
    {
        InitializeComponent();
    }

    private void PwdBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is WelcomeViewModel vm && sender is PasswordBox pb && vm.Password != pb.Password)
        {
            vm.Password = pb.Password;
        }
    }

    private void ConfirmPwdBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is WelcomeViewModel vm && sender is PasswordBox pb && vm.ConfirmPassword != pb.Password)
        {
            vm.ConfirmPassword = pb.Password;
        }
    }
}
