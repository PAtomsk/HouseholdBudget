using HouseholdBudget.Data;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace HouseholdBudget.Views;

public partial class ProfileWindow : Window
{
    public record ProfileItem(string Name, string Path);

    public string SelectedPath { get; private set; } = "";

    public ProfileWindow()
    {
        InitializeComponent();
        Reload();
    }

    private void Reload()
    {
        var items = Directory.GetFiles(Profiles.Folder, "*.db")
            .OrderBy(f => f)
            .Select(f => new ProfileItem(System.IO.Path.GetFileNameWithoutExtension(f), f))
            .ToList();

        ProfileList.ItemsSource = items;
        if (items.Count > 0) ProfileList.SelectedIndex = 0;
    }

    private void Open_Click(object sender, RoutedEventArgs e) => OpenSelected();

    private void List_DoubleClick(object sender, MouseButtonEventArgs e) => OpenSelected();

    private void OpenSelected()
    {
        if (ProfileList.SelectedItem is not ProfileItem item)
        {
            MessageBox.Show("Select a profile first.");
            return;
        }
        SelectedPath = item.Path;
        DialogResult = true;
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        var name = NewNameBox.Text.Trim();
        if (name == "" || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
        {
            MessageBox.Show("Type a profile name without special characters such as \\ / : * ? \" < > |");
            return;
        }

        var path = Profiles.PathFor(name);
        if (File.Exists(path))
        {
            MessageBox.Show("A profile with that name already exists.");
            return;
        }

        SelectedPath = path;   // the file itself is created when the main window opens it
        DialogResult = true;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Budget profiles (*.db)|*.db",
            InitialDirectory = Profiles.Folder
        };
        if (dialog.ShowDialog() == true)
        {
            SelectedPath = dialog.FileName;
            DialogResult = true;
        }
    }
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        else if (e.Key == Key.Enter && ProfileList.IsKeyboardFocusWithin) { OpenSelected(); e.Handled = true; }
    }
}