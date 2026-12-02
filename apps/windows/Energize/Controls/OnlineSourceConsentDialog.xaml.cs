using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Controls;

public sealed partial class OnlineSourceConsentDialog : ContentDialog
{
    public OnlineSourceConsentDialog()
    {
        InitializeComponent();
    }

    private void AgreementCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        IsPrimaryButtonEnabled = AgreementCheckBox.IsChecked == true;
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (AgreementCheckBox.IsChecked != true)
            args.Cancel = true;
    }
}
