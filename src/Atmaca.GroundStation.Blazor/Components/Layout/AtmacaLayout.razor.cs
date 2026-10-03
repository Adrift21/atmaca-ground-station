using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Atmaca.GroundStation.Localization;
using Atmaca.GroundStation.Users;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Volo.Abp.AspNetCore.Components.Web.Theming.Layout;
using Volo.Abp.Users;
using Volo.Abp.UI.Navigation;

namespace Atmaca.GroundStation.Blazor.Components.Layout;

public partial class AtmacaLayout
{
    [Inject] private IMenuManager MenuManager { get; set; } = null!;
    [Inject] private PageLayout PageLayout { get; set; } = null!;
    [Inject] private ICurrentUser CurrentUser { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private IStringLocalizer<GroundStationResource> L { get; set; } = null!;
    [Inject] private ICurrentAccountAppService CurrentAccountAppService { get; set; } = null!;

    private bool MustChangePassword { get; set; }

    private ApplicationMenu? Menu { get; set; }

    private static readonly string AppVersion =
        typeof(AtmacaLayout).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion.Split('+')[0] ?? "0.1";

    // "admin" is ABP's role name for the Administrator (GroundStationRoles).
    private string? RoleName => CurrentUser.Roles.FirstOrDefault() is { } role ? L[$"Role:{role}"].Value : null;

    private string Initial => string.IsNullOrEmpty(CurrentUser.UserName)
        ? "?"
        : CurrentUser.UserName[..1].ToUpperInvariant();

    protected override async Task OnInitializedAsync()
    {
        PageLayout.PropertyChanged += OnPageLayoutChanged;
        PageLayout.BreadcrumbItems.CollectionChanged += OnBreadcrumbsChanged;
        Menu = await MenuManager.GetMainMenuAsync();
        if (CurrentUser.IsAuthenticated)
        {
            MustChangePassword = (await CurrentAccountAppService.GetAsync()).MustChangePassword;
        }
    }

    /// <summary>Items below a section header; nested groups (e.g. Settings) are flattened.</summary>
    private static IEnumerable<ApplicationMenuItem> Leaves(ApplicationMenuItem item)
    {
        return item.IsLeaf ? [item] : item.Items.SelectMany(Leaves);
    }

    /// <summary>ABP's account page (MVC) with the "Change password" tab.</summary>
    private void ChangePassword()
    {
        Navigation.NavigateTo("Account/Manage", forceLoad: true);
    }

    private void LogOut()
    {
        Navigation.NavigateTo("Account/Logout", forceLoad: true);
    }

    private void OnPageLayoutChanged(object? sender, PropertyChangedEventArgs e)
    {
        InvokeAsync(StateHasChanged);
    }

    private void OnBreadcrumbsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        InvokeAsync(StateHasChanged);
    }

    public void Dispose()
    {
        PageLayout.PropertyChanged -= OnPageLayoutChanged;
        PageLayout.BreadcrumbItems.CollectionChanged -= OnBreadcrumbsChanged;
    }
}
