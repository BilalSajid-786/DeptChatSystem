using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DeptChat.Mobile.Services;
using DeptChat.Shared.DTOs;

namespace DeptChat.Mobile.ViewModels;

/// <summary>One information line on the manage screen.</summary>
public partial class InfoLineItem : ObservableObject
{
    public Guid Id { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(StatusColor), nameof(ToggleText))]
    private bool _isActive;

    [ObservableProperty]
    private string _text = string.Empty;

    public DateTime ChangedAt { get; set; }
    public string ChangedText => ChangedAt.ToLocalTime().ToString("MMM dd, yyyy HH:mm");
    public string StatusText => IsActive ? "ACTIVE" : "INACTIVE";
    public Color StatusColor => IsActive ? Color.FromArgb("#008069") : Color.FromArgb("#B91C1C");
    public string ToggleText => IsActive ? "Turn off" : "Turn on";
}

/// <summary>
/// Admins and managers: information lines (bullets) and the announcement (moving bar) shown on the
/// departments screen for the whole company. Customers only see the active ones.
/// </summary>
public partial class InfoManageViewModel : ObservableObject
{
    private readonly ChatApiService? _apiService;
    private readonly SignalRService? _signalRService;
    private bool _listening;

    public ObservableCollection<InfoLineItem> Items { get; } = new();

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isLoading = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    private string _loadError = string.Empty;

    public bool HasLoadError => !string.IsNullOrEmpty(LoadError);

    [ObservableProperty]
    private string _announcementText = string.Empty;

    [ObservableProperty]
    private bool _announcementActive = true;

    [ObservableProperty]
    private bool _hasAnnouncement;

    [ObservableProperty]
    private string _announcementStatus = string.Empty;

    [ObservableProperty]
    private string _newText = string.Empty;

    [ObservableProperty]
    private bool _newActive = true;

    [ObservableProperty]
    private bool _hasNoItems;

    public InfoManageViewModel(ChatApiService apiService, SignalRService signalRService)
    {
        _apiService = apiService;
        _signalRService = signalRService;
    }

    public InfoManageViewModel() { }

    /// <summary>Page appeared: load and follow changes made by other admins/managers.</summary>
    public async Task OnAppearingAsync()
    {
        if (_signalRService != null && !_listening)
        {
            _signalRService.OnCompanyInfoChanged += OnCompanyInfoChanged;
            _listening = true;
        }
        await LoadAsync(resetAnnouncementForm: true);
    }

    public void OnDisappearing()
    {
        if (_signalRService != null && _listening)
        {
            _signalRService.OnCompanyInfoChanged -= OnCompanyInfoChanged;
            _listening = false;
        }
    }

    // Another admin or manager changed something: refresh the list, keep what is being typed.
    private void OnCompanyInfoChanged() => MainThread.BeginInvokeOnMainThread(async () => await LoadAsync(resetAnnouncementForm: false));

    [RelayCommand]
    private Task ReloadAsync() => LoadAsync(resetAnnouncementForm: true);

    private async Task LoadAsync(bool resetAnnouncementForm)
    {
        if (_apiService == null) return;
        var info = await _apiService.GetCompanyInfoAsync(forManage: true);
        IsLoading = false;
        if (info == null)
        {
            if (Items.Count == 0 && !HasAnnouncement) LoadError = "Couldn't load the information. Check your connection and try again.";
            return;
        }
        LoadError = string.Empty;

        Items.Clear();
        foreach (var i in info.Items ?? new())
        {
            Items.Add(new InfoLineItem { Id = i.Id, Text = i.Text, IsActive = i.IsActive, ChangedAt = i.UpdatedAt ?? i.CreatedAt });
        }
        HasNoItems = Items.Count == 0;

        HasAnnouncement = info.Announcement != null;
        AnnouncementStatus = info.Announcement == null ? string.Empty : info.Announcement.IsActive ? "ON: shown as a moving bar" : "OFF: not shown";
        if (resetAnnouncementForm)
        {
            AnnouncementText = info.Announcement?.Text ?? string.Empty;
            AnnouncementActive = info.Announcement?.IsActive ?? true;
        }
    }

    private static Task ShowAsync(string title, string message)
        => Application.Current?.MainPage?.DisplayAlertAsync(title, message, "OK") ?? Task.CompletedTask;

    private static Task<bool> ConfirmAsync(string title, string message, string accept)
        => Application.Current?.MainPage?.DisplayAlertAsync(title, message, accept, "Cancel") ?? Task.FromResult(false);

    [RelayCommand]
    private async Task SaveAnnouncementAsync()
    {
        if (_apiService == null || IsBusy) return;
        var text = AnnouncementText?.Trim() ?? string.Empty;
        if (text.Length == 0) { await ShowAsync("Announcement", "Please type the announcement."); return; }
        IsBusy = true;
        try
        {
            var (ok, error) = await _apiService.SaveAnnouncementAsync(text, AnnouncementActive);
            if (!ok) { await ShowAsync("Announcement", error ?? "Please try again."); return; }
            await LoadAsync(resetAnnouncementForm: true);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task DeleteAnnouncementAsync()
    {
        if (_apiService == null || IsBusy) return;
        if (!await ConfirmAsync("Delete the announcement?", "The moving bar disappears for everyone. This can't be undone.", "Delete")) return;
        IsBusy = true;
        try
        {
            var (ok, error) = await _apiService.DeleteAnnouncementAsync();
            if (!ok) { await ShowAsync("Announcement", error ?? "Please try again."); return; }
            await LoadAsync(resetAnnouncementForm: true);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task AddItemAsync()
    {
        if (_apiService == null || IsBusy) return;
        var text = NewText?.Trim() ?? string.Empty;
        if (text.Length == 0) { await ShowAsync("Information", "Please type the information."); return; }
        IsBusy = true;
        try
        {
            var (ok, error) = await _apiService.SaveInfoItemAsync(null, text, NewActive);
            if (!ok) { await ShowAsync("Information", error ?? "Please try again."); return; }
            NewText = string.Empty;
            NewActive = true;
            await LoadAsync(resetAnnouncementForm: false);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task EditItemAsync(InfoLineItem? item)
    {
        if (_apiService == null || item == null || IsBusy) return;
        var page = Application.Current?.MainPage;
        if (page == null) return;
        var text = await page.DisplayPromptAsync("Edit information", "Change the text:", "Save", "Cancel",
            maxLength: 500, keyboard: Keyboard.Text, initialValue: item.Text);
        if (text == null) return;
        text = text.Trim();
        if (text.Length == 0) { await ShowAsync("Information", "Please type the information."); return; }
        IsBusy = true;
        try
        {
            var (ok, error) = await _apiService.SaveInfoItemAsync(item.Id, text, item.IsActive);
            if (!ok) { await ShowAsync("Information", error ?? "Please try again."); return; }
            await LoadAsync(resetAnnouncementForm: false);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task ToggleItemAsync(InfoLineItem? item)
    {
        if (_apiService == null || item == null || IsBusy) return;
        IsBusy = true;
        try
        {
            var (ok, error) = await _apiService.SaveInfoItemAsync(item.Id, item.Text, !item.IsActive);
            if (!ok) { await ShowAsync("Information", error ?? "Please try again."); return; }
            item.IsActive = !item.IsActive;
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task DeleteItemAsync(InfoLineItem? item)
    {
        if (_apiService == null || item == null || IsBusy) return;
        if (!await ConfirmAsync("Delete this information?", "It disappears from the departments screen for everyone. This can't be undone.", "Delete")) return;
        IsBusy = true;
        try
        {
            var (ok, error) = await _apiService.DeleteInfoItemAsync(item.Id);
            if (!ok) { await ShowAsync("Information", error ?? "Please try again."); return; }
            Items.Remove(item);
            HasNoItems = Items.Count == 0;
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task BackAsync() => await Shell.Current.GoToAsync("..");
}
