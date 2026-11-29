using DeptChat.Mobile.Services;

namespace DeptChat.Mobile.Views;

public partial class DepartmentsPage : ContentPage
{
    // Set when we return to a list that is already on screen: the reload then waits
    // until the back animation has finished (OnNavigatedTo), so it no longer stalls it.
    private bool _reloadAfterNavigation;

    // Keeps the pop-up text fields (add user, profile, password reset, ...) above the keyboard
    // on phones that don't shrink the screen (e.g. Infinix).
    private KeyboardAvoider? _keyboard;

    public DepartmentsPage(ViewModels.DepartmentsViewModel vm)
    {
        InitializeComponent();
        _keyboard = new KeyboardAvoider(this, PageRoot);
        BindingContext = vm;
    }

    public DepartmentsPage()
    {
        InitializeComponent();
        _keyboard = new KeyboardAvoider(this, PageRoot);
        BindingContext = IPlatformApplication.Current?.Services.GetService<ViewModels.DepartmentsViewModel>()
            ?? new ViewModels.DepartmentsViewModel();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _keyboard?.Attach();
        PerfTrace.LeaveStep("Departments appearing");
        _ = App.CheckAndEnforceUpdateAsync();

        if (BindingContext is ViewModels.DepartmentsViewModel vm)
        {
            vm.IsPageVisible = true;
            AttachTicker(vm);
            Console.WriteLine($"DEBUG_PAGE: OnAppearing vm found. Initial vm.IsAdmin={vm.IsAdmin}");
            vm.RefreshUserInfo();
            vm.CheckPendingShare();

            // A tapped message notification opens its chat once this screen is up (after login).
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(300), () => _ = NotificationNavigation.OpenPendingAsync());
            Console.WriteLine($"DEBUG_PAGE: OnAppearing after Refresh. vm.IsAdmin={vm.IsAdmin}");

            if (vm.HasListForCurrentUser)
            {
                // Returning (e.g. Back from a department): this user's list is already showing.
                _reloadAfterNavigation = true;

                // Safety net in case OnNavigatedTo does not arrive.
                Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(700), ReloadAfterNavigation);
                return;
            }

            await vm.LoadDepartmentsAsync();
        }
        else
        {
            Console.WriteLine($"DEBUG_PAGE: OnAppearing BindingContext is {BindingContext?.GetType().FullName ?? "null"}");
        }
    }

    protected override void OnNavigatedTo(NavigatedToEventArgs args)
    {
        base.OnNavigatedTo(args);
        PerfTrace.LeaveStep("Departments navigated to (back animation done)");
        ReloadAfterNavigation();
    }

    private async void ReloadAfterNavigation()
    {
        if (!_reloadAfterNavigation) return;
        _reloadAfterNavigation = false;

        if (BindingContext is ViewModels.DepartmentsViewModel vm && vm.IsPageVisible)
        {
            PerfTrace.LeaveStep("Departments reload started");
            await vm.LoadDepartmentsAsync();
            PerfTrace.LeaveStep("Departments reload finished");
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _reloadAfterNavigation = false;
        DetachTicker();
        _keyboard?.Detach();
        if (BindingContext is ViewModels.DepartmentsViewModel vm)
        {
            // Pauses background reloads; OnAppearing reloads when the user comes back.
            vm.IsPageVisible = false;
        }
    }

    // ---- Announcement moving bar ----
    // Runs only while this screen is visible and the app is in the foreground (battery, cheap phones),
    // at about 30 frames per second, and restarts when the announcement changes.
    private const string TickerAnimationName = "AnnouncementTicker";
    private const double TickerPixelsPerSecond = 45;
    private ViewModels.DepartmentsViewModel? _tickerVm;
    private bool _tickerRunning;

    private void AttachTicker(ViewModels.DepartmentsViewModel vm)
    {
        if (_tickerVm == null)
        {
            _tickerVm = vm;
            vm.PropertyChanged += OnTickerVmPropertyChanged;
            App.AppSleeping += StopTicker;
            App.AppResumed += OnTickerAppResumed;
        }
        RestartTicker();
    }

    private void DetachTicker()
    {
        StopTicker();
        if (_tickerVm != null)
        {
            _tickerVm.PropertyChanged -= OnTickerVmPropertyChanged;
            _tickerVm = null;
            App.AppSleeping -= StopTicker;
            App.AppResumed -= OnTickerAppResumed;
        }
    }

    private void OnTickerVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ViewModels.DepartmentsViewModel.AnnouncementText) or nameof(ViewModels.DepartmentsViewModel.HasAnnouncement))
        {
            // Let the new text be measured first.
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(150), RestartTicker);
        }
    }

    private void OnTickerAppResumed() => MainThread.BeginInvokeOnMainThread(RestartTicker);

    private void RestartTicker()
    {
        StopTicker();
        if (_tickerVm is not { HasAnnouncement: true } || !App.IsInForeground) return;
        _tickerRunning = true;
        RunTickerLoop();
    }

    private void StopTicker()
    {
        _tickerRunning = false;
        MainThread.BeginInvokeOnMainThread(() => this.AbortAnimation(TickerAnimationName));
    }

    private void RunTickerLoop()
    {
        if (!_tickerRunning) return;
        var hostWidth = TickerHost.Width;
        var textWidth = TickerTrack.Width;
        if (hostWidth <= 0 || textWidth <= 0)
        {
            // Not laid out yet: try again shortly.
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(300), RunTickerLoop);
            return;
        }

        var distance = hostWidth + textWidth;
        var duration = (uint)Math.Clamp(distance / TickerPixelsPerSecond * 1000, 3000, 120000);
        var animation = new Animation(v => TickerTrack.TranslationX = v, hostWidth, -textWidth);
        animation.Commit(this, TickerAnimationName, rate: 33, length: duration, easing: Easing.Linear,
            finished: (_, cancelled) =>
            {
                if (!cancelled && _tickerRunning) RunTickerLoop();
            });
    }
}
