using Nexora.App.Localization;
using Nexora.App.ViewModels;
using Nexora.Core.Configuration;
using Nexora.Core.Models;

internal static class ServerNamingChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var previous = Strings.Current.Language;
        bool translate = ServerRowViewModel.Translate;
        try
        {
            ServerRowViewModel.Translate = true;
            Strings.Use(AppLanguage.Persian);
            ServerRowViewModel Row(string id, string name) => new(new VpnServer { Id=id, Name=name, Host="example.invalid", Port=443, Protocol=VpnProtocol.VLess });
            var first=Row("a", "Finland new" ); var second=Row("b", "فنلاند جدید");
            var germany=Row("c", "Germany NEW"); var germany2=Row("d", "Germany new");
            var numbered=Row("e", "Finland new 1");
            var rows = new[]{second, germany2, first, germany, numbered};
            check(first.Name=="فنلاند جدید" && germany.Name=="آلمان جدید", "NEW qualifiers are translated for Finland and Germany");
            ServerRowViewModel.NumberDuplicateNames(rows);
            check(first.Name=="فنلاند جدید 2" && second.Name=="فنلاند جدید 3" && numbered.Name=="فنلاند جدید 1", "Duplicate names get unique numbers without colliding with existing provider numbers");
            check(germany.Name=="آلمان جدید 1" && germany2.Name=="آلمان جدید 2", "Duplicate numbering is separate for each country and label");
            var names=rows.ToDictionary(r=>r.Server.Id,r=>r.Name);
            ServerRowViewModel.NumberDuplicateNames(rows.Reverse());
            check(rows.All(r=>names[r.Server.Id]==r.Name), "Reordering servers does not change assigned numbers");
            ServerRowViewModel.NumberDuplicateNames(new[]{first});
            check(first.Name=="فنلاند جدید", "A removed duplicate clears the obsolete display number");
            check(Row("f", "Finland new 2.5X").Name=="فنلاند جدید 2.5X (ضریب مصرف 2.5 برابر)", "Traffic multiplier preserves 2.5X exactly and explains its meaning in Persian");
            check(Countries.LocaliseQualifier("1x 0.5X")=="1x (ضریب مصرف 1 برابر) 0.5X (ضریب مصرف 0.5 برابر)", "Integer and fractional multipliers retain their original spelling");
            check(Countries.LocaliseQualifier("@new https://new.example/2.5X")=="@new https://new.example/2.5X "+Strings.Get("Label.HandleHint"), "Translation and multiplier explanations preserve handles and URLs");
            Strings.Use(AppLanguage.English);
            check(Row("f", "Finland new 2.5X").Name=="Finland new 2.5X (traffic multiplier 2.5)", "English multiplier description preserves the original value");
            ServerRowViewModel.Translate=false;
            check(second.Name=="فنلاند جدید" && Row("f", "Finland new 2.5X").Name=="Finland new 2.5X", "Disabling translation displays original provider names unchanged");
        }
        finally { ServerRowViewModel.Translate=translate; Strings.Use(previous); }
    }
}

