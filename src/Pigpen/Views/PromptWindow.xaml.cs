using System.Windows;

namespace Pigpen.Views;

public partial class PromptWindow : Window
{
    private PromptWindow(string title, string body, string primary, string? secondary)
    {
        InitializeComponent();
        Title = title;
        Heading.Text = title;
        Body.Text = body;
        Primary.Content = primary;
        if (secondary is null)
            Secondary.Visibility = Visibility.Collapsed;
        else
            Secondary.Content = secondary;
    }

    /// <summary>Shows the prompt modally. True if the primary button was chosen.</summary>
    public static bool Ask(string title, string body, string primary, string? secondary = null, Window? owner = null)
    {
        var window = new PromptWindow(title, body, primary, secondary);
        if (owner is not null && owner.IsVisible)
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        return window.ShowDialog() == true;
    }

    private void OnPrimary(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnSecondary(object sender, RoutedEventArgs e) => DialogResult = false;
}
