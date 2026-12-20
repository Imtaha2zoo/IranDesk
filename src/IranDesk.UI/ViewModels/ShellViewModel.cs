using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IranDesk.Core;
using IranDesk.Core.Services;
using IranDesk.Core.Abstractions;

using IranDesk.Core.Exceptions;
using IranDesk.Core.Models;
using IranDesk.UI.Resources;

namespace IranDesk.UI.ViewModels;

/// <summary>پوستهٔ اصلی: فهرست گفت‌وگوها، وضعیت اتصال و حساب کاربر.</summary>
public partial class ShellViewModel : ObservableObject
{
    private readonly MessengerClient _client;

    public ShellViewModel(MessengerClient client, Account? account)
    {
        _client = client;
        Account = account;
        _client.ConnectionChanged += (_, state) =>
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                State = state;
                OnPropertyChanged(nameof(StateText));
                OnPropertyChanged(nameof(CanCompose));
            });
        };
        Conversations.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasNoConversations));
    }

    public Account? Account { get; }
    public string AdapterDisplayName => _client.Adapter.DisplayName;
    public AdapterCapabilities Capabilities => _client.Adapter.Capabilities;

    public ObservableCollection<ConversationItemViewModel> Conversations { get; } = [];
    public ObservableCollection<MessageItemViewModel> Messages { get; } = [];

    [ObservableProperty] private ConnectionState _state = ConnectionState.Disconnected;
    [ObservableProperty] private string _searchQuery = "";
    [ObservableProperty] private ConversationItemViewModel? _selectedConversation;
    [ObservableProperty] private string _draftMessage = "";

    public string StateText => State switch
    {
        ConnectionState.Connected => PersianText.ConnectedState,
        ConnectionState.Connecting => PersianText.ConnectingState,
        ConnectionState.Authenticated => PersianText.ConnectedState,
        ConnectionState.Authenticating => PersianText.AuthenticatingState,
        ConnectionState.Reconnecting => PersianText.ReconnectingState,
        _ => PersianText.DisconnectedState
    };

    public string AccountTitle => string.IsNullOrWhiteSpace(Account?.DisplayName) ? PersianText.SoroushAdapterName : Account.DisplayName;

    public bool HasNoConversations => Conversations.Count == 0;

    /// <summary>نوشتن پیام فقط وقتی گفت‌وگویی انتخاب شده و نشست معتبر است.</summary>
    public bool CanCompose => SelectedConversation is not null && State is ConnectionState.Authenticated or ConnectionState.Connected;

    partial void OnSearchQueryChanged(string value)
    {
        RefreshConversationFilter();
    }

    private IEnumerable<ConversationItemViewModel> _allConversations = [];

    private void RefreshConversationFilter()
    {
        Conversations.Clear();
        var query = SearchQuery?.Trim() ?? "";
        foreach (var item in _allConversations)
        {
            if (query.Length == 0 ||
                item.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.Preview.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                Conversations.Add(item);
            }
        }
    }

    public void SetConversations(IEnumerable<Conversation> conversations)
    {
        _allConversations = conversations
            .Select(c => new ConversationItemViewModel { Conversation = c })
            .OrderByDescending(c => c.Conversation.LastActivityAt ?? DateTimeOffset.MinValue)
            .ToList();
        RefreshConversationFilter();
    }

    /// <summary>
    /// بارگذاری گفت‌وگوها. در این نسخه (پیش از تکمیل لایهٔ messages.*) خطای شفاف ProtocolNotReady
    /// به UI برمی‌گردد و لیست خالی با پیام صادقانه نمایش داده می‌شود — بدون دادهٔ ساختگی.
    /// </summary>
    public async Task LoadConversationsAsync(CancellationToken ct = default)
    {
        try
        {
            var conversations = await _client.GetConversationsAsync(ct);
            SetConversations(conversations);
        }
        catch (ProtocolNotReadyException)
        {
            SetConversations([]);
            throw;
        }
    }

    public event Action<Exception>? LoadFailed;

    [RelayCommand]
    private async Task SendMessageAsync(CancellationToken ct)
    {
        if (SelectedConversation is null || string.IsNullOrWhiteSpace(DraftMessage)) return;
        var text = DraftMessage;
        DraftMessage = "";
        try
        {
            await _client.SendTextAsync(SelectedConversation.Conversation.Id, text, ct);
        }
        catch (ProtocolNotReadyException)
        {
            DraftMessage = text; // متن کاربر از بین نرود
            throw;
        }
    }

    [RelayCommand]
    private async Task LogoutAsync(CancellationToken ct)
    {
        await _client.LogoutAsync(ct);
        LoggedOut?.Invoke();
    }

    public event Action? LoggedOut;
}
