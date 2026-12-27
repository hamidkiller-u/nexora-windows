using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nexora.App.Localization;
using Nexora.Core.Configuration;
using Nexora.Core.Parsing;
using Nexora.Core.Models;
using Nexora.Infrastructure.Network;
using Nexora.Infrastructure.Storage;

namespace Nexora.App.ViewModels;

public sealed partial class DashboardViewModel
{
    public Func<bool>? ConfirmOpenVpnModeChange { get; set; }
    public async Task<bool> PrepareConnectionModeAsync(VpnServer server)
    {
        if (server.Protocol != VpnProtocol.OpenVPN || _settingsCoordinator.Current.Mode == TunnelMode.Tun) return true;
        bool accepted;
        if (ConfirmOpenVpnModeChange != null) accepted = ConfirmOpenVpnModeChange();
        else
        {
            var question = new Nexora.App.Views.ConfirmWindow("OpenVpn.ModeTitle", "OpenVpn.ModeBody", "OpenVpn.Yes", "OpenVpn.No") { Owner = OwnerWindow() };
            question.ShowDialog(); accepted = question.Confirmed;
        }
        if (!accepted) return false;
        _settings = await _settingsCoordinator.UpdateAsync(current => current with { Mode = TunnelMode.Tun });
        Settings.Adopt(_settings);
        _connection.UpdateSettings(_settings);
        ApplyButtonAppearance(_settings);
        return true;
    }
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
        health = health with { ConfigurationHash = Nexora.Infrastructure.Storage.PingCache.ConfigurationHash(server) };
        _healthByServerId[server.Id] = health;
        _ = Nexora.Infrastructure.Storage.PingCache.SaveAsync(_healthByServerId.Values.ToArray(), _logger);
        foreach (var row in _allRows.Where(r => r.Server.Id == server.Id && !r.IsPinging)) row.ApplyHealth(health);
    }

    public ObservableCollection<SubscriptionCardViewModel> SubscriptionCards {get;} = new();
    public bool HasSubscriptionCards => SubscriptionCards.Count>0;
    private void RefreshSubscriptionCards()
    {
        SubscriptionCards.Clear();
        var sources=_settingsCoordinator.Current.Subscriptions.Where(s=>s.Kind==SubscriptionKind.Url && s.IsEnabled);
        sources = sources.Where(s => s.Id == SelectedSourceId);
        foreach(var source in sources)
        {
            var rows=_allRows.Where(r=>r.SourceId==source.Id).ToArray();
            var info=source.Info ?? SubscriptionInfoParser.Parse(rows.Select(r=>r.Server.Name));
            // A subscription card remains useful when its provider omits usage metadata.
            SubscriptionCards.Add(new(source,info,rows.Count(r=>r.IsLocation),rows,SourceTag(source with { Info = info })));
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
        new CommunityToolkit.Mvvm.Input.AsyncRelayCommand<string>(id => id == null ? Task.CompletedTask : LoadServersAsync(id));

    private async Task PingCurrentServersAsync()
    {
        if (IsUpdatingSubscriptions) return;
        if (_allRows.Count == 0) await ShowSavedConfigsAsync();
        // Snapshot visible/grouped order before results start moving rows.
        var rows = ServerView.Cast<ServerRowViewModel>().Where(r => r.IsLocation &&
            (_pingSelection.Count == 0 || _pingSelection.Contains(r.Server.Id))).ToArray();
        if (rows.Length == 0) { ErrorMessage = Strings.Get("Error.LoadFirst"); return; }
        var source = _pingSelection.Count == 0 ? EditionSources.FirstOrDefault(s =>
            s.Id == SelectedSourceId && s.Kind == SubscriptionKind.Url) : null;
        var started = DateTimeOffset.UtcNow;
        bool joinedInProgress = IsRefreshing;
        await RunPingRowsAsync(rows);
        if (!joinedInProgress && source != null && !IsRefreshing &&
            rows.All(row => _healthByServerId.TryGetValue(row.Server.Id, out var health) &&
                health.LastCheckedUtc >= started && PingCache.Matches(health, row.Server)))
            await OfferRefreshAfterWeakPingsAsync(source, rows);
    }

    private async Task OfferRefreshAfterWeakPingsAsync(SubscriptionSource source, ServerRowViewModel[] rows)
    {
        if (_disposed || SelectedSourceId != source.Id ||
            _allRows.Count(r => r.SourceId == source.Id && r.IsLocation) != rows.Length) return;
        var now = DateTimeOffset.UtcNow;
        int available = rows.Count(row => row.IsReachable && row.LatencyMilliseconds.HasValue);
        bool weak = available == 0 || available * 4 <= rows.Length;
        var current = _settingsCoordinator.Current.Subscriptions.FirstOrDefault(s => s.Id == source.Id);
        if (current == null || !current.IsEnabled || current.IsInactiveAt(now) ||
            current.Value != source.Value || current.LastUpdatedUtc != source.LastUpdatedUtc) return;
        if ((!weak && current.WeakPingSinceUtc == null) || (weak && current.WeakPingPrompted)) return;

        var owner = OwnerWindow();
        bool prompt = false;
        await _settingsCoordinator.UpdateAsync(settings =>
        {
            var next = settings.Subscriptions.Select(s =>
            {
                if (s != current) return s;
                if (!weak) return s with { WeakPingSinceUtc = null, WeakPingPrompted = false };
                prompt = owner is { IsVisible: true } && s.WeakPingSinceUtc is { } first && now - first >= TimeSpan.FromDays(1);
                return s with { WeakPingSinceUtc = s.WeakPingSinceUtc ?? now, WeakPingPrompted = prompt };
            }).ToArray();
            return next.SequenceEqual(settings.Subscriptions) ? settings : settings with { Subscriptions = next };
        });
        if (!prompt || _disposed || owner is not { IsVisible: true }) return;
        var dialog = new Nexora.App.Views.ConfirmWindow("Subs.WeakPingTitle", "Subs.WeakPingBody",
            "Subs.WeakPingYes", "Subs.WeakPingNo", allowDoNotAskAgain: false) { Owner = owner };
        dialog.ShowDialog();
        if (dialog.Confirmed) await LoadServersAsync(source.Id);
    }

    private readonly System.Collections.Generic.Queue<ServerRowViewModel> _pendingPings = new();
    private readonly System.Collections.Generic.HashSet<string> _queuedPingIds = new(StringComparer.Ordinal);
    private Task _pingRunTask = Task.CompletedTask;
    private TaskCompletionSource _pingEnqueued = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _pingTotal, _pingCompleted;
    private Task RunPingRowsAsync(ServerRowViewModel[] rows)
    {
        if (_disposed || IsUpdatingSubscriptions) return Task.CompletedTask;
        if (IsRefreshing)
        {
            if (_refreshCts?.IsCancellationRequested == true) return _pingRunTask;
            EnqueuePings(rows);
            return _pingRunTask;
        }
        if (!_subscriptionLoadGate.Wait(0)) return Task.CompletedTask;
        _queuedPingIds.Clear(); _pendingPings.Clear(); _pingTotal = _pingCompleted = 0;
        _refreshCts?.Dispose(); _refreshCts = new CancellationTokenSource();
        IsRefreshing = true; IsBusy = true; ErrorMessage = null;
        EnqueuePings(rows);
        return _pingRunTask = ProcessPingQueueAsync(_refreshCts.Token);
    }
    private void EnqueuePings(ServerRowViewModel[] rows)
    {
        foreach (var row in rows.Where(r => r.IsLocation))
            if (_queuedPingIds.Add(row.Server.Id))
            { _pendingPings.Enqueue(row); row.IsPinging = true; _pingTotal++; }
        BusyMessage = Strings.Format("Ping.Progress", _pingCompleted, _pingTotal);
        _pingEnqueued.TrySetResult();
    }
    private async Task ProcessPingQueueAsync(CancellationToken token)
    {
        var active = new Dictionary<Task<ServerHealth>, ServerRowViewModel>();
        try
        {
            while (_pendingPings.Count > 0 || active.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                while (active.Count < Nexora.Infrastructure.Network.HttpPingHealthChecker.MaxConcurrency &&
                    _pendingPings.TryDequeue(out var next))
                    active.Add(ProbeRowAsync(next, token), next);
                _pingEnqueued = new(TaskCreationOptions.RunContinuationsAsynchronously);
                await Task.WhenAny(Task.WhenAny(active.Keys), _pingEnqueued.Task).WaitAsync(token);
                // Publish every completed response without waiting for a slow peer.
                foreach (var completed in active.Keys.Where(t => t.IsCompleted).ToArray())
                {
                    var row = active[completed];
                    active.Remove(completed);
                    var result = await completed;
                    token.ThrowIfCancellationRequested();
                    result = result with { ConfigurationHash = Nexora.Infrastructure.Storage.PingCache.ConfigurationHash(row.Server) };
                    if (_healthByServerId.TryGetValue(row.Server.Id, out var newer) &&
                        newer.LastCheckedUtc > result.LastCheckedUtc &&
                        Nexora.Infrastructure.Storage.PingCache.Matches(newer, row.Server))
                        result = newer;
                    _healthByServerId[row.Server.Id] = result;
                    row.ApplyHealth(result); row.IsPinging = false;
                    _pingCompleted++;
                }
                BusyMessage = Strings.Format("Ping.Progress", _pingCompleted, _pingTotal);
                ApplyFilter(updateSummary: false);
            }
            ShowQuickServers();
            LastRefreshText = Strings.Format("Servers.LastPing", DateTime.Now.ToString("HH:mm"));
        }
        catch (OperationCanceledException) { LastRefreshText = Strings.Format("Ping.Canceled", _pingCompleted, _pingTotal); }
        catch (Exception ex) { _logger.Log(Nexora.Core.Abstractions.LogLevel.Warning, "Latency test failed.", ex); ErrorMessage = Strings.Get("Ping.Failed"); }
        finally
        {
            // ProbeRowAsync bounds even a checker that ignores cancellation. No
            // abandoned result may write into a later run or a refreshed list.
            try { await Task.WhenAll(active.Keys); } catch (OperationCanceledException) { }
            foreach (var row in _allRows.Where(r => _queuedPingIds.Contains(r.Server.Id))) row.IsPinging = false;
            _pendingPings.Clear(); _queuedPingIds.Clear();
            var snapshot = _healthByServerId.Values.ToArray();
            IsRefreshing = false; IsBusy = false; BusyMessage = "";
            _subscriptionLoadGate.Release();
            await Nexora.Infrastructure.Storage.PingCache.SaveAsync(snapshot, _logger);
        }
    }
    private async Task<ServerHealth> ProbeRowAsync(ServerRowViewModel row, CancellationToken token)
    {
        try
        {
            using var probe = CancellationTokenSource.CreateLinkedTokenSource(token);
            probe.CancelAfter(Nexora.Infrastructure.Network.HttpPingHealthChecker.ProbeTimeout + TimeSpan.FromSeconds(3));
            return await _connection.CheckConnectedLatencyAsync(row.Server, probe.Token).WaitAsync(probe.Token)
                ?? await _health.CheckAsync(row.Server, probe.Token).WaitAsync(probe.Token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.Log(Nexora.Core.Abstractions.LogLevel.Debug, "A server probe failed; continuing parallel tests.", ex);
            return new ServerHealth { ServerId = row.Server.Id, Status = ServerHealthStatus.Offline,
                PacketLoss = 1, LastCheckedUtc = DateTimeOffset.UtcNow, FailureReason = ex.GetType().Name };
        }
    }
    internal static string DescribeSubscriptionAccount(SubscriptionAccountStatus status) => Strings.Get(status switch
    {
        SubscriptionAccountStatus.UserMissing => "Subs.RefreshUserMissing",
        SubscriptionAccountStatus.Expired => "Subs.RefreshExpired",
        SubscriptionAccountStatus.QuotaExhausted => "Subs.RefreshQuota",
        _ => "Subs.RefreshUnreadable"
    });

    private static string DescribeSubscriptionFailure(SubscriptionServerProvider.RefreshFailure failure)
    {
        if (failure.Account != SubscriptionAccountStatus.ActiveOrUnknown) return DescribeSubscriptionAccount(failure.Account);
        return failure.Reason switch
        {
            SubscriptionServerProvider.FailureReason.Http => Strings.Format("Subs.RefreshHttp", failure.HttpStatus ?? 0),
            SubscriptionServerProvider.FailureReason.InvalidAddress => Strings.Get("Subs.RefreshInvalidAddress"),
            SubscriptionServerProvider.FailureReason.Network => Strings.Get("Subs.RefreshNetwork"),
            SubscriptionServerProvider.FailureReason.Timeout => Strings.Get("Subs.RefreshTimeout"),
            SubscriptionServerProvider.FailureReason.WebPage => Strings.Get("Subs.RefreshWebPage"),
            SubscriptionServerProvider.FailureReason.Empty => Strings.Get("Subs.RefreshEmpty"),
            _ => Strings.Get("Subs.RefreshUnreadable")
        };
    }

    private string SubscriptionFailures(IEnumerable<(string Id, string Reason)> issues) =>
        string.Join(Environment.NewLine, issues.Select(issue =>
        {
            var source = _settingsCoordinator.Current.Subscriptions.FirstOrDefault(s => s.Id == issue.Id);
            return Strings.Format("Subs.RefreshReason", source == null ? Strings.Get("Subs.DefaultName") : SourceTag(source), issue.Reason);
        }));

}
