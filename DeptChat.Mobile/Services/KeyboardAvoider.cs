namespace DeptChat.Mobile.Services;

/// <summary>
/// Keeps text fields above the on-screen keyboard on phones where Android does not shrink the window
/// for the keyboard (Infinix XOS, Tecno HiOS, Xiaomi MIUI, newer Android with edge-to-edge): the page's
/// root gets a bottom margin as high as the keyboard, and the focused field is scrolled into view
/// (also when moving from one field to the next). Where Android already shrinks the window, the
/// measured keyboard height is 0 and nothing changes. Same idea as the chat screen's input bar.
/// Use: create once per page with the page's root view; call Attach() in OnAppearing, Detach() in OnDisappearing.
/// </summary>
public sealed class KeyboardAvoider
{
    private readonly ContentPage _page;
    private readonly View _root;
    private readonly Thickness _baseMargin;
    private readonly List<InputView> _inputs = new();
    private double _keyboardDp;
#if ANDROID
    private Platforms.Android.KeyboardHeightObserver? _observer;
#endif

    public KeyboardAvoider(ContentPage page, View root)
    {
        _page = page;
        _root = root;
        _baseMargin = root.Margin;
    }

    public void Attach()
    {
#if ANDROID
        Detach();
        if (Platform.CurrentActivity is Android.App.Activity activity)
        {
            _observer = new Platforms.Android.KeyboardHeightObserver(activity, OnKeyboardHeightChanged);
        }
        foreach (var input in _page.GetVisualTreeDescendants().OfType<InputView>())
        {
            input.Focused += OnInputFocused;
            _inputs.Add(input);
        }
#endif
    }

    public void Detach()
    {
#if ANDROID
        _observer?.Detach();
        _observer = null;
        foreach (var input in _inputs) input.Focused -= OnInputFocused;
        _inputs.Clear();
        _keyboardDp = 0;
        _root.Margin = _baseMargin;
#endif
    }

    private void OnKeyboardHeightChanged(double keyboardDp)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                _keyboardDp = keyboardDp;
                _root.Margin = new Thickness(_baseMargin.Left, _baseMargin.Top, _baseMargin.Right, _baseMargin.Bottom + keyboardDp);
                if (keyboardDp > 0)
                {
                    _page.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(120), BringFocusedIntoView);
                }
            }
            catch { }
        });
    }

    // Moving to another field while the keyboard is already open: scroll that field into view too.
    private void OnInputFocused(object? sender, FocusEventArgs e)
        => _page.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(300), BringFocusedIntoView);

    private async void BringFocusedIntoView()
    {
        try
        {
            var focused = _inputs.FirstOrDefault(i => i.IsFocused);
            if (focused == null) return;

            Element? parent = focused.Parent;
            while (parent != null && parent is not ScrollView) parent = parent.Parent;
            if (parent is ScrollView scroll)
            {
                await scroll.ScrollToAsync(focused, ScrollToPosition.MakeVisible, true);
            }
        }
        catch { }
    }
}
