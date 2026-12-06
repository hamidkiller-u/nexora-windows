using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nexora.App.Localization;
using Nexora.Core.Configuration;
using Nexora.Core.Parsing;

namespace Nexora.App.ViewModels;

public sealed partial class DashboardViewModel
{
    public ObservableCollection<SubscriptionCardViewModel> SubscriptionCards {get;} = new();
    public bool HasSubscriptionCards => SubscriptionCards.Count>0;
    private void RefreshSubscriptionCards()
    {
        SubscriptionCards.Clear();
        var sources=_settingsCoordinator.Current.Subscriptions.Where(s=>s.Kind==SubscriptionKind.Url && s.IsEnabled);
        string? scope=SelectedSourceId ?? SelectedServer?.SourceId;
        if(scope!=null)sources=sources.Where(s=>s.Id==scope);
        foreach(var source in sources)
        {
            var rows=_allRows.Where(r=>r.SourceId==source.Id).ToArray();
            var info=source.Info ?? SubscriptionInfoParser.Parse(rows.Select(r=>r.Server.Name));
            // A subscription card remains useful when its provider omits usage metadata.
            SubscriptionCards.Add(new(source,info,rows.Count(r=>r.IsLocation)));
        }
        OnPropertyChanged(nameof(HasSubscriptionCards));
    }
    private async Task PingCurrentServersAsync()
    {
        if(IsRefreshing)return;
        if(_allRows.Count==0)await ShowSavedConfigsAsync();
        var rows=_allRows.Where(r=>r.IsLocation && (SelectedSourceId==null || r.SourceId==SelectedSourceId)).ToArray();
        if(rows.Length==0){ErrorMessage=Strings.Get("Error.LoadFirst");return;}
        _refreshCts?.Cancel();_refreshCts?.Dispose();_refreshCts=new CancellationTokenSource();
        IsRefreshing=true;IsBusy=true;ErrorMessage=null;
        foreach(var row in rows){row.MarkUntested();row.IsPinging=true;_healthByServerId.Remove(row.Server.Id);}
        BusyMessage=Strings.Format("Servers.TestingCount",rows.Length);
        try
        {
            var token = _refreshCts.Token;
            void ApplyResult(Nexora.Core.Models.ServerHealth result)
            {
                if (token.IsCancellationRequested || !IsRefreshing) return;
                _healthByServerId[result.ServerId]=result;
                foreach(var row in rows.Where(r=>r.Server.Id==result.ServerId)) { row.ApplyHealth(result); row.IsPinging=false; }
            }
            var progress = new Progress<Nexora.Core.Models.ServerHealth>(ApplyResult);
            foreach(var result in await _health.CheckManyAsync(rows.Select(r=>r.Server),16,token,progress)) ApplyResult(result);
            LastRefreshText=Strings.Format("Servers.LastPing",DateTime.Now.ToString("HH:mm:ss"));
            ApplyFilter();
        }
        catch(OperationCanceledException){}
        catch(Exception ex){_logger.Log(Nexora.Core.Abstractions.LogLevel.Warning,"Latency test failed.",ex);ErrorMessage=Strings.Get("Ping.Failed");}
        finally{foreach(var row in rows)row.IsPinging=false;IsRefreshing=false;IsBusy=false;BusyMessage="";}
    }
}
