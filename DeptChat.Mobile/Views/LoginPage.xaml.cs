using DeptChat.Mobile.Services;
using DeptChat.Mobile.ViewModels;

namespace DeptChat.Mobile.Views;

public partial class LoginPage : ContentPage
{
    // Keeps the fields above the keyboard on phones that don't shrink the screen (e.g. Infinix).
    private KeyboardAvoider? _keyboard;

    public LoginPage(LoginViewModel vm)
    {
        InitializeComponent();
        _keyboard = new KeyboardAvoider(this, LoginScroll);
        BindingContext = vm;
    }

    public LoginPage()
    {
        InitializeComponent();
        _keyboard = new KeyboardAvoider(this, LoginScroll);
        BindingContext = new LoginViewModel();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _keyboard?.Attach();
        _ = App.CheckAndEnforceUpdateAsync();

        if (BindingContext is LoginViewModel vm)
        {
            await vm.CheckAutoLoginAsync();
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _keyboard?.Detach();
    }
}
