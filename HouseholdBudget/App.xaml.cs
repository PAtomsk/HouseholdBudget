using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using HouseholdBudget.Views;

namespace HouseholdBudget;

public partial class App : Application
{
    public App()
    {
        // Make number and date formatting in XAML follow your Windows settings
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(
                XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Without this, WPF would exit as soon as the profile window closes
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var profileWindow = new ProfileWindow();
        if (profileWindow.ShowDialog() != true)
        {
            Shutdown();
            return;
        }

        var main = new MainWindow(profileWindow.SelectedPath);
        MainWindow = main;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        main.Show();
    }
}