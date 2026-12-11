using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nexora.App.Localization;
using Nexora.Core.Configuration;
using Nexora.Core.Parsing;
using Nexora.Core.Models;

namespace Nexora.App.ViewModels;

public sealed partial class DashboardViewModel
{
    private void AdoptConnectedLatency(ConnectionSnapshot snapshot)
    {
        if (snapshot.State != ConnectionState.Connected || snapshot.Server is not { } server ||
            !snapshot.TrafficVerified || snapshot.Latency is not { } latency ||
            snapshot.TrafficCheckedAtUtc is not { } checkedAt) return;
        if (_healthByServerId.TryGetValue(server.Id, out var previous) && previous.LastCheckedUtc >= checkedAt) return;
        var health = new ServerHealth { ServerId = server.Id, Latency = latency, TrafficVerified = true,
            LastCheckedUtc = checkedAt, LastSuccessUtc = checkedAt,
            Status = latency.TotalMilliseconds > 2500 ? ServerHealthStatus.Degraded :
                latency.TotalMilliseconds > 800 ? ServerHealthStatus.Warning : ServerHealthStatus.Healthy };
        _healthByServerId[server.Id] = health;
        foreach (var row in _allRows.Where(r => r.Server.Id == server.Id && !r.IsPinging)) row.ApplyHealth(health);
    }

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
            if (SubscriptionInfoParser.DecodeProfileTitle(info.AccountName) == null)
                info = info with { AccountName = SubscriptionInfoParser.Parse(rows.Select(r=>r.Server.Name)).AccountName };
            // A subscription card remains useful when its provider omits usage metadata.
            SubscriptionCards.Add(new(source,info,rows.Count(r=>r.IsLocation)));
        }
        OnPropertyChanged(nameof(HasSubscriptionCards));
    }
    private readonly System.Collections.Generic.HashSet<string> _pingSelection = new(StringComparer.Ordinal);
    public string PingButtonText => _pingSelection.Count > 0 ? Strings.Format("Ping.Selected", _pingSelection.Count) : Strings.Get("Servers.Ping");
    public void SetPingSelection(System.Collections.Generic.IEnumerable<ServerRowViewModel> rows)
    {
        _pingSelection.Clear();
        foreach (var row in rows.Where(r => r.IsLocation)) _pingSelection.Add(row.Server.Id);
        OnPropertyChanged(nameof(PingButtonText));
    }
    public CommunityToolkit.Mvvm.Input.IRelayCommand CancelPingCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(() => _refreshCts?.Cancel());
    public CommunityToolkit.Mvvm.Input.IAsyncRelayCommand<string?> UpdateOneSubscriptionCommand =>
        new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<string>(id => LoadServersAsync(false, false, id));

    private async Task PingCurrentServersAsync()
    {
        if (IsRefreshing || IsUpdatingSubscriptions) return;
        if (_allRows.Count == 0) await ShowSavedConfigsAsync();
        // Snapshot visible/grouped order before results start moving rows.
        var rows = ServerView.Cast<ServerRowViewModel>().Where(r => r.IsLocation &&
            (_pingSelection.Count == 0 || _pingSelection.Contains(r.Server.Id))).ToArray();
        if (rows.Length == 0) { ErrorMessage = Strings.Get("Error.LoadFirst"); return; }
        await RunPingRowsAsync(rows);
    }

    private async Task RunPingRowsAsync(ServerRowViewModel[] rows)
    {
        if (_disposed || IsRefreshing || IsUpdatingSubscriptions || !await _subscriptionLoadGate.WaitAsync(0)) return;
        _refreshCts?.Dispose(); _refreshCts = new CancellationTokenSource();
        var token = _refreshCts.Token;
        IsRefreshing = true; IsBusy = true; ErrorMessage = null;
        int completed = 0;
        BusyMessage = Strings.Format("Ping.Progress", 0, rows.Length);
        try
        {
            foreach (var row in rows) row.IsPinging = true;
            foreach (var row in rows)
            {
                token.ThrowIfCancellationRequested();
                row.IsPinging = true;
                ServerHealth result;
                try
                {
                    using var probe = CancellationTokenSource.CreateLinkedTokenSource(token);
                    probe.CancelAfter(TimeSpan.FromSeconds(30));
                    result = await _health.CheckAsync(row.Server, probe.Token).WaitAsync(probe.Token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    _logger.Log(Nexora.Core.Abstractions.LogLevel.Debug, "A server probe failed; continuing the test queue.", ex);
                    result = new ServerHealth { ServerId = row.Server.Id, Status = ServerHealthStatus.Offline,
                        PacketLoss = 1, LastCheckedUtc = DateTimeOffset.UtcNow, FailureReason = ex.GetType().Name };
                }
                token.ThrowIfCancellationRequested();
                _healthByServerId[result.ServerId] = result;
                row.ApplyHealth(result); row.IsPinging = false;
                BusyMessage = Strings.Format("Ping.Progress", ++completed, rows.Length);
                ApplyFilter();
            }
            LastRefreshText = Strings.Format("Servers.LastPing", DateTime.Now.ToString("HH:mm:ss"));
        }
        catch (OperationCanceledException) { LastRefreshText = Strings.Format("Ping.Canceled", completed, rows.Length); }
        catch (Exception ex) { _logger.Log(Nexora.Core.Abstractions.LogLevel.Warning, "Latency test failed.", ex); ErrorMessage = Strings.Get("Ping.Failed"); }
        finally
        {
            foreach (var row in rows) row.IsPinging = false;
            IsRefreshing = false; IsBusy = false; BusyMessage = "";
            _subscriptionLoadGate.Release();
        }
    }
}
