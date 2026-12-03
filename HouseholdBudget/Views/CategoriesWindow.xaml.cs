using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HouseholdBudget.Data;
using HouseholdBudget.Models;

namespace HouseholdBudget.Views;

public partial class CategoriesWindow : Window
{
    private readonly CategoryRepository _repository;

    public CategoriesWindow(CategoryRepository repository)
    {
        InitializeComponent();
        _repository = repository;
        Reload();
    }

    private void Reload() => CategoryList.ItemsSource = _repository.GetAll();

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var name = NewNameBox.Text.Trim();
        if (name == "")
        {
            MessageBox.Show("Type a name for the new category.");
            return;
        }

        var kind = ((ComboBoxItem)NewKindBox.SelectedItem).Content.ToString()!;
        if (!_repository.Add(name, kind))
        {
            MessageBox.Show("A category with that name already exists.");
            return;
        }

        NewNameBox.Clear();
        Reload();
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (CategoryList.SelectedItem is not Category selected)
        {
            MessageBox.Show("Select a category first.");
            return;
        }
        if (selected.IsLocked)
        {
            MessageBox.Show("Core categories can't be renamed.");
            return;
        }

        var name = NewNameBox.Text.Trim();
        if (name == "")
        {
            MessageBox.Show("Type the new name in the box first.");
            return;
        }

        if (!_repository.Rename(selected.Id, name))
        {
            MessageBox.Show("A category with that name already exists.");
            return;
        }

        NewNameBox.Clear();
        Reload();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (CategoryList.SelectedItem is not Category selected)
        {
            MessageBox.Show("Select a category first.");
            return;
        }
        if (selected.IsLocked)
        {
            MessageBox.Show("Core categories can't be deleted.");
            return;
        }

        if (!_repository.Delete(selected.Id))
        {
            MessageBox.Show("This category is used by existing entries, so it can't be deleted. " +
                            "Change or delete those entries first.");
            return;
        }

        Reload();
    }
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        else if (e.Key == Key.Delete && CategoryList.IsKeyboardFocusWithin) { Delete_Click(sender, e); e.Handled = true; }
    }
}