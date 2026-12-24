using System.Windows;
using Doorstep.Services;

namespace Doorstep;

public partial class DisclaimerWindow : Window
{
    public DisclaimerWindow()
    {
        InitializeComponent();
        WindowTheme.Apply(this);
    }

    // Setting the result also closes the dialog.
    private void OnContinue(object sender, RoutedEventArgs e) => DialogResult = true;
}
