namespace DeptChat.Mobile.Views;

/// <summary>Admins and managers: information lines and the announcement for the departments screen.</summary>
public partial class InfoManagePage : ContentPage
{
    public InfoManagePage(ViewModels.InfoManageViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is ViewModels.InfoManageViewModel vm) await vm.OnAppearingAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (BindingContext is ViewModels.InfoManageViewModel vm) vm.OnDisappearing();
    }
}
