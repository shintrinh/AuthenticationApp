using CommunityToolkit.Mvvm.ComponentModel;
using OtpVault.Core;

namespace OtpVault.Desktop;

public sealed partial class VaultViewModel : ObservableObject
{
    [ObservableProperty] private string query = "";
    [ObservableProperty] private string category = "";
    Dictionary<Guid, string> index = [];
    public List<Account> Accounts { get; private set; } = [];
    public List<string> Groups { get; private set; } = [];
    public void Load(IEnumerable<Account> accounts, IEnumerable<string> groups)
    {
        Accounts = accounts.ToList();
        Groups = groups.Concat(Accounts.Select(x => x.Group)).Where(g => g != "").Distinct().Order().ToList();
        index = Accounts.ToDictionary(a => a.Id, a => a.SearchKey());
    }
    public List<Account> Filter()
    {
        var term = Query.Trim().Normalize();
        IEnumerable<Account> src = Category switch
        {
            "★" => Accounts.Where(a => a.Favorite),
            "↻" => Accounts.Where(a => a.LastUsed > 0).OrderByDescending(a => a.LastUsed),
            "" => Accounts,
            _ => Accounts.Where(a => a.Group == Category)
        };
        return src.Where(a => term.Length == 0 || index[a.Id].Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
    }
}
