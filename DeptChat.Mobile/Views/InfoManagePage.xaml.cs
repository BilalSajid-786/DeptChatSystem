namespace DeptChat.Mobile.Views;

/// <summary>Admins and managers: information lines and the announcement for the departments screen.</summary>
public partial class InfoManagePage : ContentPage
{
    // Keeps the text boxes above the keyboard on phones that don't shrink the screen (e.g. Infinix).
    private readonly Services.KeyboardAvoider _keyboard;

    public InfoManagePage(ViewModels.InfoManageViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
        _keyboard = new Services.KeyboardAvoider(this, PageRoot);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _keyboard.Attach();
        if (BindingContext is ViewModels.InfoManageViewModel vm) await vm.OnAppearingAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _keyboard.Detach();
        if (BindingContext is ViewModels.InfoManageViewModel vm) vm.OnDisappearing();
    }
}
