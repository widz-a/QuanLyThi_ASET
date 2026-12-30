using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Infrastructure.Security;
using QuanLyThi_ASET.Web.Components.Pages.Administration;
using QuanLyThi_ASET.Web.Components.Shared;
using QuanLyThi_ASET.Web.Services;
using Radzen.Blazor;

#pragma warning disable BL0006 // Reading the live render tree is the only way to find rendered components without a browser.

namespace QuanLyThi_ASET.IntegrationTests.Support;

/// <summary>
/// Drives the real account-management page for a signed-in user without a browser: renders it in-process and raises
/// the callbacks a click or keystroke would raise, so the path form -> dispatcher -> SQL Server is exercised as is.
/// </summary>
internal sealed class AccountManagementPageDriver : IAsyncDisposable
{
    private readonly ServiceProvider _uiServices;
    private readonly ComponentTreeRenderer _renderer;

    private AccountManagementPageDriver(ServiceProvider uiServices)
    {
        _uiServices = uiServices;
        _renderer = new ComponentTreeRenderer(uiServices);
    }

    public UserFriendlyError? Error => Find<ErrorBanner>(_ => true).Error;

    public static async Task<AccountManagementPageDriver> OpenAsync(IServiceProvider backend, AuthenticationOutcomeDto user)
    {
        var dispatcher = new AppDispatcher(
            backend.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AppDispatcher>.Instance,
            new HttpContextAccessor(),
            new SignedInUserProvider(user));

        var uiServices = new ServiceCollection()
            .AddSingleton<IAppDispatcher>(dispatcher)
            .AddSingleton<NavigationManager, StationaryNavigationManager>()
            .AddSingleton<IJSRuntime, NoBrowserJsRuntime>()
            .BuildServiceProvider();

        var page = new AccountManagementPageDriver(uiServices);
        await page._renderer.RenderPageAsync<AccountManagement>();
        return page;
    }

    public async Task OpenRolesFormAsync(string userName)
    {
        await TypeAsync("Tên đăng nhập, họ tên, mã, lớp/đơn vị...", userName);
        await ClickAsync(b => b.Text == "Tìm kiếm");

        var row = _renderer.Components().Single(c => c.Component is RadzenDataGridRow<UserAccountListItemDto> r && r.Item.UserName == userName);
        var button = _renderer.Components(row.Id).Select(c => c.Component).OfType<RadzenButton>().Single(b => b.Text == "Phân quyền");
        await RaiseAsync(button.Click, new MouseEventArgs());
    }

    public Task SelectRolesAsync(params string[] roles)
        => RaiseAsync(Find<RadzenDropDown<IEnumerable<string>>>(_ => true).ValueChanged, roles);

    public async Task PickNewScopeAsync(DataScopeType type, Guid? targetId = null)
    {
        await RaiseAsync(Find<RadzenDropDown<DataScopeType>>(_ => true).ValueChanged, type);
        if (targetId.HasValue)
        {
            await RaiseAsync(Find<RadzenDropDown<Guid?>>(_ => true).ValueChanged, targetId);
        }
    }

    public Task AddPickedScopeAsync()
        => ClickAsync(b => b.Text == "Thêm vào danh sách");

    public Task RemoveScopeAsync(string scopeLabel)
        => _renderer.ClickButtonAfterTextAsync(buttonTitle: "Gỡ phạm vi này", text: scopeLabel);

    /// <summary>Issues an account for an officer without a personnel record, touching only the required fields.</summary>
    public async Task CreateManualStaffAccountAsync(string userName, string fullName, params string[] roles)
    {
        await ClickAsync(b => b.Text == "Cấp tài khoản mới");
        await RaiseAsync(Find<RadzenDropDown<bool>>(_ => true).ValueChanged, false);
        await TypeAsync("Nhập đầy đủ họ và tên...", fullName);
        await TypeAsync("Chỉ dùng chữ không dấu, số, dấu . _ -", userName);
        await SelectRolesAsync(roles);
        await ClickAsync(b => b.Text == "Tạo tài khoản");
    }

    public async Task SubmitAsync(string reason)
    {
        await TypeAsync("Nhập lý do phân công, đặt lại mật khẩu hoặc khóa/mở tài khoản...", reason);
        await ClickAsync(b => b.Text == "Lưu xác nhận");
    }

    public async ValueTask DisposeAsync()
    {
        await _renderer.DisposeAsync();
        await _uiServices.DisposeAsync();
    }

    private Task TypeAsync(string placeholder, string text)
        => RaiseAsync(Find<RadzenTextBox>(t => t.Placeholder == placeholder).ValueChanged, text);

    private Task ClickAsync(Func<RadzenButton, bool> predicate)
        => RaiseAsync(Find(predicate).Click, new MouseEventArgs());

    private Task RaiseAsync<TValue>(EventCallback<TValue> callback, TValue value)
        => _renderer.Dispatcher.InvokeAsync(() => callback.InvokeAsync(value));

    private TComponent Find<TComponent>(Func<TComponent, bool> predicate)
        where TComponent : IComponent
        => _renderer.Components().Select(c => c.Component).OfType<TComponent>().Single(predicate);

    private sealed class ComponentTreeRenderer(IServiceProvider services)
        : StaticHtmlRenderer(services, NullLoggerFactory.Instance)
    {
        private int _pageId;

        public Task RenderPageAsync<TPage>()
            where TPage : IComponent
            => Dispatcher.InvokeAsync(() =>
            {
                _pageId = AssignRootComponentId(InstantiateComponent(typeof(TPage)));
                return RenderRootComponentAsync(_pageId);
            });

        public IReadOnlyList<(int Id, IComponent Component)> Components(int? parentId = null)
        {
            var found = new List<(int, IComponent)>();
            var frames = GetCurrentRenderTreeFrames(parentId ?? _pageId);
            for (var i = 0; i < frames.Count; i++)
            {
                var frame = frames.Array[i];
                if (frame.FrameType == RenderTreeFrameType.Component)
                {
                    found.Add((frame.ComponentId, frame.Component));
                    found.AddRange(Components(frame.ComponentId));
                }
            }

            return found;
        }

        /// <summary>Clicks the first plain HTML button with the given title that follows the given text on the page.</summary>
        public Task ClickButtonAfterTextAsync(string buttonTitle, string text)
            => Dispatcher.InvokeAsync(() =>
            {
                var frames = GetCurrentRenderTreeFrames(_pageId);
                var textSeen = false;
                for (var i = 0; i < frames.Count; i++)
                {
                    var frame = frames.Array[i];
                    if (frame.FrameType == RenderTreeFrameType.Text && frame.TextContent.Contains(text))
                    {
                        textSeen = true;
                    }

                    if (!textSeen || frame.FrameType != RenderTreeFrameType.Element || frame.ElementName != "button")
                    {
                        continue;
                    }

                    var attributes = frames.Array[(i + 1)..(i + frame.ElementSubtreeLength)]
                        .TakeWhile(f => f.FrameType == RenderTreeFrameType.Attribute)
                        .ToDictionary(f => f.AttributeName);
                    if (attributes.TryGetValue("title", out var title) && buttonTitle.Equals(title.AttributeValue))
                    {
                        return DispatchEventAsync(attributes["onclick"].AttributeEventHandlerId, null, new MouseEventArgs());
                    }
                }

                throw new InvalidOperationException($"No '{buttonTitle}' button after '{text}'.");
            });

        // The page declares InteractiveServer; here it runs interactively inside the test process instead.
        protected override IComponent ResolveComponentForRenderMode(
            Type componentType,
            int? parentComponentId,
            IComponentActivator componentActivator,
            IComponentRenderMode renderMode)
            => componentActivator.CreateInstance(componentType);
    }

    private sealed class SignedInUserProvider(AuthenticationOutcomeDto user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, user.UserId!.Value.ToString()),
                    new Claim(ScopedCurrentUserContext.SessionKeyClaimType, user.SessionKey!),
                    new Claim(ScopedCurrentUserContext.SecurityStampClaimType, user.SecurityStamp!)
                ],
                authenticationType: "IntegrationTest"))));
    }

    private sealed class StationaryNavigationManager : NavigationManager
    {
        public StationaryNavigationManager() => Initialize("http://localhost/", "http://localhost/quan-tri/tai-khoan");

        protected override void NavigateToCore(string uri, NavigationOptions options)
            => throw new InvalidOperationException($"The page unexpectedly navigated to '{uri}'.");
    }

    private sealed class NoBrowserJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => ValueTask.FromResult<TValue>(default!);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => ValueTask.FromResult<TValue>(default!);
    }
}
