using System.IO;

namespace HouseholdBudget.Data;

public static class Profiles
{
    // Where profiles live: Documents\HouseholdBudget
    public static string Folder
    {
        get
        {
            var folder = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "HouseholdBudget");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public static string PathFor(string name) => System.IO.Path.Combine(Folder, name + ".db");
}